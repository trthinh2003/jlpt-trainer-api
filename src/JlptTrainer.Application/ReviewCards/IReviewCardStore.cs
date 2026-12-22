using JlptTrainer.Domain.Entities;
using JlptTrainer.Domain.Enums;

namespace JlptTrainer.Application.ReviewCards;

public interface IReviewCardStore
{
    Task<ReviewCardAddition> AddMissingAsync(
        Guid userId, CardType cardType, IReadOnlyList<ReviewCard> cards, CancellationToken cancellationToken);

    /// <summary>Deletes a catalog item, or retires it when learners still have review cards for it.</summary>
    Task<bool> RemoveContentAsync(
        CardType cardType, Guid referenceId, DateTimeOffset removedAt, CancellationToken cancellationToken);
}

public sealed record ReviewCardAddition(
    IReadOnlyList<Guid> AddedIds,
    IReadOnlyList<Guid> AlreadyAddedIds,
    IReadOnlyList<Guid> MissingIds);
