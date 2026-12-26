using JlptTrainer.Domain.Common;
using JlptTrainer.Domain.Enums;

namespace JlptTrainer.Domain.Entities
{
    public class User : BaseEntity
    {
        public string Email { get; set; } = string.Empty;

        /// Trống khi tài khoản chỉ đăng nhập bằng Google hoặc GitHub.
        public string? PasswordHash { get; set; }

        public int CredentialVersion { get; private set; }

        public int ExternalLoginVersion { get; private set; }

        public void ExternalLoginsChanged() => ExternalLoginVersion++;

        public UserRole Role { get; private set; } = UserRole.Learner;

        public string? PasswordResetTokenHash { get; private set; }

        public DateTimeOffset? PasswordResetExpiresAt { get; private set; }

        public string DisplayName { get; set; } = string.Empty;

        /// Giờ gửi email nhắc ôn theo giờ Việt Nam. Trống là tắt.
        public int? ReviewReminderHour { get; private set; }

        /// Mã trong email để tắt nhắc mà không cần đăng nhập.
        public Guid? ReviewReminderToken { get; private set; }

        /// Ngày Việt Nam đã gửi lần gần nhất. Giữ lại khi tắt để bật lại trong ngày không gửi thêm.
        public DateOnly? ReviewReminderSentOn { get; private set; }

        public void SetReviewReminder(int? hour)
        {
            ReviewReminderHour = hour;
            ReviewReminderToken = hour is null ? null : ReviewReminderToken ?? Guid.NewGuid();
        }

        public void ChangePassword(string passwordHash)
        {
            PasswordHash = passwordHash;
            CredentialVersion++;
            PasswordResetTokenHash = null;
            PasswordResetExpiresAt = null;
        }

        public void SetPasswordResetToken(string tokenHash, DateTimeOffset expiresAt)
        {
            PasswordResetTokenHash = tokenHash;
            PasswordResetExpiresAt = expiresAt;
        }
    }
}
