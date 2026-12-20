using FluentAssertions;
using JlptTrainer.Application.Battles;
using JlptTrainer.Domain.Entities;

namespace JlptTrainer.Application.UnitTests.Battles;

public class BattleDtoTests
{
    [Fact]
    public void CompletedBattle_FreezesRemainingTimeAndOnlyWrongAnswerHasReviewId()
    {
        var start = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        var questions = new[]
        {
            new BattleQuestion(Guid.NewGuid(), Guid.NewGuid(), "one", ["yes", "no", "a", "b"], 0),
            new BattleQuestion(Guid.NewGuid(), Guid.NewGuid(), "two", ["yes", "no", "a", "b"], 0)
        };
        var battle = new Battle { StartedAt = start, ExpiresAt = start.AddMinutes(1), Questions = questions };
        battle.TryPlay(Guid.NewGuid(), questions[0].Id, 0, start.AddSeconds(2)).Should().BeTrue();
        battle.TryPlay(Guid.NewGuid(), questions[1].Id, 1, start.AddSeconds(5)).Should().BeTrue();
        var dto = BattleDto.From(battle, start.AddHours(1));
        dto.Phase.Should().Be("completed");
        dto.RemainingMs.Should().Be(55000);
        dto.Question.Should().BeNull();
        dto.Answers.Select(a => a.ResponseMs).Should().Equal(2000, 3000);
        dto.Answers[0].ReviewVocabId.Should().BeNull();
        dto.Answers[1].ReviewVocabId.Should().Be(questions[1].VocabId);
    }
}
