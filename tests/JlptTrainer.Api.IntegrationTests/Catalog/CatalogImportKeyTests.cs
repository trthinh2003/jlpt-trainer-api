using System.Net.Http.Json;
using ClosedXML.Excel;

namespace JlptTrainer.Api.IntegrationTests.Catalog;

public sealed class CatalogImportKeyTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>
{
    private static readonly string LongText = new('長', 200);

    // Each row changes one field of the first row. IsNew tells whether that field belongs to the key.
    public static TheoryData<string, string[], (string[] Cells, bool IsNew)[]> Catalogs => new()
    {
        {
            "vocabs", ["Word", "Reading", "Meaning", "Level"],
            [
                (["鍵", "かぎ", "chìa khóa", "N5"], true),
                (["鍵", "かぎ", "chìa khóa", "N1"], false),
                (["鍵", "かぎ", "nghĩa khác", "N5"], false),
                (["鍵", "けん", "chìa khóa", "N5"], true),
                (["錠", "かぎ", "chìa khóa", "N5"], true),
                ([LongText[..100], LongText[..100], "dài nhất", "N5"], true),
            ]
        },
        {
            "kanjis", ["Character", "OnYomi", "KunYomi", "Meaning", "StrokeCount", "Level"],
            [
                (["鍵", "ケン", "かぎ", "chìa khóa", "17", "N1"], true),
                (["鍵", "", "かぎ", "chìa khóa", "17", "N1"], false),
                (["鍵", "ケン", "かぎ", "nghĩa khác", "17", "N1"], false),
                (["鍵", "ケン", "かぎ", "chìa khóa", "16", "N1"], false),
                (["鍵", "ケン", "かぎ", "chìa khóa", "17", "N5"], false),
                (["錠", "ケン", "かぎ", "chìa khóa", "17", "N1"], true),
                ([LongText[..10], LongText, LongText, "dài nhất", "1", "N1"], true),
            ]
        },
        {
            "grammarpoints", ["Pattern", "Meaning", "ExampleSentence", "Level"],
            [
                (["〜鍵", "nghĩa", "例文", "N3"], true),
                (["〜鍵", "nghĩa", "別の例文", "N3"], false),
                (["〜鍵", "nghĩa khác", "例文", "N3"], true),
                (["〜鍵", "nghĩa", "例文", "N2"], true),
                (["〜錠", "nghĩa", "例文", "N3"], true),
                ([LongText, new string('n', 500), "例文", "N3"], true),
            ]
        },
    };

    [Theory]
    [MemberData(nameof(Catalogs))]
    public async Task Import_UsesOnlyKeyFieldsToFindDuplicatesInPostgres(
        string catalog, string[] headers, (string[] Cells, bool IsNew)[] rows)
    {
        using var manager = factory.CreateClient();
        await manager.AuthenticateAsCatalogManagerAsync(factory);
        // Import one row at a time, so PostgreSQL rather than the workbook check finds the duplicate.
        foreach (var (cells, isNew) in rows)
        {
            using var book = new XLWorkbook();
            var sheet = book.AddWorksheet("Data");
            for (var i = 0; i < headers.Length; i++)
            {
                sheet.Cell(1, i + 1).Value = headers[i];
                sheet.Cell(2, i + 1).Value = cells[i];
            }
            using var file = new MemoryStream();
            book.SaveAs(file);
            var bytes = file.ToArray();
            var expected = isNew ? (1, 0) : (0, 1);
            var label = string.Join(" | ", cells.Select(cell => cell.Length > 20 ? $"{cell[..5]}… ({cell.Length})" : cell));

            var preview = await UploadAsync<Preview>(manager, $"/api/{catalog}/import/preview", bytes);
            Assert.True(preview.Errors.Count == 0 && expected == (preview.ReadyCount, preview.SkippedDuplicateCount), $"{label}: {preview}");
            var import = await UploadAsync<Import>(manager, $"/api/{catalog}/import", bytes);
            Assert.True(import.Errors.Count == 0 && expected == (import.SuccessCount, import.SkippedDuplicateCount), $"{label}: {import}");
        }
    }

    private static async Task<T> UploadAsync<T>(HttpClient client, string path, byte[] bytes)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(bytes), "file", "keys.xlsx");
        using var response = await client.PostAsync(path, form);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private sealed record RowError(int RowNumber, string Message);
    private sealed record Preview(int ReadyCount, int SkippedDuplicateCount, List<RowError> Errors);
    private sealed record Import(int SuccessCount, int SkippedDuplicateCount, List<RowError> Errors);
}
