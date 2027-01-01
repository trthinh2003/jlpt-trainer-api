namespace JlptTrainer.Application.TalkResults;

/// Slips là số lần trả lời lại ít nhất trong các lần đã nói xong.
public sealed record TalkResult(string Id, int Slips);

public interface ITalkResultStore
{
    Task<IReadOnlyList<TalkResult>> LoadAsync(Guid userId, CancellationToken cancellationToken);

    /// Giữ lần ít nhầm nhất, nên gửi lại hoặc gửi từ nhiều máy đều ra một kết quả.
    Task MergeAsync(Guid userId, IReadOnlyList<TalkResult> results, CancellationToken cancellationToken);
}
