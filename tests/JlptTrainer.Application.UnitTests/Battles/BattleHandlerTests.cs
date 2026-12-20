using FluentAssertions;
using JlptTrainer.Application.Battles;
using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Domain.Entities;
using JlptTrainer.Domain.Enums;
using JlptTrainer.Application.ReviewCards.Commands.SubmitReview;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace JlptTrainer.Application.UnitTests.Battles;

public class BattleHandlerTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public async Task RetrySameMove_ReturnsCurrentStateButChangedChoiceConflicts()
    {
        await using var db = new ApplicationDbContextFake();
        var clock = new Clock();
        var user = Guid.NewGuid();
        var question = new BattleQuestion(Guid.NewGuid(), Guid.NewGuid(), "one", ["a", "b", "c", "d"], 0);
        var battle = new Battle { UserId = user, StartedAt = clock.Now, ExpiresAt = clock.Now.AddMinutes(1), Questions = [question] };
        db.Battles.Add(battle);
        await db.SaveChangesAsync();
        var current = Substitute.For<ICurrentUserService>();
        current.UserId.Returns(user);
        var handler = new AnswerBattleHandler(db, current, clock);
        var command = new AnswerBattle(battle.Id, question.Id, 0, Guid.NewGuid());
        var first = await handler.Handle(command, default);
        var retry = await handler.Handle(command, default);
        retry.Phase.Should().Be(first.Phase);
        retry.Answers.Should().HaveCount(1);
        await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(command with { ChoiceId = 1 }, default));
        battle.Version.Should().Be(1);
    }

    [Theory]
    [InlineData(13, 4, false)]
    [InlineData(14, 3, false)]
    [InlineData(14, 4, true)]
    public async Task Start_RequiresEnoughDistinctWordsAndMeanings(int words, int meanings, bool succeeds)
    {
        await using var db = new ApplicationDbContextFake();
        for (var i = 0; i < words; i++)
            db.Vocabs.Add(new Vocab { Word = $"word{i}", Reading = $"reading{i}", Meaning = $"meaning{i % meanings}", Level = JlptLevel.N5 });
        await db.SaveChangesAsync();
        var current = Substitute.For<ICurrentUserService>();
        current.UserId.Returns(Guid.NewGuid());
        var handler = new StartBattleHandler(db, current, new Clock());
        if (!succeeds)
        {
            await Assert.ThrowsAsync<InsufficientDataException>(() => handler.Handle(new(JlptLevel.N5), default));
            db.Battles.Should().BeEmpty();
            return;
        }
        await handler.Handle(new(JlptLevel.N5), default);
        var battle = await db.Battles.SingleAsync();
        battle.Questions.Should().HaveCount(14);
        foreach (var question in battle.Questions)
        {
            question.Choices.Should().OnlyHaveUniqueItems();
            question.Choices.Should().HaveCount(4);
            question.Correct.Should().BeInRange(0, 3);
            question.Choices[question.Correct].Should().Be(db.Vocabs.Single(v => v.Id == question.VocabId).Meaning);
        }
    }

    [Fact]
    public async Task DueOnly_UsesOwnerLevelAndInclusiveCutoffAndLimitsToFourteen()
    {
        await using var db = new ApplicationDbContextFake();
        var clock = new Clock();
        var user = Guid.NewGuid();
        var other = Guid.NewGuid();
        var words = Enumerable.Range(0, 18).Select(i => new Vocab
        {
            Word = $"word{i}", Reading = $"reading{i}", Meaning = $"meaning{i % 4}",
            Level = i == 16 ? JlptLevel.N4 : JlptLevel.N5
        }).ToArray();
        db.Vocabs.AddRange(words);
        for (var i = 0; i < words.Length; i++)
        {
            var owner = i == 15 ? other : user;
            var due = i == 14 ? clock.Now.AddTicks(1) : clock.Now;
            db.ReviewCards.Add(new ReviewCard(owner, CardType.Vocab, words[i].Id, SrsCalculator.InitialState(due)));
        }
        await db.SaveChangesAsync();
        var current = Substitute.For<ICurrentUserService>();
        current.UserId.Returns(user);
        await new StartBattleHandler(db, current, clock).Handle(new(JlptLevel.N5, true), default);
        var battle = await db.Battles.SingleAsync();
        battle.Questions.Should().HaveCount(14);
        var eligible = words.Take(14).Append(words[17]).OrderBy(v => v.Id).Take(14).Select(v => v.Id);
        battle.Questions.Select(q => q.VocabId).Should().Equal(eligible);
    }

    [Fact]
    public async Task Start_NormalizesWhitespaceAndUnicodeAndExcludesAmbiguousWords()
    {
        await using var db = new ApplicationDbContextFake();
        for (var i = 0; i < 14; i++)
            db.Vocabs.Add(new Vocab { Word = $" word {i} ", Reading = $"reading{i}", Meaning = $"  meaning   {i % 4} ", Level = JlptLevel.N5 });
        db.Vocabs.AddRange(
            new Vocab { Word = "é", Reading = "a", Meaning = "one", Level = JlptLevel.N5 },
            new Vocab { Word = "e\u0301", Reading = "b", Meaning = "two", Level = JlptLevel.N5 });
        await db.SaveChangesAsync();
        var current = Substitute.For<ICurrentUserService>();
        current.UserId.Returns(Guid.NewGuid());
        await new StartBattleHandler(db, current, new Clock()).Handle(new(JlptLevel.N5), default);
        var battle = await db.Battles.SingleAsync();
        battle.Questions.Should().HaveCount(14);
        battle.Questions.Should().OnlyContain(q => q.Prompt.StartsWith("word "));
        foreach (var question in battle.Questions)
        {
            question.Choices.Select(c => c.ToUpperInvariant()).Should().OnlyHaveUniqueItems();
            question.Choices.Should().OnlyContain(c => !c.Contains("  ") && c == c.Trim());
            question.Choices.Count(c => c == $"meaning {int.Parse(question.Prompt[5..]) % 4}").Should().Be(1);
            question.Choices[question.Correct].Should().Be($"meaning {int.Parse(question.Prompt[5..]) % 4}");
        }
    }
}
