using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Application.ReviewCards;
using JlptTrainer.Domain.Entities;
using JlptTrainer.Domain.Enums;
using MediatR;

namespace JlptTrainer.Application.Vocabs.Commands.DeleteVocab
{
    public sealed class DeleteVocabCommandHandler(IReviewCardStore store, TimeProvider clock) : IRequestHandler<DeleteVocabCommand>
    {
        public async Task Handle(DeleteVocabCommand request, CancellationToken cancellationToken)
        {
            if (!await store.RemoveContentAsync(CardType.Vocab, request.Id, clock.GetUtcNow(), cancellationToken))
            {
                throw new NotFoundException(nameof(Vocab), request.Id);
            }

        }
    }
}
