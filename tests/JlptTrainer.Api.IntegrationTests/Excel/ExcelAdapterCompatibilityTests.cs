using System.IO.Compression;
using System.Text;
using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace JlptTrainer.Api.IntegrationTests.Excel;

public class ExcelAdapterCompatibilityTests
{
    private static IExcelReader Reader()
    {
        var services = new ServiceCollection();
        services.AddInfrastructure();
        return services.BuildServiceProvider().GetRequiredService<IExcelReader>();
    }

    // A minimal workbook assembled independently of the spreadsheet library.
    private static MemoryStream Workbook(string rows)
    {
        var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            void Add(string name, string xml)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false));
                writer.Write(xml);
            }

            Add("[Content_Types].xml", """
                <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/><Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/><Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/></Types>
                """);
            Add("_rels/.rels", """
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/></Relationships>
                """);
            Add("xl/workbook.xml", """
                <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets><sheet name="Test" sheetId="1" r:id="rId1"/></sheets></workbook>
                """);
            Add("xl/_rels/workbook.xml.rels", """
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/><Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/></Relationships>
                """);
            Add("xl/styles.xml", """
                <styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><numFmts count="1"><numFmt numFmtId="164" formatCode="0000"/></numFmts><fonts count="1"><font><sz val="11"/><name val="Calibri"/></font></fonts><fills count="2"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill></fills><borders count="1"><border/></borders><cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs><cellXfs count="2"><xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/><xf numFmtId="164" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/></cellXfs></styleSheet>
                """);
            Add("xl/worksheets/sheet1.xml", $"<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData>{rows}</sheetData></worksheet>");
        }
        stream.Position = 0;
        return stream;
    }

    [Fact]
    public void ReadSheet_PreservesPhysicalRowNumbersAndTextWithSparseHeaders()
    {
        using var workbook = Workbook("""
            <row r="3"><c r="C3" t="inlineStr"><is><t> Word </t></is></c><c r="E3" t="inlineStr"><is><t>Meaning</t></is></c></row>
            <row r="4"><c r="D4" t="inlineStr"><is><t>ignored</t></is></c></row>
            <row r="7"><c r="C7" t="inlineStr"><is><t xml:space="preserve">  日本語  </t></is></c><c r="E7" t="inlineStr"><is><t>tiếng Nhật</t></is></c></row>
            """);
        var row = Assert.Single(Reader().ReadSheet(workbook, headerRowIndex: 3));
        Assert.Equal(7, row.Number);
        Assert.Equal("  日本語  ", row.Cells["word"]);
        Assert.Equal("日本語", row.Get("WORD"));
        Assert.Equal("tiếng Nhật", row.Get("meaning"));
        Assert.Equal(2, row.Cells.Count);
    }

    [Fact]
    public void ReadSheet_RejectsDuplicateHeadersIgnoringCaseAndSpaces()
    {
        using var workbook = Workbook("""
            <row r="1"><c r="A1" t="inlineStr"><is><t>Word</t></is></c><c r="B1" t="inlineStr"><is><t xml:space="preserve"> word </t></is></c></row>
            """);
        Assert.Throws<ExcelWorkbookException>(() => Reader().ReadSheet(workbook));
    }

    [Fact]
    public void ReadSheet_OutOfRangeSheetReturnsEmpty()
    {
        using var workbook = Workbook("<row r=\"1\"><c r=\"A1\" t=\"inlineStr\"><is><t>Word</t></is></c></row>");
        Assert.Empty(Reader().ReadSheet(workbook, sheetIndex: 1));
    }

    [Fact]
    public void ReadSheet_UsesSavedFormulaValueAndPreservesEmptyCells()
    {
        using var workbook = Workbook("""
            <row r="1"><c r="A1" t="inlineStr"><is><t>Word</t></is></c><c r="B1" t="inlineStr"><is><t>Meaning</t></is></c></row>
            <row r="2"><c r="A2"><f>40+2</f><v>42</v></c></row>
            """);
        var row = Assert.Single(Reader().ReadSheet(workbook));
        Assert.Equal("42", row.Get("word"));
        Assert.Null(row.Cells["meaning"]);
    }

    [Fact]
    public void ReadSheet_RejectsDataWhenHeaderIsMissing()
    {
        using var workbook = Workbook("""
            <row r="4"><c r="A4" t="inlineStr"><is><t>word</t></is></c></row>
            """);
        Assert.Throws<ExcelWorkbookException>(() => Reader().ReadSheet(workbook));
    }

    [Fact]
    public void ReadSheet_EmptyWorksheetReturnsEmpty()
    {
        using var workbook = Workbook("");
        Assert.Empty(Reader().ReadSheet(workbook));
    }

    [Fact]
    public void ReadSheet_UsesDisplayedNumberFormatForNumericAndCachedFormulaCells()
    {
        using var workbook = Workbook("""
            <row r="1"><c r="A1" t="inlineStr"><is><t>Number</t></is></c><c r="B1" t="inlineStr"><is><t>Formula</t></is></c></row>
            <row r="2"><c r="A2" s="1"><v>42</v></c><c r="B2" s="1"><f>40+2</f><v>42</v></c></row>
            """);
        var row = Assert.Single(Reader().ReadSheet(workbook));
        Assert.Equal("0042", row.Get("Number"));
        Assert.Equal("0042", row.Get("Formula"));
    }

    [Fact]
    public void ReadSheet_RejectsZipWithoutWorkbook()
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
        using (var writer = new StreamWriter(zip.CreateEntry("not-a-workbook.txt").Open()))
            writer.Write("invalid");
        stream.Position = 0;
        Assert.Throws<ExcelWorkbookException>(() => Reader().ReadSheet(stream));
    }
}
