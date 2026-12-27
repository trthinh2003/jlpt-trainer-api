using JlptTrainer.Domain.Enums;

namespace JlptTrainer.Infrastructure.Persistence;

internal sealed class PathLesson
{
    public Guid UserId { get; init; }
    public JlptLevel Level { get; init; }
    public string LessonId { get; init; } = "";
    public int Step { get; init; }
    public int[] Missed { get; init; } = [];
    public int Round { get; init; }
    public bool Recap { get; init; }
    public bool Completed { get; init; }
    public DateTimeOffset? OpenedAt { get; init; }
}
