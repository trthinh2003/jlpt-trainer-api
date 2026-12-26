using System.Net;
using System.Net.Mail;
using JlptTrainer.Infrastructure.Auth;
using Microsoft.Extensions.Options;

namespace JlptTrainer.Infrastructure.Email;

/// Dùng chung tài khoản Gmail và địa chỉ web trong cấu hình PasswordReset.
internal sealed class GmailClient(IOptions<PasswordResetSettings> options)
{
    private readonly PasswordResetSettings _settings = options.Value;

    public string LinkTo(string pathAndFragment) => new Uri(new Uri(_settings.FrontendOrigin), pathAndFragment).AbsoluteUri;

    public async Task SendAsync(string email, string subject, string body, CancellationToken cancellationToken, string? stopLink = null)
    {
        using var message = new MailMessage(_settings.GmailAddress, email) { Subject = subject, Body = body };
        if (stopLink is not null) message.Headers.Add("List-Unsubscribe", $"<{stopLink}>");
        using var smtp = new SmtpClient("smtp.gmail.com", 587)
        {
            EnableSsl = true,
            Credentials = new NetworkCredential(_settings.GmailAddress, _settings.GmailAppPassword.Replace(" ", ""))
        };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        await smtp.SendMailAsync(message, timeout.Token);
    }
}
