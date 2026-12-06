using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Domain.Entities;
using MediatR;

namespace JlptTrainer.Application.GrammarPoints.Commands.UpdateGrammarPointContent;

public sealed class UpdateGrammarPointContentCommandHandler(IGrammarCatalogWriter writer)
    : IRequestHandler<UpdateGrammarPointContentCommand, Unit>
{
    public async Task<Unit> Handle(UpdateGrammarPointContentCommand request, CancellationToken cancellationToken)
    {
        var meaning = request.Meaning.Trim();
        var exampleSentence = string.IsNullOrWhiteSpace(request.ExampleSentence) ? null : request.ExampleSentence.Trim();
        var exampleSentenceMeaning = string.IsNullOrWhiteSpace(request.ExampleSentenceMeaning) ? null : request.ExampleSentenceMeaning.Trim();

        if (!await writer.UpdateContentAsync(request.Id, meaning, exampleSentence, exampleSentenceMeaning, cancellationToken))
        {
            throw new NotFoundException(nameof(GrammarPoint), request.Id);
        }

        return Unit.Value;
    }
}
