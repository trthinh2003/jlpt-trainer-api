using JlptTrainer.Domain.Enums;
using JlptTrainer.Domain.ValueObjects;

namespace JlptTrainer.Domain.Entities;

public sealed class ReviewEvent
{
    private ReviewEvent() { }

    /// Tạo trước khi thẻ nhận lịch mới, để lượt ôn giữ được lịch cũ cho việc hoàn tác.
    public ReviewEvent(ReviewCard card, SrsResult result, ReviewGrade grade, DateTimeOffset reviewedAt, Guid? requestId)
    {
        UserId = card.UserId;
        ReviewCardId = card.Id;
        Grade = grade;
        ReviewedAt = reviewedAt;
        RequestId = requestId;
        IntervalDays = result.IntervalDays;
        NextReviewDate = result.NextReviewDate;
        CardVersion = card.Version + 1;
        PreviousEaseFactor = card.EaseFactor;
        PreviousIntervalDays = card.IntervalDays;
        PreviousRepetitions = card.Repetitions;
        PreviousNextReviewDate = card.NextReviewDate;
        PreviousReviewedAt = card.LastReviewedAt;
    }

    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid UserId { get; private set; }
    public Guid ReviewCardId { get; private set; }
    public ReviewGrade? Grade { get; private set; }
    public DateTimeOffset ReviewedAt { get; private set; }
    public Guid? RequestId { get; private set; }
    public int IntervalDays { get; private set; }
    public DateTimeOffset NextReviewDate { get; private set; }

    /// Version của thẻ ngay sau lượt ôn. Lượt ôn cũ, trước khi có hoàn tác, để trống các cột từ đây trở xuống.
    public int? CardVersion { get; private set; }
    public double? PreviousEaseFactor { get; private set; }
    public int? PreviousIntervalDays { get; private set; }
    public int? PreviousRepetitions { get; private set; }
    public DateTimeOffset? PreviousNextReviewDate { get; private set; }
    public DateTimeOffset? PreviousReviewedAt { get; private set; }
    public DateTimeOffset? UndoneAt { get; private set; }

    internal SrsResult? PreviousSchedule =>
        PreviousEaseFactor is { } ease && PreviousIntervalDays is { } interval
        && PreviousRepetitions is { } repetitions && PreviousNextReviewDate is { } next
            ? new SrsResult(ease, interval, repetitions, next)
            : null;

    internal void MarkUndone(DateTimeOffset undoneAt) => UndoneAt = undoneAt;
}
