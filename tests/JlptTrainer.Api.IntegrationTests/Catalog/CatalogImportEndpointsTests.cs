using System.Net;
using System.Net.Http.Json;
using JlptTrainer.Application.GrammarPoints.Commands.CreateGrammarPoint;
using JlptTrainer.Application.GrammarPoints.Commands.UpdateGrammarPointContent;
using JlptTrainer.Application.GrammarPoints.Queries.GetGrammarPointList;
using JlptTrainer.Application.Vocabs.Commands.CreateVocab;
using JlptTrainer.Application.Vocabs.Queries.GetVocabList;
using JlptTrainer.Domain.Enums;
using ClosedXML.Excel;

namespace JlptTrainer.Api.IntegrationTests.Catalog;

public sealed class CatalogImportEndpointsTests(CustomWebApplicationFactory factory)
    : IClassFixture<CustomWebApplicationFactory>
{
    [Theory]
    [InlineData("vocabs", "複合級")]
    [InlineData("kanjis", "複")]
    [InlineData("grammarpoints", "複合級")]
    public async Task CompositeLevel_IsRejectedByPreviewAndImport(string catalog, string key)
    {
        using var manager = factory.CreateClient();
        await manager.AuthenticateAsCatalogManagerAsync(factory);
        var path = $"/api/{catalog}/import";
        using var template = new MemoryStream(await manager.GetByteArrayAsync($"{path}/template"));
        using var package = new XLWorkbook(template);
        var sheet = package.Worksheet(1);
        var levelColumn = sheet.Row(1).CellsUsed().Single(c => c.GetString() == "Level").Address.ColumnNumber;
        sheet.Range(2, 1, 2, levelColumn).CopyTo(sheet.Cell(7, 1));
        sheet.Range(2, 1, 3, levelColumn).Clear();
        sheet.Cell(7, 1).Value = key;
        sheet.Cell(7, levelColumn).Value = "N1,N2";
        using var original = new MemoryStream();
        package.SaveAs(original);
        var bytes = original.ToArray();

        using var preview = await UploadAsync(manager, $"{path}/preview", bytes);
        preview.EnsureSuccessStatusCode();
        var check = await preview.Content.ReadFromJsonAsync<PreviewSummary>();
        Assert.NotNull(check);
        Assert.Equal(0, check.ReadyCount);
        var error = Assert.Single(check.Errors);
        Assert.Equal(7, error.RowNumber);
        Assert.Contains("N1,N2", error.Message);

        using var import = await UploadAsync(manager, path, bytes);
        import.EnsureSuccessStatusCode();
        var result = await import.Content.ReadFromJsonAsync<ImportSummary>();
        Assert.NotNull(result);
        Assert.Equal(0, result.SuccessCount);
        Assert.Equal(check.Errors, result.Errors);

        // A corrected N3 row must still be available, even for the grammar key that includes level.
        sheet.Cell(7, levelColumn).Value = "N3";
        using var corrected = await UploadAsync(manager, $"{path}/preview", SaveWorkbook(package));
        corrected.EnsureSuccessStatusCode();
        Assert.Equal(1, (await corrected.Content.ReadFromJsonAsync<PreviewSummary>())!.ReadyCount);
    }

    [Theory]
    [InlineData("vocabs", 3)]
    [InlineData("kanjis", 4)]
    [InlineData("grammarpoints", 2)]
    public async Task PreviewAndImport_ValidateRowsAndReportPhysicalExcelRowNumbers(string catalog, int meaningColumn)
    {
        using var manager = factory.CreateClient();
        await manager.AuthenticateAsCatalogManagerAsync(factory);
        var path = $"/api/{catalog}/import";
        var template = await manager.GetByteArrayAsync($"{path}/template");
        using var package = new XLWorkbook(new MemoryStream(template));
        var sheet = package.Worksheet(1);
        var lastColumn = sheet.LastColumnUsed()!.ColumnNumber();
        sheet.Range(2, 1, 2, lastColumn).CopyTo(sheet.Cell(7, 1));
        sheet.Cell(7, meaningColumn).Value = new string('x', 501);
        sheet.Range(2, 1, 2, lastColumn).CopyTo(sheet.Cell(9, 1));
        var workbook = SaveWorkbook(package);

        using var preview = await UploadAsync(manager, $"{path}/preview", workbook);
        preview.EnsureSuccessStatusCode();
        var previewSummary = await preview.Content.ReadFromJsonAsync<PreviewSummary>();
        Assert.NotNull(previewSummary);
        Assert.Equal(4, previewSummary.TotalRows);
        Assert.Equal(2, previewSummary.ReadyCount);
        Assert.Equal(1, previewSummary.SkippedDuplicateCount);
        Assert.Equal(7, Assert.Single(previewSummary.Errors).RowNumber);

        using var response = await UploadAsync(manager, path, workbook);
        response.EnsureSuccessStatusCode();
        var summary = await response.Content.ReadFromJsonAsync<ImportSummary>();
        Assert.NotNull(summary);
        Assert.Equal(4, summary.TotalRows);
        Assert.Equal(2, summary.SuccessCount);
        Assert.Equal(1, summary.SkippedDuplicateCount);
        Assert.Equal(previewSummary.Errors, summary.Errors);

        using var secondPreview = await UploadAsync(manager, $"{path}/preview", workbook);
        secondPreview.EnsureSuccessStatusCode();
        var secondPreviewSummary = await secondPreview.Content.ReadFromJsonAsync<PreviewSummary>();
        Assert.NotNull(secondPreviewSummary);
        Assert.Equal(0, secondPreviewSummary.ReadyCount);
        Assert.Equal(3, secondPreviewSummary.SkippedDuplicateCount);
        Assert.Equal(summary.Errors, secondPreviewSummary.Errors);

        using var replay = await UploadAsync(manager, path, workbook);
        replay.EnsureSuccessStatusCode();
        var replaySummary = await replay.Content.ReadFromJsonAsync<ImportSummary>();
        Assert.NotNull(replaySummary);
        Assert.Equal(0, replaySummary.SuccessCount);
        Assert.Equal(3, replaySummary.SkippedDuplicateCount);
        Assert.Equal(7, Assert.Single(replaySummary.Errors).RowNumber);
    }

    [Theory]
    [InlineData("/api/vocabs/import")]
    [InlineData("/api/vocabs/import/preview")]
    public async Task Upload_InvalidWorkbook_ReturnsReadableBadRequest(string path)
    {
        using var manager = factory.CreateClient();
        await manager.AuthenticateAsCatalogManagerAsync(factory);
        using var response = await UploadAsync(manager, path, "not an Excel workbook"u8.ToArray());
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ImportError>();
        Assert.Contains(".xlsx", error!.Error);
    }

    [Fact]
    public async Task GrammarCreateAndImport_UsePatternMeaningAndLevelAsTheKey()
    {
        using var manager = factory.CreateClient();
        await manager.AuthenticateAsCatalogManagerAsync(factory);
        const string catalog = "/api/grammarpoints";
        var original = new CreateGrammarPointCommand("〜次第", "ngay sau khi", null, null, JlptLevel.N2);
        using var created = await manager.PostAsJsonAsync(catalog, original);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        using var duplicate = await manager.PostAsJsonAsync(catalog, original with
        {
            Pattern = $" {original.Pattern} ",
            Meaning = $" {original.Meaning} ",
            ExampleSentence = "結果が出次第、連絡します。",
        });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        var otherMeaning = original with { Meaning = "tùy thuộc vào" };
        var otherLevel = original with { Level = JlptLevel.N1 };
        var template = await manager.GetByteArrayAsync($"{catalog}/import/template");
        using var package = new XLWorkbook(new MemoryStream(template));
        var sheet = package.Worksheet(1);
        sheet.Range(2, 1, 3, 5).Clear();
        var workbookRows = new[] { original, otherMeaning, otherLevel, otherLevel with { ExampleSentence = "別の例文" } };
        for (var i = 0; i < workbookRows.Length; i++)
        {
            var row = i + 2;
            sheet.Cell(row, 1).Value = workbookRows[i].Pattern;
            sheet.Cell(row, 2).Value = workbookRows[i].Meaning;
            sheet.Cell(row, 3).Value = workbookRows[i].ExampleSentence ?? string.Empty;
            sheet.Cell(row, 5).Value = (int)workbookRows[i].Level;
        }
        var workbook = SaveWorkbook(package);

        using var preview = await UploadAsync(manager, $"{catalog}/import/preview", workbook);
        preview.EnsureSuccessStatusCode();
        var previewSummary = (await preview.Content.ReadFromJsonAsync<PreviewSummary>())!;
        Assert.Equal(4, previewSummary.TotalRows);
        Assert.Equal(2, previewSummary.ReadyCount);
        Assert.Equal(2, previewSummary.SkippedDuplicateCount);
        Assert.Empty(previewSummary.Errors);

        using var addedAfterPreview = await manager.PostAsJsonAsync(catalog, otherMeaning);
        Assert.Equal(HttpStatusCode.Created, addedAfterPreview.StatusCode);
        using var imported = await UploadAsync(manager, $"{catalog}/import", workbook);
        imported.EnsureSuccessStatusCode();
        var summary = (await imported.Content.ReadFromJsonAsync<ImportSummary>())!;
        Assert.Equal(4, summary.TotalRows);
        Assert.Equal(1, summary.SuccessCount);
        Assert.Equal(3, summary.SkippedDuplicateCount);
        Assert.Empty(summary.Errors);

        var list = (await manager.GetFromJsonAsync<PagedGrammarPointResult>(
            $"{catalog}?search={Uri.EscapeDataString(original.Pattern)}"))!;
        Assert.Equal(3, list.TotalCount);
        Assert.Contains(list.Items, item => item.Level == otherLevel.Level && item.Meaning == otherLevel.Meaning);
    }

    [Fact]
    public async Task GrammarUpdate_RejectsAConflictingMeaningAndKeepsTheExistingContent()
    {
        using var manager = factory.CreateClient();
        await manager.AuthenticateAsCatalogManagerAsync(factory);
        const string catalog = "/api/grammarpoints";
        var original = new CreateGrammarPointCommand("〜に限る", "là tốt nhất", "前の例文", null, JlptLevel.N2);
        using var created = await manager.PostAsJsonAsync(catalog, original);
        var id = await created.Content.ReadFromJsonAsync<Guid>();
        const string existingMeaning = "chỉ giới hạn ở";
        using var other = await manager.PostAsJsonAsync(catalog, original with { Meaning = existingMeaning });
        Assert.Equal(HttpStatusCode.Created, other.StatusCode);

        var content = new UpdateGrammarPointContentCommand(id, $" {existingMeaning} ", "変更した例文", null);
        using var rejected = await manager.PutAsJsonAsync($"{catalog}/{id}/content", content);
        Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);
        var saved = (await manager.GetFromJsonAsync<GrammarPointDto>($"{catalog}/{id}"))!;
        Assert.Equal(original.Meaning, saved.Meaning);
        Assert.Equal(original.ExampleSentence, saved.ExampleSentence);

        using var updated = await manager.PutAsJsonAsync($"{catalog}/{id}/content", content with { Meaning = original.Meaning });
        Assert.Equal(HttpStatusCode.NoContent, updated.StatusCode);
    }

    [Fact]
    public async Task VocabImport_RechecksBothPartsOfTheKeyAfterPreview()
    {
        using var manager = factory.CreateClient();
        await manager.AuthenticateAsCatalogManagerAsync(factory);
        const string catalog = "/api/vocabs";
        var direct = new CreateVocabCommand("精査", "せいさ", "nghĩa có sẵn", null, null, JlptLevel.N1);

        using var existing = await manager.PostAsJsonAsync(catalog, direct);
        Assert.Equal(HttpStatusCode.Created, existing.StatusCode);
        var template = await manager.GetByteArrayAsync($"{catalog}/import/template");
        using var package = new XLWorkbook(new MemoryStream(template));
        var sheet = package.Worksheet(1);
        sheet.Cell(2, 1).Value = direct.Word;
        sheet.Cell(3, 1).Value = direct.Word;
        sheet.Cell(2, 2).Value = direct.Reading;
        const string newReading = "せいさべつ";
        sheet.Cell(3, 2).Value = newReading;
        var workbook = SaveWorkbook(package);

        using var preview = await UploadAsync(manager, $"{catalog}/import/preview", workbook);
        preview.EnsureSuccessStatusCode();
        var previewSummary = (await preview.Content.ReadFromJsonAsync<PreviewSummary>())!;
        Assert.Equal(1, previewSummary.ReadyCount);
        Assert.Equal(1, previewSummary.SkippedDuplicateCount);

        using var created = await manager.PostAsJsonAsync(catalog, direct with { Reading = newReading });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var imported = await UploadAsync(manager, $"{catalog}/import", workbook);
        imported.EnsureSuccessStatusCode();
        var importSummary = (await imported.Content.ReadFromJsonAsync<ImportSummary>())!;
        Assert.Equal(0, importSummary.SuccessCount);
        Assert.Equal(2, importSummary.SkippedDuplicateCount);
        Assert.Empty(importSummary.Errors);
    }

    [Fact]
    public async Task VocabCreateAndImports_CanRaceWithoutCreatingDuplicates()
    {
        using var manager = factory.CreateClient();
        await manager.AuthenticateAsCatalogManagerAsync(factory);
        const string catalog = "/api/vocabs";
        const string sharedWord = "同時単語";
        const string sharedReading = "どうじたんご";
        var template = await manager.GetByteArrayAsync($"{catalog}/import/template");
        using var package = new XLWorkbook(new MemoryStream(template));
        var sheet = package.Worksheet(1);
        sheet.Cell(2, 1).Value = sharedWord;
        sheet.Cell(2, 2).Value = sharedReading;
        sheet.Cell(3, 1).Value = "同時別語";
        sheet.Cell(3, 2).Value = "どうじべつご";
        var workbook = SaveWorkbook(package);
        var direct = new CreateVocabCommand($" {sharedWord} ", $" {sharedReading} ", "từ thử", null, null, JlptLevel.N3);

        var outcomes = await Task.WhenAll(
            UploadAsync(manager, $"{catalog}/import", workbook),
            UploadAsync(manager, $"{catalog}/import", workbook),
            manager.PostAsJsonAsync(catalog, direct));

        var inserted = 0;
        foreach (var outcome in outcomes.Take(2))
        {
            using (outcome)
            {
                outcome.EnsureSuccessStatusCode();
                var summary = (await outcome.Content.ReadFromJsonAsync<ImportSummary>())!;
                Assert.Empty(summary.Errors);
                Assert.Equal(2, summary.SuccessCount + summary.SkippedDuplicateCount);
                inserted += summary.SuccessCount;
            }
        }

        using var create = outcomes[2];
        Assert.Contains(create.StatusCode, new[] { HttpStatusCode.Created, HttpStatusCode.Conflict });
        Assert.Equal(2, inserted + (create.StatusCode == HttpStatusCode.Created ? 1 : 0));

        using var duplicate = await manager.PostAsJsonAsync(catalog, direct with { Level = JlptLevel.N1 });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        var list = (await manager.GetFromJsonAsync<PagedVocabResult>($"{catalog}?search={Uri.EscapeDataString("同時")}"))!;
        Assert.Equal(2, list.TotalCount);
        Assert.Single(list.Items, vocab => vocab.Word == sharedWord && vocab.Reading == sharedReading);
    }

    private static async Task<HttpResponseMessage> UploadAsync(HttpClient client, string path, byte[] bytes)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(bytes), "file", "catalog.xlsx");
        return await client.PostAsync(path, form);
    }

    public sealed record ImportSummary(int TotalRows, int SuccessCount, int SkippedDuplicateCount, List<RowError> Errors);
    public sealed record PreviewSummary(int TotalRows, int ReadyCount, int SkippedDuplicateCount, List<RowError> Errors);
    public sealed record RowError(int RowNumber, string Message);
    public sealed record ImportError(string Error);
    private static byte[] SaveWorkbook(XLWorkbook workbook)
    {
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }
}
