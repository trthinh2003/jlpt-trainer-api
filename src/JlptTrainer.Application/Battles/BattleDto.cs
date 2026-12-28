using JlptTrainer.Domain.Entities;
using JlptTrainer.Domain.Enums;

namespace JlptTrainer.Application.Battles;

public record QuestionDto(Guid Id, string Prompt, string[] Choices);
public record AnswerDto(string Prompt, string Meaning, string Choice, bool Right, bool Special, double ResponseMs, Guid? ReviewVocabId)
{
    public static AnswerDto[] From(Battle battle, DateTimeOffset startedAt)
    {
        var previous = startedAt;
        return battle.Moves.Select((move, i) =>
        {
            var q = battle.Questions[i];
            var elapsed = (move.At - previous).TotalMilliseconds;
            previous = move.At;
            return new AnswerDto(q.Prompt, q.Choices[q.Correct], q.Choices[move.Choice],
                q.Correct == move.Choice, move.Special, elapsed, q.Correct == move.Choice ? null : q.VocabId);
        }).ToArray();
    }
}

public record BattleDto(Guid Id, JlptLevel Level, bool DueOnly, string Phase, DateTimeOffset StartedAt,
    int? LimitSeconds, int? RemainingMs, int[] Health, int Combo, QuestionDto? Question, AnswerDto[] Answers)
{
    public static BattleDto From(Battle battle, DateTimeOffset now)
    {
        var phase = battle.Phase(now);
        var end = phase is "won" or "lost" or "completed" ? battle.Moves[^1].At : now;
        var current = phase == "playing" ? battle.Questions[battle.Version] : null;
        var limit = battle.LimitSeconds;
        return new(battle.Id, battle.Level, battle.DueOnly, phase, battle.StartedAt, limit,
            limit * 1000 is { } full ? (int)Math.Clamp(Math.Ceiling((battle.ExpiresAt - end).TotalMilliseconds), 0, full) : null,
            [battle.PlayerHp, battle.EnemyHp], battle.Combo,
            current == null ? null : new(current.Id, current.Prompt, current.Choices), AnswerDto.From(battle, battle.StartedAt));
    }
}
