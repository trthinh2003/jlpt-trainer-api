using System.Net.Http.Json;
using ClosedXML.Excel;
using JlptTrainer.Domain.Entities;
using JlptTrainer.Domain.Enums;
using JlptTrainer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace JlptTrainer.Api.IntegrationTests.Catalog;

public class CatalogImportPreviewRaceTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>
{
    private record RowError(int RowNumber, string Message);
    private record Preview(int TotalRows, int ReadyCount, int SkippedDuplicateCount, List<RowError> Errors);
    private record Import(int TotalRows, int SuccessCount, int SkippedDuplicateCount, List<RowError> Errors);

    [Theory]
    [InlineData("vocabs")]
    [InlineData("kanjis")]
    [InlineData("grammarpoints")]
    public async Task Import_RechecksFiveRowWorkbookAgainstPostgresAfterPreview(string catalog)
    {
        using var manager = factory.CreateClient();
        await manager.AuthenticateAsCatalogManagerAsync(factory);
        var prefix = Guid.NewGuid().ToString("N")[..6];
        var a = prefix + "A";
        var b = prefix + "B";
        var c = prefix + "C";
        async Task AddExisting(string key)
        {
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            if (catalog == "vocabs") db.Vocabs.Add(new Vocab { Word = key, Reading = "read", Meaning = "meaning" });
            if (catalog == "kanjis") db.Kanjis.Add(new Kanji { Character = key, Meaning = "meaning", StrokeCount = 2 });
            if (catalog == "grammarpoints") db.GrammarPoints.Add(new GrammarPoint { Pattern = key, Meaning = "meaning", Level = JlptLevel.N5 });
            await db.SaveChangesAsync();
        }
        await AddExisting(c);
        using var book = new XLWorkbook();
        var sheet = book.AddWorksheet("Data");
        var headers = catalog switch
        {
            "vocabs" => new[] { "Word", "Reading", "Meaning", "Level" },
            "kanjis" => new[] { "Character", "Meaning", "StrokeCount", "Level" },
            _ => new[] { "Pattern", "Meaning", "Level" }
        };
        for (var i = 0; i < headers.Length; i++) sheet.Cell(1, i + 1).Value = headers[i];
        void Row(int row, string key, string level = "N5")
        {
            sheet.Cell(row, 1).Value = key;
            if (catalog == "vocabs") { sheet.Cell(row, 2).Value = "read"; sheet.Cell(row, 3).Value = "meaning"; sheet.Cell(row, 4).Value = level; }
            else if (catalog == "kanjis") { sheet.Cell(row, 2).Value = "meaning"; sheet.Cell(row, 3).Value = 2; sheet.Cell(row, 4).Value = level; }
            else { sheet.Cell(row, 2).Value = "meaning"; sheet.Cell(row, 3).Value = level; }
        }
        Row(2, a); Row(4, a); Row(7, prefix + "X", "N6"); Row(9, c); Row(12, b);
        using var file = new MemoryStream();
        book.SaveAs(file);
        var bytes = file.ToArray();
        async Task<HttpResponseMessage> Upload(string url)
        {
            using var form = new MultipartFormDataContent();
            form.Add(new ByteArrayContent(bytes), "file", "fixture.xlsx");
            return await manager.PostAsync(url, form);
        }
        var path = $"/api/{catalog}/import";
        using var previewResponse = await Upload(path + "/preview");
        previewResponse.EnsureSuccessStatusCode();
        var preview = (await previewResponse.Content.ReadFromJsonAsync<Preview>())!;
        Assert.Equal((5, 2, 2), (preview.TotalRows, preview.ReadyCount, preview.SkippedDuplicateCount));
        Assert.Equal(7, Assert.Single(preview.Errors).RowNumber);
        await AddExisting(b);
        using var importResponse = await Upload(path);
        importResponse.EnsureSuccessStatusCode();
        var import = (await importResponse.Content.ReadFromJsonAsync<Import>())!;
        Assert.Equal((5, 1, 3), (import.TotalRows, import.SuccessCount, import.SkippedDuplicateCount));
        Assert.Equal(7, Assert.Single(import.Errors).RowNumber);
        using var checkScope = factory.Services.CreateScope();
        var check = checkScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var count = catalog switch
        {
            "vocabs" => await check.Vocabs.CountAsync(v => v.Word == a || v.Word == b || v.Word == c),
            "kanjis" => await check.Kanjis.CountAsync(k => k.Character == a || k.Character == b || k.Character == c),
            _ => await check.GrammarPoints.CountAsync(g => g.Pattern == a || g.Pattern == b || g.Pattern == c)
        };
        Assert.Equal(3, count);
    }
}
