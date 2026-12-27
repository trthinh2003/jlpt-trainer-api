using JlptTrainer.Domain.Enums;

namespace JlptTrainer.Application.PathProgress;

public interface IPathProgressStore
{
    /// Cấp học gần nhất đứng đầu.
    Task<IReadOnlyList<PathProgressDto>> LoadAsync(Guid userId, CancellationToken cancellationToken);

    /// Mỗi buổi giữ bản đi xa hơn, nên gửi lại hoặc gửi từ nhiều máy đều ra một kết quả.
    Task MergeAsync(
        Guid userId, JlptLevel level, string active, IReadOnlyList<LessonProgress> lessons, DateTimeOffset openedAt,
        CancellationToken cancellationToken);
}
