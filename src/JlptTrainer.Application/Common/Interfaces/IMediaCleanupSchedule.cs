namespace JlptTrainer.Application.Common.Interfaces;

public interface IMediaCleanupSchedule
{
    /// <summary>Call this once the database holds a file to delete at <paramref name="dueAt"/>.</summary>
    void Add(DateTimeOffset dueAt);
}
