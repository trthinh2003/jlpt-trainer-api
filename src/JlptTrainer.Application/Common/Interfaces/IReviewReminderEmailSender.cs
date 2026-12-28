namespace JlptTrainer.Application.Common.Interfaces;

public interface IReviewReminderEmailSender
{
    bool Enabled { get; }
    Task SendAsync(ReviewReminderEmail message, CancellationToken cancellationToken);
}

/// Không gồm tên hiển thị: email lúc đăng ký chưa được xác minh, nên không gửi chữ do người dùng tự nhập tới địa chỉ đó.
public sealed record ReviewReminderEmail(string Email, int DueCards, Guid StopToken);

public sealed class ReminderRecipientRejectedException(Exception cause)
    : Exception("The recipient could not receive the reminder.", cause);
