using System.IO.Compression;
using ClosedXML.Excel;
using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Infrastructure.ExcelImport;

namespace JlptTrainer.Api.IntegrationTests.Excel;

public sealed class ExcelAdapterLimitTests
{
    [Fact]
    public void Rows_AreAcceptedUpToTheLimit()
    {
        using var stream = CreateWorkbook(ClosedXmlExcelReader.MaxRows);
        Assert.Equal(ClosedXmlExcelReader.MaxRows, new ClosedXmlExcelReader().ReadSheet(stream).Count);
    }

    [Fact]
    public void Rows_BeyondTheLimit_AreRejected()
    {
        using var stream = CreateWorkbook(ClosedXmlExcelReader.MaxRows + 1);
        var error = Assert.Throws<ExcelWorkbookException>(() => new ClosedXmlExcelReader().ReadSheet(stream));
        Assert.Contains("5000 dòng", error.Message);
    }

    [Fact]
    public void WorkbookThatExpandsTooFar_IsRejectedBeforeLoading()
    {
        using var stream = CreateWorkbook(1);
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Update, leaveOpen: true))
        using (var entry = zip.CreateEntry("xl/media/padding.bin", CompressionLevel.Fastest).Open())
        {
            var block = new byte[1024 * 1024];
            for (var written = 0L; written <= ClosedXmlExcelReader.MaxExpandedBytes; written += block.Length) entry.Write(block);
        }
        Assert.True(stream.Length < 5 * 1024 * 1024);
        stream.Position = 0;

        var error = Assert.Throws<ExcelWorkbookException>(() => new ClosedXmlExcelReader().ReadSheet(stream));
        Assert.Contains("giải nén", error.Message);
    }

    [Fact]
    public void Formulas_KeepTheirOwnFormatAndValue()
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet();
        sheet.Cell("A1").Value = "Value";
        sheet.Cell("A2").FormulaA1 = "7";
        sheet.Cell("A2").Style.NumberFormat.Format = "0000";
        sheet.Cell("A3").FormulaA1 = "\"text\"";
        sheet.Cell("A4").FormulaA1 = "8";
        using var stream = new MemoryStream();
        workbook.SaveAs(stream, new SaveOptions { EvaluateFormulasBeforeSaving = true });
        stream.Position = 0;

        Assert.Equal(["0007", "text", "8"], new ClosedXmlExcelReader().ReadSheet(stream).Select(row => row.Get("Value")));
    }

    private static MemoryStream CreateWorkbook(int rows)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet();
        sheet.Cell("A1").Value = "Value";
        for (var row = 0; row < rows; row++) sheet.Cell(row + 2, 1).Value = "text";
        var stream = new MemoryStream();
        workbook.SaveAs(stream);
        stream.Position = 0;
        return stream;
    }
}
