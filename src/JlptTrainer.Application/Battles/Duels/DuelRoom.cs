using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Domain.Entities;
using JlptTrainer.Domain.Enums;

namespace JlptTrainer.Application.Battles.Duels;

internal sealed class DuelRoom(string code, Guid owner, JlptLevel level, BattleQuestion[] deck, int? limitSeconds,
    DateTimeOffset created)
{
    // Closes an untimed room when both players stay connected but stop answering.
    private static readonly TimeSpan Longest = TimeSpan.FromMinutes(30);

    private sealed class Player(Guid id, BattleQuestion[] questions, DateTimeOffset now)
    {
        public readonly Battle Run = new() { UserId = id, Questions = questions, ExpiresAt = DateTimeOffset.MaxValue };
        public DateTimeOffset Seen = now;
        public bool Ready;
        public int Hp(Player? rival) => Math.Max(0, Run.PlayerHp + (rival?.Run.EnemyHp ?? 100) - 100);
    }

    public string Code => code;
    public int Sequence { get; private set; }
    public DateTimeOffset? RemoveAt { get; private set; }
    private readonly Player host = new(owner, deck, created);
    private Player? guest;
    private string phase = "waiting";
    private DateTimeOffset deadline = created.AddMinutes(5);
    private DateTimeOffset started;
    private Guid? winner;

    public bool Contains(Guid user) => user == owner || guest?.Run.UserId == user;

    public void Join(Guid id, DateTimeOffset now)
    {
        if (phase != "waiting" || guest != null) throw new ConflictException("Phòng đã đủ người hoặc hết hạn.");
        guest = new(id, deck.Select(q =>
        {
            var choices = q.Choices.ToArray();
            Random.Shared.Shuffle(choices.AsSpan());
            return q with { Id = Guid.NewGuid(), Choices = choices, Correct = Array.IndexOf(choices, q.Choices[q.Correct]) };
        }).ToArray(), now);
        host.Seen = now;
        Sequence++;
    }

    private void End(DateTimeOffset at, Guid? victor = null)
    {
        winner = victor;
        phase = phase == "playing" ? "finished" : "cancelled";
        RemoveAt = at.AddMinutes(2);
        Sequence++;
    }

    public void Advance(DateTimeOffset now)
    {
        if (RemoveAt.HasValue) return;
        if (phase == "waiting")
        {
            if (now >= deadline) End(deadline);
            else if (guest != null && (now - host.Seen >= TimeSpan.FromSeconds(10) ||
                                      now - guest.Seen >= TimeSpan.FromSeconds(10))) End(now);
            return;
        }
        if (phase == "countdown" && now >= deadline)
        {
            phase = "playing";
            started = deadline;
            deadline += limitSeconds is { } limit ? TimeSpan.FromSeconds(limit) : Longest;
            Sequence++;
        }
        if (phase != "playing") return;
        var peer = guest!;
        // Resolve the earliest deadline even if both clients stopped polling.
        var first = host.Seen < peer.Seen ? host.Seen : peer.Seen;
        var disconnect = first.AddSeconds(10);
        if (disconnect < deadline && now >= disconnect)
            End(disconnect, host.Seen == peer.Seen ? null : host.Seen < peer.Seen ? peer.Run.UserId : owner);
        else if (now >= deadline || host.Hp(peer) == 0 || peer.Hp(host) == 0)
        {
            var diff = host.Hp(peer) - peer.Hp(host);
            End(deadline < now ? deadline : now, diff == 0 ? null : diff > 0 ? owner : peer.Run.UserId);
        }
    }

    public void Act(Guid user, DuelCommand cmd, DateTimeOffset now)
    {
        var me = user == owner ? host : guest!;
        me.Seen = now;
        if (RemoveAt.HasValue) return;
        if (cmd.Action == "leave") End(now, user == owner ? guest?.Run.UserId : owner);
        if (cmd.Action == "ready" && phase == "waiting" && !me.Ready)
        {
            if (guest == null) throw new ConflictException("Cần hai người để sẵn sàng.");
            me.Ready = true;
            if (host.Ready && guest.Ready)
            {
                phase = "countdown";
                deadline = now.AddSeconds(3);
                host.Seen = guest.Seen = now;
            }
            Sequence++;
        }
        if (cmd.Action != "answer") return;
        var run = me.Run;
        if (run.Moves.Any(m => m.RequestId == cmd.RequestId && m.QuestionId == cmd.QuestionId && m.Choice == cmd.ChoiceId))
            return;
        if (phase != "playing" || !run.TryPlay(cmd.RequestId!.Value, cmd.QuestionId!.Value, cmd.ChoiceId!.Value, now))
            throw new ConflictException("Lượt trả lời đã thay đổi.");
        Sequence++;
        Advance(now);
    }

    public DuelUpdate Update(Guid user, DateTimeOffset now, bool notify)
    {
        var me = user == owner ? host : guest!;
        var other = user == owner ? guest : host;
        return new(View(me, other, now), other?.Run.UserId, notify && other != null ? View(other, me, now) : null);
    }

    private DuelView View(Player me, Player? other, DateTimeOffset now)
    {
        var run = me.Run;
        var result = phase != "finished" ? phase : winner == null ? "draw" : winner == run.UserId ? "won" : "lost";
        var q = phase == "playing" ? run.Questions[run.Version] : null;
        int? remaining = RemoveAt.HasValue ? 0 : phase == "playing" && limitSeconds == null ? null
            : (int)Math.Ceiling((deadline - now).TotalMilliseconds);
        return new(code, level, Sequence, result, limitSeconds, remaining,
            me.Ready, other != null, other?.Ready ?? false, [me.Hp(other), other?.Hp(me) ?? 100], run.Combo,
            run.Version, run.Version == 0 ? null : run.Combo > 0, q == null ? null : new(q.Id, q.Prompt, q.Choices),
            RemoveAt.HasValue ? AnswerDto.From(run, started) : null);
    }
}
