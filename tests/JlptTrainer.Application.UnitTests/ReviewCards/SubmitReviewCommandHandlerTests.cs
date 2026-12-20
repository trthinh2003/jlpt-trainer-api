using FluentAssertions;
using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Application.ReviewCards.Commands.SubmitReview;
using JlptTrainer.Domain.Entities;
using JlptTrainer.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace JlptTrainer.Application.UnitTests.ReviewCards;

public class SubmitReviewCommandHandlerTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = new DateTimeOffset(2026, 12, 31, 23, 59, 59, TimeSpan.Zero).AddTicks(9999999);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public async Task EarlyReview_UsesMicrosecondsAndRecordsOwnershipAndRequest()
    {
        await using var db = new ApplicationDbContextFake();
        var user = Guid.NewGuid();
        var clock = new Clock();
        var card = new ReviewCard(user, CardType.Vocab, Guid.NewGuid(), SrsCalculator.InitialState(clock.Now.AddDays(5)));
        db.ReviewCards.Add(card);
        await db.SaveChangesAsync();
        var current = Substitute.For<ICurrentUserService>();
        current.UserId.Returns(user);
        var requestId = Guid.NewGuid();

        var result = await new SubmitReviewCommandHandler(db, current, clock)
            .Handle(new(card.Id, ReviewGrade.Good, requestId), default);

        var at = clock.Now.AddTicks(-9);
        result.NextReviewDate.Should().Be(at.AddDays(1));
        card.LastReviewedAt.Should().Be(at);
        card.Repetitions.Should().Be(1);
        var review = await db.ReviewEvents.SingleAsync();
        review.UserId.Should().Be(user);
        review.ReviewCardId.Should().Be(card.Id);
        review.Grade.Should().Be(ReviewGrade.Good);
        review.RequestId.Should().Be(requestId);
        review.ReviewedAt.Should().Be(at);
    }

    [Fact]
    public async Task RetryAfterAnotherReview_ReturnsOriginalScheduleWithoutChangingCurrentSchedule()
    {
        await using var db = new ApplicationDbContextFake();
        var user = Guid.NewGuid();
        var clock = new Clock();
        var card = new ReviewCard(user, CardType.Vocab, Guid.NewGuid(), SrsCalculator.InitialState(clock.Now));
        var other = new ReviewCard(user, CardType.Vocab, Guid.NewGuid(), SrsCalculator.InitialState(clock.Now));
        db.ReviewCards.AddRange(card, other);
        await db.SaveChangesAsync();
        var current = Substitute.For<ICurrentUserService>();
        current.UserId.Returns(user);
        var handler = new SubmitReviewCommandHandler(db, current, clock);
        var a = new SubmitReviewCommand(card.Id, ReviewGrade.Good, Guid.NewGuid());
        var first = await handler.Handle(a, default);
        clock.Now = clock.Now.AddDays(1);
        var second = await handler.Handle(new(card.Id, ReviewGrade.Good, Guid.NewGuid()), default);
        var retry = await handler.Handle(a, default);
        retry.Should().Be(first);
        card.NextReviewDate.Should().Be(second.NextReviewDate);
        (await db.ReviewEvents.CountAsync()).Should().Be(2);
        await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(a with { Grade = ReviewGrade.Easy }, default));
        await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(a with { ReviewCardId = other.Id }, default));
        (await db.ReviewEvents.CountAsync()).Should().Be(2);
    }

    [Fact]
    public async Task MissingOrOtherUsersCard_DoesNotChangeScheduleOrAddEvent()
    {
        await using var db = new ApplicationDbContextFake();
        var clock = new Clock();
        var card = new ReviewCard(Guid.NewGuid(), CardType.Vocab, Guid.NewGuid(), SrsCalculator.InitialState(clock.Now));
        db.ReviewCards.Add(card);
        await db.SaveChangesAsync();
        var current = Substitute.For<ICurrentUserService>();
        current.UserId.Returns(Guid.NewGuid());
        var handler = new SubmitReviewCommandHandler(db, current, clock);
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => handler.Handle(new(card.Id, ReviewGrade.Good), default));
        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(new(Guid.NewGuid(), ReviewGrade.Good), default));
        card.Version.Should().Be(0);
        card.NextReviewDate.Should().Be(clock.Now);
        db.ReviewEvents.Should().BeEmpty();
    }

    [Fact]
    public async Task SameRequestIdForDifferentUsers_DoesNotShareReviewResult()
    {
        await using var db = new ApplicationDbContextFake();
        var clock = new Clock();
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var ca = new ReviewCard(a, CardType.Vocab, Guid.NewGuid(), SrsCalculator.InitialState(clock.Now));
        var cb = new ReviewCard(b, CardType.Vocab, Guid.NewGuid(), SrsCalculator.InitialState(clock.Now));
        db.ReviewCards.AddRange(ca, cb);
        await db.SaveChangesAsync();
        var current = Substitute.For<ICurrentUserService>();
        var handler = new SubmitReviewCommandHandler(db, current, clock);
        var request = Guid.NewGuid();
        current.UserId.Returns(a);
        var first = await handler.Handle(new(ca.Id, ReviewGrade.Good, request), default);
        current.UserId.Returns(b);
        var second = await handler.Handle(new(cb.Id, ReviewGrade.Again, request), default);
        first.ReviewCardId.Should().Be(ca.Id);
        second.ReviewCardId.Should().Be(cb.Id);
        (await db.ReviewEvents.CountAsync()).Should().Be(2);
    }
}
