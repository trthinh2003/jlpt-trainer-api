using JlptTrainer.Domain.Enums;

namespace JlptTrainer.Application.PathProgress;

/// Step là -1 khi đang ở phần học, sau đó là số câu đã qua. Round đếm số lần học lại.
public sealed record LessonProgress(string Id, int Step, int[] Missed, int Round, bool Recap, bool Completed);

/// Active là buổi mở gần nhất của cấp.
public sealed record PathProgressDto(JlptLevel Level, string Active, IReadOnlyList<LessonProgress> Lessons);
