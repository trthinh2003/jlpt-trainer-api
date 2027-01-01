namespace JlptTrainer.Application.Dashboard.Commands.RecordGame;

public enum GameKind
{
    Garden = 0,
    Duel = 1,
    Stall = 2,
    Talk = 3
}

/// Lượt chơi và cuộc hội thoại không có phiên trong bảng battles, chỉ dùng để tính ngày học.
public interface IGamePlayStore
{
    /// Gọi lại với cùng `playId` không tính thêm.
    Task RecordAsync(Guid userId, Guid playId, GameKind kind, DateTimeOffset playedAt, CancellationToken cancellationToken);
}
