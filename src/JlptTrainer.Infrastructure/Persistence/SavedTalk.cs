namespace JlptTrainer.Infrastructure.Persistence;

internal sealed class SavedTalk
{
    public Guid UserId { get; init; }
    public string TalkId { get; init; } = "";
    public int Slips { get; init; }
}
