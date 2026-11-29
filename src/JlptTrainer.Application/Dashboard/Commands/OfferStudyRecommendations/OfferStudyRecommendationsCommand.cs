using FluentValidation;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Domain.Enums;
using MediatR;

namespace JlptTrainer.Application.Dashboard.Commands.OfferStudyRecommendations;

public sealed record OfferStudyRecommendationsCommand(CardType CardType, JlptLevel Level)
    : IRequest<IReadOnlyList<StudyRecommendationDto>>;

public sealed record StudyRecommendationDto(Guid Id, string Prompt, string? Reading, string Meaning);

public sealed class OfferStudyRecommendationsCommandValidator : AbstractValidator<OfferStudyRecommendationsCommand>
{
    public OfferStudyRecommendationsCommandValidator()
    {
        RuleFor(x => x.CardType).IsInEnum();
        RuleFor(x => x.Level).Must(level => level is JlptLevel.N5 or JlptLevel.N4 or JlptLevel.N3)
            .WithMessage("Gợi ý học liệu hỗ trợ cấp N5, N4 và N3.");
    }
}

public sealed class OfferStudyRecommendationsCommandHandler(
    IStudyRecommendationStore store, ICurrentUserService currentUser, TimeProvider timeProvider)
    : IRequestHandler<OfferStudyRecommendationsCommand, IReadOnlyList<StudyRecommendationDto>>
{
    private const int RecommendationCount = 3;

    public Task<IReadOnlyList<StudyRecommendationDto>> Handle(
        OfferStudyRecommendationsCommand command, CancellationToken cancellationToken)
    {
        return store.OfferAsync(currentUser.UserId, command.CardType, command.Level,
            RecommendationCount, timeProvider.GetUtcNow(), cancellationToken);
    }
}
