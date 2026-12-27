using System.Text.Json;
using JlptTrainer.Application.PathProgress;
using JlptTrainer.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace JlptTrainer.Infrastructure.Persistence;

public sealed class PathProgressStore(ApplicationDbContext dbContext) : IPathProgressStore
{
    public async Task<IReadOnlyList<PathProgressDto>> LoadAsync(Guid userId, CancellationToken cancellationToken)
    {
        var lessons = await dbContext.Set<PathLesson>().AsNoTracking()
            .Where(lesson => lesson.UserId == userId)
            .OrderBy(lesson => lesson.OpenedAt == null).ThenByDescending(lesson => lesson.OpenedAt).ThenBy(lesson => lesson.LessonId)
            .ToListAsync(cancellationToken);

        return lessons.GroupBy(lesson => lesson.Level)
            .Select(path => new PathProgressDto(path.Key, path.First().LessonId, path.Select(lesson => new LessonProgress(
                lesson.LessonId, lesson.Step, lesson.Missed, lesson.Round, lesson.Recap, lesson.Completed)).ToArray()))
            .ToArray();
    }

    public Task MergeAsync(
        Guid userId, JlptLevel level, string active, IReadOnlyList<LessonProgress> lessons, DateTimeOffset openedAt,
        CancellationToken cancellationToken)
    {
        var json = JsonSerializer.Serialize(lessons, JsonSerializerOptions.Web);
        // The fixed order lets two devices send overlapping lessons without a lock cycle.
        return dbContext.Database.ExecuteSqlAsync($"""
            INSERT INTO path_lessons AS saved (user_id, level, lesson_id, step, missed, round, recap, completed, opened_at)
            SELECT {userId}, {(int)level}, id, step, missed, round, recap, completed, CASE WHEN id = {active} THEN {openedAt} END
            FROM jsonb_to_recordset({json}::jsonb)
                AS sent(id text, step integer, missed integer[], round integer, recap boolean, completed boolean)
            ORDER BY id
            ON CONFLICT (user_id, level, lesson_id) DO UPDATE SET
                step = CASE WHEN (EXCLUDED.round, EXCLUDED.step) > (saved.round, saved.step) THEN EXCLUDED.step ELSE saved.step END,
                round = GREATEST(EXCLUDED.round, saved.round),
                missed = CASE
                    WHEN (EXCLUDED.round, EXCLUDED.step) > (saved.round, saved.step) THEN EXCLUDED.missed
                    WHEN (EXCLUDED.round, EXCLUDED.step) < (saved.round, saved.step) THEN saved.missed
                    ELSE ARRAY(SELECT unnest(saved.missed) UNION SELECT unnest(EXCLUDED.missed) ORDER BY 1)
                END,
                recap = CASE
                    WHEN (EXCLUDED.round, EXCLUDED.step) > (saved.round, saved.step) THEN EXCLUDED.recap
                    WHEN (EXCLUDED.round, EXCLUDED.step) < (saved.round, saved.step) THEN saved.recap
                    ELSE saved.recap OR EXCLUDED.recap
                END,
                completed = saved.completed OR EXCLUDED.completed,
                opened_at = GREATEST(saved.opened_at, EXCLUDED.opened_at)
            """, cancellationToken);
    }
}
