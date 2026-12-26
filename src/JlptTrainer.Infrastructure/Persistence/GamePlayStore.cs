using Dapper;
using JlptTrainer.Application.Dashboard.Commands.RecordGame;

namespace JlptTrainer.Infrastructure.Persistence;

internal sealed class GamePlayStore(DapperContext dapperContext) : IGamePlayStore
{
    public async Task RecordAsync(
        Guid userId, Guid playId, GameKind kind, DateTimeOffset playedAt, CancellationToken cancellationToken)
    {
        using var connection = dapperContext.CreateConnection();
        await connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO game_plays (user_id, id, kind, played_at)
            VALUES (@UserId, @PlayId, @Kind, @PlayedAt)
            ON CONFLICT (user_id, id) DO NOTHING;
            """, new { UserId = userId, PlayId = playId, Kind = (int)kind, PlayedAt = playedAt }, cancellationToken: cancellationToken));
    }
}
