using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Domain.Entities;
using MediatR;

namespace JlptTrainer.Application.GrammarPoints.Commands.CreateGrammarPoint
{
    public sealed class CreateGrammarPointCommandHandler(IGrammarCatalogWriter writer)
        : IRequestHandler<CreateGrammarPointCommand, Guid>
    {
        public async Task<Guid> Handle(CreateGrammarPointCommand request, CancellationToken cancellationToken)
        {
            var grammarPoint = new GrammarPoint
            {
                Pattern = request.Pattern.Trim(),
                Meaning = request.Meaning.Trim(),
                ExampleSentence = request.ExampleSentence?.Trim(),
                ExampleSentenceMeaning = request.ExampleSentenceMeaning?.Trim(),
                Level = request.Level
            };

            if (await writer.InsertMissingAsync([grammarPoint], cancellationToken) == 0)
            {
                throw new ConflictException(IGrammarCatalogWriter.DuplicateMessage);
            }

            return grammarPoint.Id;
        }
    }
}
