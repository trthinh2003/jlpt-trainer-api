using JlptTrainer.Domain.Enums;

namespace JlptTrainer.Infrastructure.Persistence;

internal sealed class StudyRecommendationOffer
{
    public Guid UserId { get; init; }
    public CardType CardType { get; init; }
    public Guid ReferenceId { get; init; }
    public JlptLevel Level { get; init; }
    public DateTimeOffset FirstOfferedAt { get; init; }
}
