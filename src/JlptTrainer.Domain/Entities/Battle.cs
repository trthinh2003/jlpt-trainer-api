using JlptTrainer.Domain.Enums;

namespace JlptTrainer.Domain.Entities;

public sealed record BattleQuestion(Guid Id, Guid VocabId, string Prompt, string[] Choices, int Correct);
public sealed record BattleMove(Guid RequestId, Guid QuestionId, int Choice, DateTimeOffset At, bool Special);

public sealed class Battle
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid UserId { get; init; }
    public JlptLevel Level { get; init; }
    public bool DueOnly { get; init; }
    public DateTimeOffset StartedAt { get; init; }
    public DateTimeOffset ExpiresAt { get; init; }
    public BattleQuestion[] Questions { get; init; } = [];
    public BattleMove[] Moves { get; private set; } = [];
    public int Version { get; private set; }
    public int PlayerHp { get; private set; } = 100;
    public int EnemyHp { get; private set; } = 100;
    public int Combo { get; private set; }
    public int RulesVersion { get; init; } = 1;
    public int? LimitSeconds =>
        ExpiresAt == DateTimeOffset.MaxValue ? null : (int)Math.Round((ExpiresAt - StartedAt).TotalSeconds);

    public string Phase(DateTimeOffset now) =>
        EnemyHp == 0 ? "won" : PlayerHp == 0 ? "lost" :
        Version == Questions.Length ? "completed" : now >= ExpiresAt ? "timeout" : "playing";

    public bool TryPlay(Guid requestId, Guid questionId, int choice, DateTimeOffset now)
    {
        if (Phase(now) != "playing" || Version >= Questions.Length ||
            Questions[Version].Id != questionId || choice is < 0 or > 3 ||
            Moves.Any(m => m.RequestId == requestId)) return false;

        var right = Questions[Version].Correct == choice;
        Combo = right ? Combo + 1 : 0;
        var special = right && Combo % 3 == 0;
        if (right) EnemyHp = Math.Max(0, EnemyHp - (special ? 20 : 10));
        else PlayerHp -= 20;
        Moves = [.. Moves, new BattleMove(requestId, questionId, choice, now, special)];
        Version++;
        return true;
    }
}
