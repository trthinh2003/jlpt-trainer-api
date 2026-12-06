using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Domain.Entities;
using MediatR;

namespace JlptTrainer.Application.Kanjis.Commands.CreateKanji
{
    public sealed class CreateKanjiCommandHandler(IKanjiCatalogWriter writer) : IRequestHandler<CreateKanjiCommand, Guid>
    {
        public async Task<Guid> Handle(CreateKanjiCommand request, CancellationToken cancellationToken)
        {
            var character = request.Character.Trim();

            var kanji = new Kanji
            {
                Character = character,
                OnYomi = request.OnYomi.Trim(),
                KunYomi = request.KunYomi.Trim(),
                Meaning = request.Meaning.Trim(),
                StrokeCount = request.StrokeCount,
                Level = request.Level
            };

            if (await writer.InsertMissingAsync([kanji], cancellationToken) == 0)
            {
                throw new ConflictException($"Kanji \"{character}\" đã tồn tại trong hệ thống.");
            }

            return kanji.Id;
        }
    }
}
