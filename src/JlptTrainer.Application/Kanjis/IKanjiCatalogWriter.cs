using JlptTrainer.Domain.Entities;

namespace JlptTrainer.Application.Kanjis;

public interface IKanjiCatalogWriter
{
    Task<int> InsertMissingAsync(IReadOnlyList<Kanji> kanjis, CancellationToken cancellationToken);
}
