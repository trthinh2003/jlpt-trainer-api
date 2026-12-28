using JlptTrainer.Application.Common.Helpers;
using JlptTrainer.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace JlptTrainer.Application.ReviewReminders;

public sealed record SendReviewReminders : IRequest<int>;

// Mỗi lượt bắt đầu sau người cuối đã thử. PostgreSQL vẫn quyết định ai được nhận thư.
public sealed class ReviewReminderCursor
{
    private readonly Lock _gate = new();
    private Guid? _after;

    public Guid? After
    {
        get { lock (_gate) return _after; }
        set { lock (_gate) _after = value; }
    }
}

/// Mỗi người nhận tối đa một email mỗi ngày, và chỉ khi có thẻ đến hạn.
public sealed class SendReviewRemindersHandler(
    IApplicationDbContext db,
    IReviewReminderEmailSender email,
    ReviewReminderCursor cursor,
    TimeProvider clock,
    ILogger<SendReviewRemindersHandler> logger) : IRequestHandler<SendReviewReminders, int>
{
    private const int BatchSize = 100;
    private const int MaxFailuresInARow = 3;
    /// Máy chủ tắt quá lâu thì bỏ qua lượt nhắc hôm đó, thay vì gửi trễ nhiều giờ.
    private const int WindowHours = 2;

    public async Task<int> Handle(SendReviewReminders request, CancellationToken ct)
    {
        if (!email.Enabled) return 0;

        var now = clock.GetUtcNow();
        var local = VietnamTime.From(now);
        var today = DateOnly.FromDateTime(local.DateTime);
        var after = cursor.After;
        var recipients = await db.Users.AsNoTracking()
            .Where(user => user.ReviewReminderHour <= local.Hour && user.ReviewReminderHour > local.Hour - WindowHours
                && user.ReviewReminderToken != null
                && (user.ReviewReminderSentOn == null || user.ReviewReminderSentOn < today))
            .Select(user => new
            {
                user.Id, user.Email, user.ReviewReminderToken, user.ReviewReminderSentOn,
                DueCards = db.ReviewCards.Count(card => card.UserId == user.Id && card.NextReviewDate <= now)
            })
            .Where(user => user.DueCards > 0)
            .OrderBy(user => after.HasValue && user.Id.CompareTo(after.GetValueOrDefault()) <= 0)
            .ThenBy(user => user.Id)
            .Take(BatchSize)
            .ToListAsync(ct);

        var sent = 0;
        var failures = 0;
        foreach (var user in recipients)
        {
            cursor.After = user.Id;
            // Nhận lượt trước khi gửi, nên hai tiến trình API không gửi trùng và lời tắt vừa bấm có hiệu lực ngay.
            var claimed = await db.Users
                .Where(entry => entry.Id == user.Id && entry.ReviewReminderToken == user.ReviewReminderToken
                    && (entry.ReviewReminderSentOn == null || entry.ReviewReminderSentOn < today))
                .ExecuteUpdateAsync(update => update.SetProperty(entry => entry.ReviewReminderSentOn, today), ct);
            if (claimed == 0) continue;

            try
            {
                await email.SendAsync(new ReviewReminderEmail(user.Email, user.DueCards, user.ReviewReminderToken!.Value), ct);
                sent++;
                failures = 0;
            }
            catch (Exception exception) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning("A review reminder could not be sent ({ErrorType}).", exception.GetType().Name);
                // Địa chỉ bị từ chối vĩnh viễn ở bước RCPT. Giữ lượt hôm nay và thử lại vào ngày sau.
                if (exception is ReminderRecipientRejectedException)
                {
                    failures = 0;
                    continue;
                }
                await db.Users.Where(entry => entry.Id == user.Id && entry.ReviewReminderSentOn == today)
                    .ExecuteUpdateAsync(update => update.SetProperty(entry => entry.ReviewReminderSentOn, user.ReviewReminderSentOn), ct);
                if (++failures == MaxFailuresInARow) break;
            }
        }

        return sent;
    }
}
