using System.Text.Json;
using JlptTrainer.Application.TalkResults;
using Microsoft.EntityFrameworkCore;

namespace JlptTrainer.Infrastructure.Persistence;

public sealed class TalkResultStore(ApplicationDbContext dbContext) : ITalkResultStore
{
    public async Task<IReadOnlyList<TalkResult>> LoadAsync(Guid userId, CancellationToken cancellationToken) =>
        await dbContext.Set<SavedTalk>()
            .Where(talk => talk.UserId == userId)
            .OrderBy(talk => talk.TalkId)
            .Select(talk => new TalkResult(talk.TalkId, talk.Slips))
            .ToListAsync(cancellationToken);

    public Task MergeAsync(Guid userId, IReadOnlyList<TalkResult> results, CancellationToken cancellationToken)
    {
        var json = JsonSerializer.Serialize(results, JsonSerializerOptions.Web);
        // The fixed order lets two devices send overlapping results without a lock cycle.
        return dbContext.Database.ExecuteSqlAsync($"""
            INSERT INTO talk_results AS saved (user_id, talk_id, slips)
            SELECT {userId}, id, slips FROM jsonb_to_recordset({json}::jsonb) AS sent(id text, slips integer) ORDER BY id
            ON CONFLICT (user_id, talk_id) DO UPDATE SET slips = EXCLUDED.slips WHERE EXCLUDED.slips < saved.slips
            """, cancellationToken);
    }
}
