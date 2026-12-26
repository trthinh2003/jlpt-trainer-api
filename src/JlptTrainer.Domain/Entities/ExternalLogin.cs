using JlptTrainer.Domain.Enums;

namespace JlptTrainer.Domain.Entities;

public sealed class ExternalLogin
{
    public SignInProvider Provider { get; init; }

    /// Mã tài khoản bên nhà cung cấp. Email bên đó có thể đổi nên không dùng làm khóa.
    public string Subject { get; init; } = string.Empty;

    public Guid UserId { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}
