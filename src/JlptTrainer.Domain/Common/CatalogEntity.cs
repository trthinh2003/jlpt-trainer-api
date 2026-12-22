namespace JlptTrainer.Domain.Common;

public abstract class CatalogEntity : BaseEntity
{
    /// <summary>Set when the item leaves the catalog while learners still have it in their review decks.</summary>
    public DateTimeOffset? RetiredAt { get; set; }
}
