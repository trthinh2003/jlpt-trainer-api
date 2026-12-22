using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Application.GrammarPoints;
using JlptTrainer.Domain.Entities;
using JlptTrainer.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace JlptTrainer.Infrastructure.Persistence;

public sealed class GrammarCatalogWriter(ApplicationDbContext dbContext) : IGrammarCatalogWriter
{
    public Task<int> InsertMissingAsync(IReadOnlyList<GrammarPoint> grammarPoints, CancellationToken cancellationToken)
    {
        if (grammarPoints.Count == 0)
        {
            return Task.FromResult(0);
        }

        var ids = grammarPoints.Select(item => item.Id).ToArray();
        var patterns = grammarPoints.Select(item => item.Pattern).ToArray();
        var meanings = grammarPoints.Select(item => item.Meaning).ToArray();
        var examples = grammarPoints.Select(item => item.ExampleSentence).ToArray();
        var exampleMeanings = grammarPoints.Select(item => item.ExampleSentenceMeaning).ToArray();
        var levels = grammarPoints.Select(item => (int)item.Level).ToArray();
        var createdAt = grammarPoints.Select(item => item.CreatedAt).ToArray();

        // Acquire conflicting index entries in the same order for overlapping imports.
        return dbContext.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO grammar_points (id, pattern, meaning, example_sentence, example_sentence_meaning, level, created_at)
            SELECT entry.id, entry.pattern, entry.meaning, entry.example_sentence,
                   entry.example_sentence_meaning, entry.level, entry.created_at
            FROM unnest({ids}::uuid[], {patterns}::text[], {meanings}::text[], {examples}::text[],
                        {exampleMeanings}::text[], {levels}::integer[], {createdAt}::timestamptz[])
                AS entry(id, pattern, meaning, example_sentence, example_sentence_meaning, level, created_at)
            ORDER BY entry.pattern, entry.meaning, entry.level
            ON CONFLICT (pattern, meaning, level) WHERE retired_at IS NULL DO NOTHING
            """, cancellationToken);
    }

    public async Task<bool> UpdateContentAsync(Guid id, string meaning, string? exampleSentence,
        string? exampleSentenceMeaning, CancellationToken cancellationToken)
    {
        try
        {
            var updated = await dbContext.GrammarPoints.Where(item => item.Id == id)
                .ExecuteUpdateAsync(update => update
                    .SetProperty(item => item.Meaning, meaning)
                    .SetProperty(item => item.ExampleSentence, exampleSentence)
                    .SetProperty(item => item.ExampleSentenceMeaning, exampleSentenceMeaning), cancellationToken);
            return updated == 1;
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.UniqueViolation &&
            exception.ConstraintName == GrammarPointConfiguration.CatalogKeyIndexName)
        {
            throw new ConflictException(IGrammarCatalogWriter.DuplicateMessage);
        }
    }
}
