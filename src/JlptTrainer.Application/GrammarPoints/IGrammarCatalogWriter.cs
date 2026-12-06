using JlptTrainer.Domain.Entities;

namespace JlptTrainer.Application.GrammarPoints;

public interface IGrammarCatalogWriter
{
    const string DuplicateMessage = "Mẫu câu, nghĩa và cấp JLPT này đã tồn tại trong kho.";

    Task<int> InsertMissingAsync(IReadOnlyList<GrammarPoint> grammarPoints, CancellationToken cancellationToken);

    Task<bool> UpdateContentAsync(Guid id, string meaning, string? exampleSentence,
        string? exampleSentenceMeaning, CancellationToken cancellationToken);
}
