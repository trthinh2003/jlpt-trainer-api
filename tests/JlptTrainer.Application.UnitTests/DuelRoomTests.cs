using JlptTrainer.Application.Battles.Duels;
using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Domain.Entities;
using JlptTrainer.Domain.Enums;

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
    public DuelRoomTests() => rooms = new(clock);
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
