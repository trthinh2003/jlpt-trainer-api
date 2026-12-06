using JlptTrainer.Domain.Entities;
using JlptTrainer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace JlptTrainer.Api.IntegrationTests;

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

        var first = new GrammarPoint { Pattern = "〜つつ", Meaning = "trong khi", ExampleSentence = "最初の例" };
        var second = new GrammarPoint { Pattern = first.Pattern, Meaning = first.Meaning, ExampleSentence = "次の例" };
        db.GrammarPoints.AddRange(first, second);
        await db.SaveChangesAsync();

        var failure = await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync());
        Assert.Contains("Duplicate grammar keys found", failure.MessageText);
        var saved = await db.GrammarPoints.AsNoTracking().Where(item => item.Pattern == first.Pattern)
            .Select(item => item.ExampleSentence).ToListAsync();
        Assert.Equal(new[] { first.ExampleSentence, second.ExampleSentence }.Order(), saved.Order());
        Assert.Contains("20261206052849_EnforceUniqueGrammarKeys", await db.Database.GetPendingMigrationsAsync());
    }
}
