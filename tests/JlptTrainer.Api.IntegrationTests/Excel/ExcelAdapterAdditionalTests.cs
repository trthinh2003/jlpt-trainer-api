using System.Globalization;
using System.IO.Compression;
using System.Xml.Linq;
using ClosedXML.Excel;
using JlptTrainer.Infrastructure.ExcelImport;
using JlptTrainer.Application.Vocabs.Queries.GetVocabImportTemplate;
using JlptTrainer.Application.Kanjis.Queries.GetKanjiImportTemplate;
using JlptTrainer.Application.GrammarPoints.Queries.GetGrammarPointImportTemplate;

namespace JlptTrainer.Api.IntegrationTests.Excel;

public class ExcelAdapterAdditionalTests
{
    private static MemoryStream CreateWorkbook(bool includeCachedValue = true)
    {
        using var workbook = new XLWorkbook();
        var first = workbook.AddWorksheet("First");
        first.Cell("A1").Value = "Value";
        first.Cell("A2").FormulaA1 = "40+2";
        first.Cell("A1000").Style.Font.Bold = true;
        var second = workbook.AddWorksheet("Second");
        second.Cell("A1").Value = "Word";
        second.Cell("A2").Value = "second";
        var stream = new MemoryStream();
        workbook.SaveAs(stream);
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Update, true))
        {
            var entry = zip.GetEntry("xl/worksheets/sheet1.xml")!;
            XDocument xml;
            using (var reader = entry.Open()) xml = XDocument.Load(reader);
            var ns = xml.Root!.Name.Namespace;
            var cell = xml.Descendants(ns + "c").Single(c => (string?)c.Attribute("r") == "A2");
            cell.Elements(ns + "v").Remove();
            if (includeCachedValue) cell.Add(new XElement(ns + "v", "17"));
            entry.Delete();
            using var writer = zip.CreateEntry("xl/worksheets/sheet1.xml").Open();
            xml.Save(writer);
        }
        stream.Position = 0;
        return stream;
    }

    [Fact]
    public void Formula_UsesSavedCacheEvenWhenItDiffersFromCalculation()
    {
        using var workbook = CreateWorkbook();
        var rows = new ClosedXmlExcelReader().ReadSheet(workbook);
        Assert.Equal("17", Assert.Single(rows).Get("Value"));
    }

    [Fact]
    public void FormulaWithoutCache_DoesNotInventCalculatedValue()
    {
        using var workbook = CreateWorkbook(false);
        Assert.Empty(new ClosedXmlExcelReader().ReadSheet(workbook));
    }

    [Fact]
    public void MultiSheet_ReadsSelectedSheetAndIgnoresStyledFarRow()
    {
        using var workbook = CreateWorkbook();
        var rows = new ClosedXmlExcelReader().ReadSheet(workbook, sheetIndex: 1);
        Assert.Equal("second", Assert.Single(rows).Get("Word"));
        workbook.Position = 0;
        Assert.Single(new ClosedXmlExcelReader().ReadSheet(workbook));
    }

    [Theory]
    [InlineData("en-US", "1.5")]
    [InlineData("vi-VN", "1,5")]
    public void Decimal_UsesCurrentCultureAndRestoresIt(string name, string expected)
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(name);
            using var book = new XLWorkbook();
            var sheet = book.AddWorksheet("Test");
            sheet.Cell("A1").Value = "Number";
            sheet.Cell("A2").Value = 1.5;
            using var stream = new MemoryStream();
            book.SaveAs(stream);
            stream.Position = 0;
            Assert.Equal(expected, Assert.Single(new ClosedXmlExcelReader().ReadSheet(stream)).Get("Number"));
        }
        finally { CultureInfo.CurrentCulture = before; }
    }

    [Fact]
    public async Task CatalogTemplates_HaveExpectedSheetHeadersAndTwoExamples()
    {
        var generator = new ClosedXmlExcelTemplateGenerator();
        var templates = new[]
        {
            (Name: "Vocab", Headers: new[] { "Word", "Reading", "Meaning", "ExampleSentence", "ExampleSentenceMeaning", "Level" }, Bytes: await new GetVocabImportTemplateQueryHandler(generator).Handle(new(), default)),
            (Name: "Kanji", Headers: new[] { "Character", "OnYomi", "KunYomi", "Meaning", "StrokeCount", "Level" }, Bytes: await new GetKanjiImportTemplateQueryHandler(generator).Handle(new(), default)),
            (Name: "GrammarPoint", Headers: new[] { "Pattern", "Meaning", "ExampleSentence", "ExampleSentenceMeaning", "Level" }, Bytes: await new GetGrammarPointImportTemplateQueryHandler(generator).Handle(new(), default))
        };
        foreach (var template in templates)
        {
            using var stream = new MemoryStream(template.Bytes);
            using var book = new XLWorkbook(stream);
            var sheet = Assert.Single(book.Worksheets);
            Assert.Equal(template.Name, sheet.Name);
            Assert.Equal(template.Headers, sheet.Row(1).Cells(1, template.Headers.Length).Select(cell => cell.GetString()));
            Assert.All(new[] { 2, 3 }, row => Assert.False(sheet.Cell(row, 1).IsEmpty()));
        }
    }

    [Fact]
    public void Template_TextBeginningWithEqualsIsNotFormulaInWorkbookXml()
    {
        var bytes = new ClosedXmlExcelTemplateGenerator().Generate("Test", ["Value"], [["=1+1"]]);
        using var stream = new MemoryStream(bytes);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        using var xmlStream = zip.GetEntry("xl/worksheets/sheet1.xml")!.Open();
        var xml = XDocument.Load(xmlStream);
        var ns = xml.Root!.Name.Namespace;
        var cell = xml.Descendants(ns + "c").Single(c => (string?)c.Attribute("r") == "A2");
        Assert.Null(cell.Element(ns + "f"));
        Assert.Contains((string?)cell.Attribute("t"), new[] { "s", "inlineStr", "str" });
        using var read = new MemoryStream(bytes);
        Assert.Equal("=1+1", Assert.Single(new ClosedXmlExcelReader().ReadSheet(read)).Get("Value"));
    }

    [Fact]
    public async Task CatalogTemplates_StoreExpectedExamplesInOpenXml()
    {
        var generator = new ClosedXmlExcelTemplateGenerator();
        var templates = new[]
        {
            (Bytes: await new GetVocabImportTemplateQueryHandler(generator).Handle(new(), default), Rows: new[]
            {
                new[] { "食べる", "たべる", "ăn", "朝ご飯を食べる", "Ăn bữa sáng", "N5" },
                new[] { "飲む", "のむ", "uống", "水を飲む", "Uống nước", "5" }
            }),
            (Bytes: await new GetKanjiImportTemplateQueryHandler(generator).Handle(new(), default), Rows: new[]
            {
                new[] { "食", "ショク", "た.べる", "ăn, thức ăn", "9", "N5" },
                new[] { "水", "スイ", "みず", "nước", "4", "N5" }
            }),
            (Bytes: await new GetGrammarPointImportTemplateQueryHandler(generator).Handle(new(), default), Rows: new[]
            {
                new[] { "〜てください", "Làm ơn hãy...", "食べてください", "Hãy ăn đi", "N5" },
                new[] { "〜たいです", "Muốn làm...", "水が飲みたいです", "Tôi muốn uống nước", "N5" }
            })
        };
        foreach (var template in templates)
        {
            using var stream = new MemoryStream(template.Bytes);
            using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
            using var sharedStream = zip.GetEntry("xl/sharedStrings.xml")!.Open();
            var shared = XDocument.Load(sharedStream);
            var ns = shared.Root!.Name.Namespace;
            var strings = shared.Root.Elements(ns + "si").Select(si => string.Concat(si.Descendants(ns + "t").Select(t => t.Value))).ToArray();
            using var worksheetStream = zip.GetEntry("xl/worksheets/sheet1.xml")!.Open();
            var sheet = XDocument.Load(worksheetStream);
            for (var row = 0; row < template.Rows.Length; row++)
                for (var col = 0; col < template.Rows[row].Length; col++)
                {
                    var reference = $"{(char)('A' + col)}{row + 2}";
                    var cell = sheet.Descendants(ns + "c").Single(c => (string?)c.Attribute("r") == reference);
                    Assert.Equal("s", (string?)cell.Attribute("t"));
                    Assert.Equal(template.Rows[row][col], strings[int.Parse(cell.Element(ns + "v")!.Value, CultureInfo.InvariantCulture)]);
                }
        }
    }
}
