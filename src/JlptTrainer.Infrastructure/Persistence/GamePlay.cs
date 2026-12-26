using JlptTrainer.Application.Dashboard.Commands.RecordGame;

namespace JlptTrainer.Infrastructure.Persistence;

internal sealed class GamePlay
{
    public Guid UserId { get; init; }
    public Guid Id { get; init; }
    public GameKind Kind { get; init; }
    public DateTimeOffset PlayedAt { get; init; }
}
