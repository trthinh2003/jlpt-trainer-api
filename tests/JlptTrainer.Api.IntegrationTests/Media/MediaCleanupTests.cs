using System.Threading.Channels;
using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Domain.Entities;
using JlptTrainer.Domain.Enums;
using JlptTrainer.Infrastructure.Media;
using JlptTrainer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace JlptTrainer.Api.IntegrationTests.Media;

public sealed class MediaCleanupTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>
{
    [Fact]
    public async Task DatabaseIsOnlyReadWhenAFileIsDue()
    {
        var clock = new TimerClock();
        var storage = new Storage();
        var schedule = new MediaCleanupSchedule(clock);
        await AddAsync(new VocabImage { ObjectKey = "overdue", CleanupAfter = clock.Now.AddMinutes(-5) },
            new VideoLesson { Id = Guid.NewGuid(), Title = "Draft", Level = JlptLevel.N5, ObjectKey = "draft", CleanupAfter = clock.Now.AddHours(3) },
            new VideoLesson { Id = Guid.NewGuid(), Title = "Live", Level = JlptLevel.N5, ObjectKey = "live",
                PublishedAt = clock.Now, CleanupAfter = clock.Now.AddHours(1) });
        using var cleanup = new MediaCleanup(factory.Services.GetRequiredService<IServiceScopeFactory>(), storage, schedule,
            clock, NullLogger<MediaCleanup>.Instance);
        await cleanup.StartAsync(default);

        // It sleeps until the draft expires, and the lesson on show keeps its file.
        Assert.Equal(TimeSpan.FromHours(3), await clock.NextWaitAsync());
        Assert.Equal(["overdue"], storage.Deleted);

        await AddAsync(new VocabImage { ObjectKey = "replaced", CleanupAfter = clock.Now.AddMinutes(5) });
        schedule.Add(clock.Now.AddMinutes(5));
        Assert.Equal(TimeSpan.FromMinutes(5), await clock.NextWaitAsync());
        clock.Elapse();
        Assert.Equal(new TimeSpan(2, 55, 0), await clock.NextWaitAsync());
        Assert.Equal(["overdue", "replaced"], storage.Deleted);

        storage.Offline = true;
        clock.Elapse();
        Assert.Equal(TimeSpan.FromHours(1), await clock.NextWaitAsync());
        storage.Offline = false;
        clock.Elapse();
        Assert.Equal(TimeSpan.FromDays(1), await clock.NextWaitAsync());
        Assert.Equal(["overdue", "replaced", "draft"], storage.Deleted);

        await cleanup.StopAsync(default);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal("live", (await db.VideoLessons.SingleAsync()).ObjectKey);
        Assert.False(await db.Set<VocabImage>().AnyAsync());
    }

    private async Task AddAsync(params object[] rows)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.AddRange(rows);
        await db.SaveChangesAsync();
    }

    private sealed class Storage : IMediaObjectStorage
    {
        public List<string> Deleted { get; } = [];
        public bool Offline { get; set; }
        public bool IsConfigured => true;
        public Task UploadAsync(string key, Stream stream, string contentType, CancellationToken ct) => Task.CompletedTask;
        public Task<string> SignReadAsync(string key, DateTimeOffset expiresAt, CancellationToken ct) => Task.FromResult(key);
        public Task DeleteAsync(string key, CancellationToken ct)
        {
            if (Offline) throw new ExternalServiceException("S3", "Offline");
            Deleted.Add(key);
            return Task.CompletedTask;
        }
    }

    private sealed class TimerClock : TimeProvider
    {
        private readonly Channel<Timer> started = Channel.CreateUnbounded<Timer>();
        private Timer? current;

        public DateTimeOffset Now { get; private set; } = new(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;

        public async Task<TimeSpan> NextWaitAsync()
        {
            current = await started.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(20));
            return current.DueTime;
        }

        public void Elapse()
        {
            Now += current!.DueTime;
            current.Ring();
        }

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = new Timer(() => callback(state), dueTime);
            started.Writer.TryWrite(timer);
            return timer;
        }

        private sealed class Timer(Action ring, TimeSpan dueTime) : ITimer
        {
            public TimeSpan DueTime => dueTime;
            public void Ring() => ring();
            public bool Change(TimeSpan due, TimeSpan period) => true;
            public void Dispose() { }
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}
