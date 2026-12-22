using Dapper;
using JlptTrainer.Application.Dashboard.Commands.OfferStudyRecommendations;
using JlptTrainer.Domain.Enums;

namespace JlptTrainer.Infrastructure.Persistence;

internal sealed class StudyRecommendationStore(DapperContext dapperContext) : IStudyRecommendationStore
{
    public async Task<IReadOnlyList<StudyRecommendationDto>> OfferAsync(
        Guid userId, CardType cardType, JlptLevel level, int limit, DateTimeOffset offeredAt,
        CancellationToken cancellationToken)
    {
        var (table, prompt, reading, sortOrder) = cardType switch
        {
            CardType.Vocab => ("vocabs", "word", "reading", "0"),
            CardType.Kanji => ("kanjis", "character", "NULL::text", "stroke_count"),
            CardType.Grammar => ("grammar_points", "pattern", "NULL::text", "0"),
            _ => throw new ArgumentOutOfRangeException(nameof(cardType))
        };

        var sql = $"""
            WITH picked AS (
                SELECT item.id, item.{prompt} AS prompt, {reading} AS reading, item.meaning, {sortOrder} AS sort_order
                FROM {table} AS item
                WHERE item.level = @Level AND item.retired_at IS NULL
                  AND NOT EXISTS (
                      SELECT 1 FROM review_cards AS card
                      WHERE card.user_id = @UserId AND card.card_type = @CardType AND card.reference_id = item.id
                  )
                ORDER BY sort_order, prompt, item.id
                LIMIT @Limit
            ), recorded AS (
                INSERT INTO study_recommendation_offers (user_id, card_type, reference_id, level, first_offered_at)
                SELECT @UserId, @CardType, id, @Level, @OfferedAt
                FROM picked
                ORDER BY id
                ON CONFLICT (user_id, card_type, reference_id) DO NOTHING
            )
            SELECT id AS Id, prompt AS Prompt, reading AS Reading, meaning AS Meaning
            FROM picked
            ORDER BY sort_order, prompt, id;
            """;

        using var connection = dapperContext.CreateConnection();
        var offers = await connection.QueryAsync<StudyRecommendationDto>(new CommandDefinition(
            sql, new { UserId = userId, CardType = (int)cardType, Level = (int)level, Limit = limit, OfferedAt = offeredAt },
            cancellationToken: cancellationToken));
        return offers.AsList();
    }
}
