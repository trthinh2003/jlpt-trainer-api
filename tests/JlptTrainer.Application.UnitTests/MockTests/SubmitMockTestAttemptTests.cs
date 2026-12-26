using FluentAssertions;
using FluentValidation;
using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Application.MockTests.Commands.SubmitMockTestAttempt;
using JlptTrainer.Domain.Entities;
using JlptTrainer.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace JlptTrainer.Application.UnitTests.MockTests;

public class SubmitMockTestAttemptTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static MockTestAttempt Attempt(Guid user, Clock clock)
    {
        var attempt = new MockTestAttempt(user, CardType.Kanji, JlptLevel.N5, clock.Now.AddMinutes(-2), clock.Now.AddMinutes(1));
        foreach (var (position, correct) in new[] { (2, 3), (1, 0), (0, 2) })
            attempt.Questions.Add(new MockTestAttemptQuestion(position, Guid.NewGuid(), "word", "reading", ["a", "b", "c", "d"], correct));
        return attempt;
    }

    [Fact]
    public void Validator_EnforcesCountAndChoiceBoundsAndAllowsNull()
    {
        var validator = new SubmitMockTestAttemptCommandValidator();
        foreach (var values in new int?[][] { [null], Enumerable.Repeat<int?>(0, 50).ToArray() })
            validator.Validate(new SubmitMockTestAttemptCommand(Guid.NewGuid(), values)).IsValid.Should().BeTrue();
        foreach (var values in new int?[][] { [], Enumerable.Repeat<int?>(0, 51).ToArray(), [-1], [4] })
            validator.Validate(new SubmitMockTestAttemptCommand(Guid.NewGuid(), values)).IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task Submit_UsesPositionAndServerDurationAndPersistsSelections()
    {
        await using var db = new ApplicationDbContextFake();
        var user = Guid.NewGuid();
        var clock = new Clock();
        var attempt = Attempt(user, clock);
        db.MockTestAttempts.Add(attempt);
        await db.SaveChangesAsync();
        var current = Substitute.For<ICurrentUserService>();
        current.UserId.Returns(user);
        var handler = new SubmitMockTestAttemptCommandHandler(db, current, clock);
        var id = await handler.Handle(new(attempt.Id, [2, null, 1]), default);
        var result = await db.MockTests.SingleAsync();
        result.Id.Should().Be(id);
        result.CorrectAnswers.Should().Be(1);
        result.TotalQuestions.Should().Be(3);
        result.CardType.Should().Be(CardType.Kanji);
        result.Duration.Should().Be(TimeSpan.FromMinutes(2));
        result.SelectedChoices.Should().Equal(2, null, 1);
    }

    [Fact]
    public async Task WrongAnswerCount_DoesNotCreateResult()
    {
        await using var db = new ApplicationDbContextFake();
        var user = Guid.NewGuid();
        var clock = new Clock();
        var attempt = Attempt(user, clock);
        db.MockTestAttempts.Add(attempt);
        await db.SaveChangesAsync();
        var current = Substitute.For<ICurrentUserService>();
        current.UserId.Returns(user);
        var handler = new SubmitMockTestAttemptCommandHandler(db, current, clock);
        await Assert.ThrowsAsync<ValidationException>(() => handler.Handle(new(attempt.Id, [2]), default));
        db.MockTests.Should().BeEmpty();
    }

    [Theory]
    [InlineData(-1, true)]
    [InlineData(0, false)]
    [InlineData(1, false)]
    public async Task DeadlineBoundary_UsesServerTime(long ticksFromDeadline, bool accepted)
    {
        await using var db = new ApplicationDbContextFake();
        var user = Guid.NewGuid();
        var clock = new Clock();
        var attempt = Attempt(user, clock);
        db.MockTestAttempts.Add(attempt);
        await db.SaveChangesAsync();
        var current = Substitute.For<ICurrentUserService>();
        current.UserId.Returns(user);
        var handler = new SubmitMockTestAttemptCommandHandler(db, current, clock);
        clock.Now = attempt.ExpiresAt.AddTicks(ticksFromDeadline);
        if (accepted) await handler.Handle(new(attempt.Id, [2, null, 1]), default);
        else await Assert.ThrowsAsync<MockTestAttemptExpiredException>(() => handler.Handle(new(attempt.Id, [2, null, 1]), default));
        (await db.MockTests.CountAsync()).Should().Be(accepted ? 1 : 0);
    }

    [Fact]
    public async Task RetryAfterDeadline_ReturnsSameResultButChangedSelectionConflictsAndOtherUserCannotRead()
    {
        await using var db = new ApplicationDbContextFake();
        var user = Guid.NewGuid();
        var clock = new Clock();
        var attempt = Attempt(user, clock);
        db.MockTestAttempts.Add(attempt);
        await db.SaveChangesAsync();
        var current = Substitute.For<ICurrentUserService>();
        current.UserId.Returns(user);
        var handler = new SubmitMockTestAttemptCommandHandler(db, current, clock);
        var command = new SubmitMockTestAttemptCommand(attempt.Id, [2, null, 1]);
        var id = await handler.Handle(command, default);
        clock.Now = attempt.ExpiresAt.AddTicks(1);
        (await handler.Handle(command, default)).Should().Be(id);
        await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(command with { SelectedChoices = [2, 0, 1] }, default));
        current.UserId.Returns(Guid.NewGuid());
        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(command, default));
        (await db.MockTests.CountAsync()).Should().Be(1);
    }
}
