using JlptTrainer.Application.Kanjis;
using JlptTrainer.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace JlptTrainer.Infrastructure.Persistence;

public sealed class KanjiCatalogWriter(ApplicationDbContext dbContext) : IKanjiCatalogWriter
{
    public Task<int> InsertMissingAsync(IReadOnlyList<Kanji> kanjis, CancellationToken cancellationToken)
    {
        if (kanjis.Count == 0)
        {
            return Task.FromResult(0);
        }

        var ids = kanjis.Select(kanji => kanji.Id).ToArray();
        var characters = kanjis.Select(kanji => kanji.Character).ToArray();
        var onYomi = kanjis.Select(kanji => kanji.OnYomi).ToArray();
        var kunYomi = kanjis.Select(kanji => kanji.KunYomi).ToArray();
        var meanings = kanjis.Select(kanji => kanji.Meaning).ToArray();
        var strokeCounts = kanjis.Select(kanji => kanji.StrokeCount).ToArray();
        var levels = kanjis.Select(kanji => (int)kanji.Level).ToArray();
        var createdAt = kanjis.Select(kanji => kanji.CreatedAt).ToArray();

        // Acquire conflicting index entries in the same order for overlapping imports.
        return dbContext.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO kanjis (id, "character", on_yomi, kun_yomi, meaning, stroke_count, level, created_at)
            SELECT entry.id, entry."character", entry.on_yomi, entry.kun_yomi,
                   entry.meaning, entry.stroke_count, entry.level, entry.created_at
            FROM unnest({ids}::uuid[], {characters}::text[], {onYomi}::text[], {kunYomi}::text[],
                        {meanings}::text[], {strokeCounts}::integer[], {levels}::integer[], {createdAt}::timestamptz[])
                AS entry(id, "character", on_yomi, kun_yomi, meaning, stroke_count, level, created_at)
            ORDER BY entry."character"
            ON CONFLICT ("character") WHERE retired_at IS NULL DO NOTHING
            """, cancellationToken);
    }
}
