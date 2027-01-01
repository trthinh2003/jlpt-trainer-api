using System.Threading.Channels;
using JlptTrainer.Application.Common.Interfaces;

namespace JlptTrainer.Infrastructure.Media;

public sealed class MediaCleanupSchedule(TimeProvider clock) : IMediaCleanupSchedule
{
    private readonly Channel<DateTimeOffset> added = Channel.CreateUnbounded<DateTimeOffset>();

    public void Add(DateTimeOffset dueAt) => added.Writer.TryWrite(dueAt);

    /// <summary>Waits until <paramref name="next"/>, or less when an earlier file is added.</summary>
    public async Task WaitAsync(DateTimeOffset next, CancellationToken ct)
    {
        while (true)
        {
            while (added.Reader.TryRead(out var dueAt))
                if (dueAt < next) next = dueAt;
            var delay = next - clock.GetUtcNow();
            if (delay <= TimeSpan.Zero) return;

            using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
            await Task.WhenAny(Task.Delay(delay, clock, stop.Token), added.Reader.WaitToReadAsync(stop.Token).AsTask());
            await stop.CancelAsync();
            ct.ThrowIfCancellationRequested();
        }
    }
}
