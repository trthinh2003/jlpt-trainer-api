using JlptTrainer.Domain.Enums;

namespace JlptTrainer.Application.Common.Interfaces;

/// Email đã được nhà cung cấp xác minh và viết thường.
public sealed record ExternalIdentity(SignInProvider Provider, string Subject, string Email, string DisplayName);

public interface IExternalIdentityProvider
{
    /// Địa chỉ trang đăng nhập của các nhà cung cấp đã cấu hình.
    IReadOnlyDictionary<SignInProvider, string> SignInUrls { get; }

    Task<ExternalIdentity> IdentifyAsync(SignInProvider provider, string code, string codeVerifier, CancellationToken cancellationToken);
}

/// Danh tính đã xác minh và tài khoản sẽ gắn vào.
public sealed record ExternalLinkTicket(
    ExternalIdentity Identity, Guid UserId, int CredentialVersion, int ExternalLoginVersion, bool RequiresSession);

/// Giữ yêu cầu gắn trong lúc chờ người dùng nhập mật khẩu của tài khoản có sẵn.
public interface IExternalLinkTickets
{
    string Issue(ExternalLinkTicket ticket);
    ExternalLinkTicket? Read(string ticket);
}
