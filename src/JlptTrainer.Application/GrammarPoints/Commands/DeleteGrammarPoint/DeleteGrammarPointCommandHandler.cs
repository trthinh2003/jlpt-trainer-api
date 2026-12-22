using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Application.ReviewCards;
using JlptTrainer.Domain.Entities;
using JlptTrainer.Domain.Enums;
using MediatR;

namespace JlptTrainer.Application.GrammarPoints.Commands.DeleteGrammarPoint
{
    public sealed class DeleteGrammarPointCommandHandler(IReviewCardStore store, TimeProvider clock) : IRequestHandler<DeleteGrammarPointCommand>
    {
        public async Task Handle(DeleteGrammarPointCommand request, CancellationToken cancellationToken)
        {
            if (!await store.RemoveContentAsync(CardType.Grammar, request.Id, clock.GetUtcNow(), cancellationToken))
            {
                throw new NotFoundException(nameof(GrammarPoint), request.Id);
            }

        }
    }
}
