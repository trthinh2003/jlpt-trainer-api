using JlptTrainer.Application.Battles.Duels;
using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Domain.Entities;
using JlptTrainer.Domain.Enums;
using Xunit.Abstractions;

namespace JlptTrainer.Application.UnitTests;

public class DuelRoomTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private readonly Clock clock = new();
    private readonly DuelRooms rooms;
    private readonly ITestOutputHelper output;
    public DuelRoomTests(ITestOutputHelper output)
    {
        this.output = output;
        rooms = new(clock);
    }
    private static BattleQuestion[] Deck() => Enumerable.Range(1, 14)
        .Select(i => new BattleQuestion(Guid.NewGuid(), Guid.NewGuid(), i.ToString(), ["yes", "a", "b", "c"], 0))
        .ToArray();

    private (Guid A, Guid B, string Code) Start()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var code = rooms.Create(a, JlptLevel.N5, Deck()).Mine.Code;
        rooms.Apply(b, new("join", code));
        rooms.Apply(a, new("ready", code));
        rooms.Apply(b, new("ready", code));
        return (a, b, code);
    }

    [Fact]
    public void CountdownAndRetry_KeepPlayersQuestionsIndependent()
    {
        var (a, b, code) = Start();
        clock.Now = clock.Now.AddMilliseconds(2999);
        Assert.Null(rooms.Apply(a, new("sync", code)).Mine.Question);
        clock.Now = clock.Now.AddMilliseconds(1);
        var qa = rooms.Apply(a, new("sync", code)).Mine.Question!;
        var qb = rooms.Apply(b, new("sync", code)).Mine.Question!;
        Assert.Equal(qa.Prompt, qb.Prompt);
        Assert.NotEqual(qa.Id, qb.Id);
        Assert.Equal(qa.Choices.Order(), qb.Choices.Order());
        var cmd = new DuelCommand("answer", code, null, qa.Id, Array.IndexOf(qa.Choices, "yes"), Guid.NewGuid());
        var after = rooms.Apply(a, cmd).Mine;
        var retry = rooms.Apply(a, cmd).Mine;
        Assert.Equal(after.Sequence, retry.Sequence);
        Assert.Equal(after.Health, retry.Health);
        Assert.Equal(qb.Id, rooms.Apply(b, new("sync", code)).Mine.Question!.Id);
        Assert.Throws<NotFoundException>(() => rooms.Apply(Guid.NewGuid(), new("sync", code)));
    }

    [Fact]
    public void BothPlayersCanAnswerCorrectlyAndIncorrectlyWithoutAdvancingEachOthersQuestion()
    {
        var (a, b, code) = Start();
        clock.Now = clock.Now.AddSeconds(3);
        void Answer(Guid player, bool right)
        {
            var q = rooms.Apply(player, new("sync", code)).Mine.Question!;
            var index = Array.IndexOf(q.Choices, "yes");
            rooms.Apply(player, new("answer", code, null, q.Id, right ? index : (index + 1) % 4, Guid.NewGuid()));
        }
        Answer(a, true);
        Assert.Equal(0, rooms.Apply(b, new("sync", code)).Mine.Turns);
        Answer(b, false);
        Answer(a, false);
        Answer(b, true);
        var first = rooms.Apply(a, new("sync", code)).Mine;
        var second = rooms.Apply(b, new("sync", code)).Mine;
        Assert.Equal(2, first.Turns);
        Assert.Equal(2, second.Turns);
        Assert.Equal(first.Health.Reverse(), second.Health);
        Assert.Equal(0, first.Combo);
        Assert.Equal(1, second.Combo);
    }

    [Theory]
    [InlineData(9999, "playing")]
    [InlineData(10000, "lost")]
    public void DisconnectBoundary_UsesLastContact(int milliseconds, string expected)
    {
        var (a, b, code) = Start();
        clock.Now = clock.Now.AddSeconds(3);
        rooms.Apply(a, new("sync", code));
        rooms.Apply(b, new("sync", code));
        clock.Now = clock.Now.AddSeconds(5);
        rooms.Apply(b, new("sync", code));
        clock.Now = clock.Now.AddMilliseconds(milliseconds - 5000);
        Assert.Equal(expected, rooms.Apply(a, new("sync", code)).Mine.Phase);
    }

    [Fact]
    public void ReconnectBeforeDeadline_RefreshesHeartbeatAndBattleContinues()
    {
        var (a, b, code) = Start();
        clock.Now = clock.Now.AddSeconds(3);
        rooms.Apply(a, new("sync", code));
        rooms.Apply(b, new("sync", code));
        clock.Now = clock.Now.AddSeconds(9);
        rooms.Apply(b, new("sync", code));
        clock.Now = clock.Now.AddMilliseconds(999);
        Assert.Equal("playing", rooms.Apply(a, new("sync", code)).Mine.Phase);
        clock.Now = clock.Now.AddSeconds(9);
        rooms.Apply(a, new("sync", code));
        Assert.Equal("playing", rooms.Apply(b, new("sync", code)).Mine.Phase);
    }

    [Fact]
    public void MissingHeartbeatWhileWaitingWithGuest_CancelsRoomAtTenSeconds()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var code = rooms.Create(a, JlptLevel.N5, Deck()).Mine.Code;
        rooms.Apply(b, new("join", code));
        clock.Now = clock.Now.AddSeconds(5);
        rooms.Apply(b, new("sync", code));
        clock.Now = clock.Now.AddSeconds(5);
        Assert.Equal("cancelled", rooms.Apply(b, new("sync", code)).Mine.Phase);
    }

    [Fact]
    public void HostRejoiningOwnRoom_DoesNotOccupyGuestSeat()
    {
        var a = Guid.NewGuid();
        var code = rooms.Create(a, JlptLevel.N5, Deck()).Mine.Code;
        Assert.False(rooms.Apply(a, new("join", code)).Mine.OpponentJoined);
        Assert.True(rooms.Apply(Guid.NewGuid(), new("join", code)).Mine.OpponentJoined);
    }

    [Fact]
    public void DeadlineTakesPrecedenceOverSimultaneousDisconnect_AndResultExpiresAfterTwoMinutes()
    {
        var (a, b, code) = Start();
        clock.Now = clock.Now.AddSeconds(3);
        var question = rooms.Apply(a, new("sync", code)).Mine.Question!;
        rooms.Apply(b, new("sync", code));
        rooms.Apply(a, new("answer", code, null, question.Id, Array.IndexOf(question.Choices, "yes"), Guid.NewGuid()));
        for (var i = 0; i < 10; i++)
        {
            clock.Now = clock.Now.AddSeconds(5);
            rooms.Apply(a, new("sync", code));
            rooms.Apply(b, new("sync", code));
        }
        clock.Now = clock.Now.AddSeconds(5);
        rooms.Apply(b, new("sync", code));
        clock.Now = clock.Now.AddSeconds(5);
        Assert.Equal("won", rooms.Apply(a, new("sync", code)).Mine.Phase);
        clock.Now = clock.Now.AddMinutes(2);
        Assert.Throws<NotFoundException>(() => rooms.Apply(a, new("sync", code)));
    }

    [Fact]
    public void LateGuestJoin_ObservesRoomStateWithoutDecidingPolicy()
    {
        var a = Guid.NewGuid();
        var code = rooms.Create(a, JlptLevel.N5, Deck()).Mine.Code;
        clock.Now = clock.Now.AddSeconds(15);
        var joined = rooms.Apply(Guid.NewGuid(), new("join", code));
        var phase = rooms.Apply(a, new("sync", code)).Mine.Phase;
        output.WriteLine($"Observed room phase after late join: {phase}");
        // Both outcomes are documented pending a product decision on when heartbeat starts.
        Assert.Contains(phase, new[] { "waiting", "cancelled" });
        Assert.True(joined.Mine.OpponentJoined);
    }

    [Fact]
    public void InviteExpiresAndMemberCanStartAgain()
    {
        var a = Guid.NewGuid();
        var code = rooms.Create(a, JlptLevel.N5, Deck()).Mine.Code;
        Assert.Throws<ConflictException>(() => rooms.Create(a, JlptLevel.N5, Deck()));
        clock.Now = clock.Now.AddMinutes(5);
        Assert.Throws<ConflictException>(() => rooms.Apply(Guid.NewGuid(), new("join", code)));
        Assert.Equal("cancelled", rooms.Apply(a, new("sync", code)).Mine.Phase);
        rooms.Create(a, JlptLevel.N5, Deck());
    }

    [Fact]
    public void EqualHpAtDeadlineIsDraw()
    {
        var (a, b, code) = Start();
        clock.Now = clock.Now.AddSeconds(3);
        for (var i = 0; i < 10; i++)
        {
            rooms.Apply(a, new("sync", code));
            rooms.Apply(b, new("sync", code));
            clock.Now = clock.Now.AddSeconds(6);
        }
        Assert.Equal("draw", rooms.Apply(a, new("sync", code)).Mine.Phase);
        Assert.Equal("draw", rooms.Apply(b, new("leave", code)).Mine.Phase);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(15)]
    [InlineData(30)]
    public async Task SimultaneousHitsHaveOnlyOneWinnerPerRoom(int count)
    {
        var games = Enumerable.Range(0, count).Select(_ => Start()).ToArray();
        clock.Now = clock.Now.AddSeconds(3);
        await Task.WhenAll(games.Select(async game =>
        {
            var (a, b, code) = game;
            DuelView Read(Guid id) => rooms.Apply(id, new("sync", code)).Mine;
            DuelCommand Hit(Guid id)
            {
                var q = Read(id).Question!;
                return new("answer", code, null, q.Id, Array.IndexOf(q.Choices, "yes"), Guid.NewGuid());
            }
            for (var i = 0; i < 7; i++)
            {
                rooms.Apply(a, Hit(a));
                rooms.Apply(b, Hit(b));
            }
            Assert.Equal(new[] { 10, 10 }, Read(a).Health);
            var hitA = Hit(a);
            var hitB = Hit(b);
            await Task.WhenAll(Task.Run(() => rooms.Apply(a, hitA)), Task.Run(() => rooms.Apply(b, hitB)));
            Assert.Equal(new[] { "lost", "won" }, new[] { Read(a).Phase, Read(b).Phase }.Order());
            Assert.Equal(Read(a).Health.Reverse(), Read(b).Health);
        }));
    }
}
