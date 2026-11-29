using JlptTrainer.Domain.Enums;

namespace JlptTrainer.Application.Dashboard.Commands.OfferStudyRecommendations;

public interface IStudyRecommendationStore
{
    Task<IReadOnlyList<StudyRecommendationDto>> OfferAsync(
        Guid userId, CardType cardType, JlptLevel level, int limit, DateTimeOffset offeredAt,
        CancellationToken cancellationToken);
}
