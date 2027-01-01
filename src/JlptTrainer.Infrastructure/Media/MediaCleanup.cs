using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Domain.Common;
using JlptTrainer.Domain.Entities;
using JlptTrainer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace JlptTrainer.Infrastructure.Media;

public sealed class MediaCleanup(IServiceScopeFactory scopes, IMediaObjectStorage storage, MediaCleanupSchedule schedule,
    TimeProvider clock, ILogger<MediaCleanup> logger) : BackgroundService
{
    // Every scan wakes a database that sleeps when idle, so scans are kept this far apart.
    private static readonly TimeSpan longestWait = TimeSpan.FromDays(1);
    private static readonly TimeSpan shortestWait = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan retryDelay = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!storage.IsConfigured) return;
        var next = clock.GetUtcNow();
        while (true)
        {
            await schedule.WaitAsync(next, stoppingToken);
            try
            {
                await DeleteDueAsync(stoppingToken);
                next = await FindNextAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Could not process pending media objects.");
                next = clock.GetUtcNow() + retryDelay;
            }
        }
    }

    private async Task DeleteDueAsync(CancellationToken ct)
    {
        for (var i = 0; i < 20; i++)
        {
            var now = clock.GetUtcNow();
            var image = await DeleteOneAsync<VocabImage>($"""
                SELECT * FROM vocab_images WHERE vocab_id IS NULL AND cleanup_after <= {now}
                ORDER BY cleanup_after LIMIT 1 FOR UPDATE SKIP LOCKED
                """, ct);
            var video = await DeleteOneAsync<VideoLesson>($"""
                SELECT * FROM video_lessons WHERE published_at IS NULL AND cleanup_after <= {now}
                ORDER BY cleanup_after LIMIT 1 FOR UPDATE SKIP LOCKED
                """, ct);
            var audio = await DeleteOneAsync<AudioLesson>($"""
                SELECT * FROM audio_lessons WHERE published_at IS NULL AND cleanup_after <= {now}
                ORDER BY cleanup_after LIMIT 1 FOR UPDATE SKIP LOCKED
                """, ct, lesson => lesson.CoverKey);
            if (!image && !video && !audio) break;
        }
    }

    private async Task<DateTimeOffset> FindNextAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var due = await db.Database.SqlQuery<DateTimeOffset?>($"""
            SELECT min(cleanup_after) AS "Value" FROM (
                SELECT cleanup_after FROM vocab_images WHERE vocab_id IS NULL
                UNION ALL SELECT cleanup_after FROM video_lessons WHERE published_at IS NULL
                UNION ALL SELECT cleanup_after FROM audio_lessons WHERE published_at IS NULL) AS pending
            """).SingleAsync(ct);
        var now = clock.GetUtcNow();
        if (due is null || due > now + longestWait) return now + longestWait;
        return due < now + shortestWait ? now + shortestWait : due.Value;
    }

    private async Task<bool> DeleteOneAsync<T>(FormattableString sql, CancellationToken ct, Func<T, string>? otherKey = null)
        where T : class, IStoredMediaObject
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var result = await db.Set<T>().FromSql(sql).ToListAsync(ct);
        if (result.Count == 0) return false;

        var media = result[0];
        try
        {
            await storage.DeleteAsync(media.ObjectKey, ct);
            if (otherKey is not null) await storage.DeleteAsync(otherKey(media), ct);
            db.Remove(media);
        }
        catch (ExternalServiceException)
        {
            media.CleanupAfter = clock.GetUtcNow() + retryDelay;
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }
}
