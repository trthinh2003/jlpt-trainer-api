using System.Net.Mail;
using System.Text.RegularExpressions;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Application.ReviewReminders;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JlptTrainer.Infrastructure.Email;

public sealed class ReviewReminderMailSettings
{
    public const string SectionName = "ReviewReminder";

    public bool Enabled { get; set; }
}

public static partial class GmailRecipientErrors
{
    // Gmail dùng 550 cả khi địa chỉ không tồn tại (5.1.1) lẫn khi hết hạn mức gửi (5.4.5).
    // SmtpFailedRecipientException chỉ giữ mã chi tiết trong thông báo của máy chủ.
    [GeneratedRegex(@"\b[245]\.\d{1,3}\.\d{1,3}\b")]
    private static partial Regex EnhancedStatusCode();

    public static bool IsRecipientRejection(SmtpFailedRecipientException error) =>
        (int)error.StatusCode is >= 500 and < 600 &&
        EnhancedStatusCode().Match(error.Message).Value is "5.1.1" or "5.1.2" or "5.1.3" or "5.1.6" or "5.2.1" or "5.2.2";
}

internal sealed class GmailReviewReminderEmailSender(GmailClient gmail, IOptions<ReviewReminderMailSettings> options)
    : IReviewReminderEmailSender
{
    public bool Enabled => options.Value.Enabled;

    public async Task SendAsync(ReviewReminderEmail message, CancellationToken cancellationToken)
    {
        if (!MailAddress.TryCreate(message.Email, out _))
            throw new ReminderRecipientRejectedException(new FormatException("Invalid reminder recipient."));

        var stopLink = gmail.LinkTo($"/reminder-off#token={message.StopToken}");
        var body = $"""
            Chào bạn,

            Hôm nay bạn có {message.DueCards} thẻ đến hạn ôn trong JLPT Trainer.

            {gmail.LinkTo("/review")}

            Bạn nhận email này vì tài khoản dùng địa chỉ của bạn đã bật nhắc ôn. Tắt nhắc, không cần đăng nhập:
            {stopLink}
            """;
        try
        {
            await gmail.SendAsync(message.Email, $"Bạn có {message.DueCards} thẻ đến hạn ôn", body, cancellationToken, stopLink);
        }
        catch (SmtpFailedRecipientException exception) when (GmailRecipientErrors.IsRecipientRejection(exception))
        {
            throw new ReminderRecipientRejectedException(exception);
        }
    }
}

internal sealed class ReviewReminderWorker(
    IOptions<ReviewReminderMailSettings> options,
    IServiceScopeFactory scopeFactory,
    ILogger<ReviewReminderWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled) return;

        using var timer = new PeriodicTimer(Interval);
        try
        {
            do
            {
                try
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    var sent = await scope.ServiceProvider.GetRequiredService<ISender>().Send(new SendReviewReminders(), stoppingToken);
                    if (sent > 0) logger.LogInformation("Sent {Count} review reminders.", sent);
                }
                catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogWarning("Review reminders could not be processed ({ErrorType}).", exception.GetType().Name);
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }
}
