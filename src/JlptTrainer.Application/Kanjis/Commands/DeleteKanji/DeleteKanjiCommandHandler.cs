using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Application.ReviewCards;
using JlptTrainer.Domain.Entities;
using JlptTrainer.Domain.Enums;
using MediatR;

namespace JlptTrainer.Application.Kanjis.Commands.DeleteKanji
{
    public sealed class DeleteKanjiCommandHandler(IReviewCardStore store, TimeProvider clock)
       : IRequestHandler<DeleteKanjiCommand>
    {
        public async Task Handle(DeleteKanjiCommand request, CancellationToken cancellationToken)
        {
            if (!await store.RemoveContentAsync(CardType.Kanji, request.Id, clock.GetUtcNow(), cancellationToken))
            {
                throw new NotFoundException(nameof(Kanji), request.Id);
            }
        }
    }
}
