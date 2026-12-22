using JlptTrainer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace JlptTrainer.Api.IntegrationTests.Persistence;

public sealed class GrammarKeyMigrationTests(CustomWebApplicationFactory factory)
    : IClassFixture<CustomWebApplicationFactory>
{
    [Fact]
    public async Task MigrationWithDuplicateGrammarKeys_StopsAndPreservesBothExistingRows()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261129025928_AddStudyRecommendationOffers");

        // The current model has columns that this older schema lacks, so the rows go in as SQL.
        string[] examples = ["最初の例", "次の例"];
        foreach (var example in examples)
        {
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO grammar_points (id, pattern, meaning, example_sentence, level, created_at)
                VALUES ({Guid.NewGuid()}, '〜つつ', 'trong khi', {example}, 5, now())
                """);
        }

        var failure = await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync());
        Assert.Contains("Duplicate grammar keys found", failure.MessageText);
        var saved = await db.Database
            .SqlQuery<string>($"SELECT example_sentence AS \"Value\" FROM grammar_points WHERE pattern = '〜つつ'").ToListAsync();
        Assert.Equal(examples.Order(), saved.Order());
        Assert.Contains("20261206052849_EnforceUniqueGrammarKeys", await db.Database.GetPendingMigrationsAsync());
    }
}
