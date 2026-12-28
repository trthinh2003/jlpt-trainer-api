using System.Net.Mail;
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

internal sealed class GmailReviewReminderEmailSender(GmailClient gmail, IOptions<ReviewReminderMailSettings> options)
    : IReviewReminderEmailSender
{
    public bool Enabled => options.Value.Enabled;

    public async Task SendAsync(ReviewReminderEmail message, CancellationToken cancellationToken)
    {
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
        catch (SmtpFailedRecipientException exception) when ((int)exception.StatusCode is >= 500 and < 600)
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
