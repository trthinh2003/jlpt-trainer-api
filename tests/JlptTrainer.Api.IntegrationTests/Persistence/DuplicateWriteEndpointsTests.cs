using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using JlptTrainer.Api.IntegrationTests.Catalog;
using JlptTrainer.Application.Auth.Commands.Register;
using JlptTrainer.Application.Kanjis.Commands.CreateKanji;
using JlptTrainer.Domain.Entities;
using JlptTrainer.Domain.Enums;
using JlptTrainer.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using ClosedXML.Excel;

namespace JlptTrainer.Api.IntegrationTests.Persistence;

public sealed class DuplicateWriteEndpointsTests(DuplicateWriteFactory factory) : IClassFixture<DuplicateWriteFactory>
{
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(15);

    [Fact]
    public async Task Register_ConcurrentRequestsWithSameEmail_ReturnOkAndConflict()
    {
        using var client = factory.CreateClient();
        var command = new RegisterCommand(DuplicateWriteFactory.ConcurrentEmail, "Initial123", "Duplicate Test");
        var pending = client.PostAsJsonAsync("/api/auth/register", command);
        try
        {
            await factory.UserGate.FirstSave.Task.WaitAsync(TestTimeout);
            using var winner = await client.PostAsJsonAsync("/api/auth/register", command);
            Assert.Equal(HttpStatusCode.OK, winner.StatusCode);
        }
        finally
        {
            factory.UserGate.Release.TrySetResult();
        }

        using var duplicate = await pending.WaitAsync(TestTimeout);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
    }

    [Fact]
    public async Task KanjiImport_ConcurrentCreate_CountsTheDuplicateAndSavesTheOtherRow()
    {
        using var client = factory.CreateClient();
        await client.AuthenticateAsCatalogManagerAsync(factory);
        const string catalog = "/api/kanjis";
        const string sharedCharacter = "織";
        const string otherCharacter = "飾";
        var template = await client.GetByteArrayAsync($"{catalog}/import/template");
        using var package = new XLWorkbook(new MemoryStream(template));
        var sheet = package.Worksheet(1);
        sheet.Cell(2, 1).Value = sharedCharacter;
        sheet.Cell(3, 1).Value = otherCharacter;

        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(SaveWorkbook(package)), "file", "kanji.xlsx");
        var pending = client.PostAsync($"{catalog}/import", form);
        try
        {
            await factory.KanjiGate.BulkInsert.Task.WaitAsync(TestTimeout);
            var command = new CreateKanjiCommand(sharedCharacter, "ショク", "おる", "dệt", 18, JlptLevel.N2);
            var responses = await Task.WhenAll(
                client.PostAsJsonAsync(catalog, command),
                client.PostAsJsonAsync(catalog, command));
            using var first = responses[0];
            using var second = responses[1];
            Assert.Equal(new[] { HttpStatusCode.Created, HttpStatusCode.Conflict },
                responses.Select(response => response.StatusCode).Order().ToArray());
        }
        finally
        {
            factory.KanjiGate.Release.TrySetResult();
        }

        using var imported = await pending.WaitAsync(TestTimeout);
        imported.EnsureSuccessStatusCode();
        var summary = await imported.Content.ReadFromJsonAsync<CatalogImportEndpointsTests.ImportSummary>();
        Assert.NotNull(summary);
        Assert.Equal(2, summary.TotalRows);
        Assert.Equal(1, summary.SuccessCount);
        Assert.Equal(1, summary.SkippedDuplicateCount);
        Assert.Empty(summary.Errors);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal("dệt", (await db.Kanjis.SingleAsync(kanji => kanji.Character == sharedCharacter)).Meaning);
        Assert.True(await db.Kanjis.AnyAsync(kanji => kanji.Character == otherCharacter));
    }
    private static byte[] SaveWorkbook(XLWorkbook workbook)
    {
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }
}

public sealed class DuplicateWriteFactory : CustomWebApplicationFactory
{
    internal const string ConcurrentEmail = "duplicate-write@example.com";
    internal UserSaveGate UserGate { get; } = new();
    internal KanjiInsertGate KanjiGate { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
            services.ConfigureDbContext<ApplicationDbContext>(options => options.AddInterceptors(UserGate, KanjiGate)));
    }

    internal sealed class UserSaveGate : SaveChangesInterceptor
    {
        public TaskCompletionSource FirstSave { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            var registering = eventData.Context?.ChangeTracker.Entries<User>()
                .Any(entry => entry.State == EntityState.Added && entry.Entity.Email == ConcurrentEmail) == true;
            if (registering && FirstSave.TrySetResult())
            {
                await Release.Task.WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);
            }
            return result;
        }
    }

    internal sealed class KanjiInsertGate : DbCommandInterceptor
    {
        public TaskCompletionSource BulkInsert { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.StartsWith("INSERT INTO kanjis", StringComparison.Ordinal) &&
                command.Parameters.Cast<DbParameter>().Any(parameter => parameter.Value is Guid[] { Length: 2 }))
            {
                BulkInsert.TrySetResult();
                await Release.Task.WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);
            }
            return result;
        }
    }
}
