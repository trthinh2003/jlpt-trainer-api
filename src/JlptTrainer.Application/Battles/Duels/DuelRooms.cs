using System.Security.Cryptography;
using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Domain.Entities;
using JlptTrainer.Domain.Enums;

namespace JlptTrainer.Application.Battles.Duels;

// Only in-memory operations run under the lock. Network and database I/O stay outside.
public sealed class DuelRooms(TimeProvider clock)
{
    private readonly Dictionary<string, DuelRoom> rooms = [];
    private readonly Lock gate = new();

    private void CheckAvailable(Guid user, DateTimeOffset now)
    {
        foreach (var room in rooms.Values.ToArray())
        {
            room.Advance(now);
            if (room.RemoveAt <= now) rooms.Remove(room.Code);
            else if (room.RemoveAt == null && room.Contains(user))
                throw new ConflictException($"Bạn đang ở phòng {room.Code}. Nhập mã để quay lại.");
        }
    }

    public DuelUpdate Create(Guid user, JlptLevel level, BattleQuestion[] deck, int? limitSeconds = 60)
    {
        lock (gate)
        {
            var now = clock.GetUtcNow();
            CheckAvailable(user, now);
            if (rooms.Count >= 200) throw new ConflictException("Máy chủ đã đầy phòng. Vui lòng thử lại sau.");
            string code;
            do code = RandomNumberGenerator.GetString("ABCDEFGHJKLMNPQRSTUVWXYZ23456789", 6);
            while (rooms.ContainsKey(code));
            var room = new DuelRoom(code, user, level, deck, limitSeconds, now);
            rooms.Add(code, room);
            return room.Update(user, now, false);
        }
    }

    public DuelUpdate Apply(Guid user, DuelCommand command)
    {
        lock (gate)
        {
            var now = clock.GetUtcNow();
            if (!rooms.TryGetValue(command.Code!, out var room) || room.RemoveAt <= now)
                throw new NotFoundException("Phòng", command.Code!);
            var before = room.Sequence;
            room.Advance(now);
            if (command.Action == "join" && !room.Contains(user))
            {
                CheckAvailable(user, now);
                room.Join(user, now);
            }
            if (!room.Contains(user)) throw new NotFoundException("Phòng", room.Code);
            room.Act(user, command, now);
            return room.Update(user, now, before != room.Sequence);
        }
    }
}
