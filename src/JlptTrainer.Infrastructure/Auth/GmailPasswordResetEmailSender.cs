using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Infrastructure.Email;

namespace JlptTrainer.Infrastructure.Auth;

internal sealed class GmailPasswordResetEmailSender(GmailClient gmail) : IPasswordResetEmailSender
{
    public Task SendAsync(string email, string token, CancellationToken cancellationToken) =>
        gmail.SendAsync(email, "Đặt lại mật khẩu JLPT Trainer", $"""
            Mở liên kết sau để đặt lại mật khẩu. Liên kết có hiệu lực trong 15 phút và dùng một lần.

            {gmail.LinkTo($"/reset-password#token={token}")}

            Nếu bạn không yêu cầu đổi mật khẩu, bạn có thể bỏ qua email này.
            """, cancellationToken);
}
