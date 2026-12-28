using FluentAssertions;
using JlptTrainer.Domain.Entities;

namespace JlptTrainer.Application.UnitTests.Battles;

public class BattleTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    private static Battle CreateBattle(int count = 14, DateTimeOffset? expires = null) => new()
    {
        StartedAt = Start,
        ExpiresAt = expires ?? Start.AddMinutes(1),
        Questions = Enumerable.Range(0, count).Select(i =>
            new BattleQuestion(Guid.NewGuid(), Guid.NewGuid(), $"q{i}", ["a", "b", "c", "d"], i % 4)).ToArray()
    };

    [Fact]
    public void SixCorrectAnswers_ApplySpecialDamageOnlyOnEveryThirdAnswer()
    {
        var battle = CreateBattle();
        int[] expectedHp = [90, 80, 60, 50, 40, 20];
        for (var i = 0; i < expectedHp.Length; i++)
        {
            var question = battle.Questions[i];
            battle.TryPlay(Guid.NewGuid(), question.Id, question.Correct, Start).Should().BeTrue();
            battle.EnemyHp.Should().Be(expectedHp[i]);
            battle.Moves[i].Special.Should().Be(i is 2 or 5);
        }
    }

    [Fact]
    public void WrongAnswer_ResetsComboAndFollowingCorrectAnswerDealsNormalDamage()
    {
        var battle = CreateBattle();
        for (var i = 0; i < 2; i++)
            battle.TryPlay(Guid.NewGuid(), battle.Questions[i].Id, battle.Questions[i].Correct, Start).Should().BeTrue();
        var wrong = battle.Questions[2];
        battle.TryPlay(Guid.NewGuid(), wrong.Id, (wrong.Correct + 1) % 4, Start).Should().BeTrue();
        battle.PlayerHp.Should().Be(80);
        battle.Combo.Should().Be(0);
        var next = battle.Questions[3];
        battle.TryPlay(Guid.NewGuid(), next.Id, next.Correct, Start).Should().BeTrue();
        battle.EnemyHp.Should().Be(70);
        battle.Moves.Last().Special.Should().BeFalse();
    }

    [Theory]
    [InlineData(true, 8, "won")]
    [InlineData(false, 5, "lost")]
    public void RepeatedAnswers_EndBattleAtZeroHp(bool correct, int count, string phase)
    {
        var battle = CreateBattle();
        for (var i = 0; i < count; i++)
        {
            var question = battle.Questions[i];
            battle.TryPlay(Guid.NewGuid(), question.Id, correct ? question.Correct : (question.Correct + 1) % 4, Start).Should().BeTrue();
        }
        battle.Phase(Start.AddHours(1)).Should().Be(phase);
    }

    [Fact]
    public void ExhaustedShortDeck_CompletesWithBothPlayersAlive()
    {
        var battle = CreateBattle(1);
        battle.TryPlay(Guid.NewGuid(), battle.Questions[0].Id, 0, Start).Should().BeTrue();
        battle.Phase(Start).Should().Be("completed");
        battle.PlayerHp.Should().BeGreaterThan(0);
        battle.EnemyHp.Should().BeGreaterThan(0);
    }

    [Fact]
    public void InvalidMovesAndDeadline_DoNotMutateBattle()
    {
        var battle = CreateBattle();
        var id = Guid.NewGuid();
        var question = battle.Questions[0];
        battle.TryPlay(id, question.Id, -1, Start).Should().BeFalse();
        battle.TryPlay(id, question.Id, 4, Start).Should().BeFalse();
        battle.TryPlay(id, Guid.NewGuid(), 0, Start).Should().BeFalse();
        battle.TryPlay(id, question.Id, 0, battle.ExpiresAt).Should().BeFalse();
        battle.TryPlay(id, question.Id, 0, battle.ExpiresAt.AddTicks(1)).Should().BeFalse();
        battle.Version.Should().Be(0);
        battle.PlayerHp.Should().Be(100);
        battle.EnemyHp.Should().Be(100);
        battle.Combo.Should().Be(0);
        battle.Moves.Should().BeEmpty();
        battle.TryPlay(id, question.Id, 0, battle.ExpiresAt.AddTicks(-1)).Should().BeTrue();
        battle.TryPlay(id, battle.Questions[1].Id, 1, Start).Should().BeFalse();
        battle.TryPlay(Guid.NewGuid(), question.Id, 0, Start).Should().BeFalse();
        battle.Version.Should().Be(1);
        battle.Moves.Should().ContainSingle();
    }

    [Fact]
    public void BattleWithoutLimit_LastsUntilSomeoneFalls()
    {
        for (var pattern = 0; pattern < 1 << 14; pattern++)
        {
            var battle = CreateBattle(expires: DateTimeOffset.MaxValue);
            battle.LimitSeconds.Should().BeNull();
            for (var i = 0; battle.Phase(Start.AddYears(1)) == "playing"; i++)
            {
                var question = battle.Questions[i];
                var choice = (pattern >> i & 1) == 0 ? question.Correct : (question.Correct + 1) % 4;
                battle.TryPlay(Guid.NewGuid(), question.Id, choice, Start.AddDays(i));
            }
            if (battle.Phase(Start) is not ("won" or "lost")) Assert.Fail($"Nobody fell for pattern {pattern}.");
        }
    }
}
