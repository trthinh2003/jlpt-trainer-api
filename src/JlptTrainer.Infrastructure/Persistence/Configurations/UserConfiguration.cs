using JlptTrainer.Domain.Entities;
using JlptTrainer.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JlptTrainer.Infrastructure.Persistence.Configurations
{
    public class UserConfiguration : IEntityTypeConfiguration<User>
    {
        internal const string EmailIndexName = "ix_users_email";

        public void Configure(EntityTypeBuilder<User> builder)
        {
            builder.ToTable(table =>
            {
                table.HasCheckConstraint("ck_users_valid_role", "role IN (0, 1)");
                table.HasCheckConstraint("ck_users_review_reminder_hour", "review_reminder_hour BETWEEN 0 AND 23");
            });
            builder.Property(u => u.Email).HasMaxLength(255).IsRequired();
            builder.Property(u => u.DisplayName).HasMaxLength(100).IsRequired();
            builder.Property(u => u.CredentialVersion).IsConcurrencyToken();
            builder.Property(u => u.ExternalLoginVersion).HasDefaultValue(0).IsConcurrencyToken();
            builder.Property(u => u.Role).HasDefaultValue(UserRole.Learner);
            builder.Property(u => u.PasswordResetTokenHash).HasMaxLength(64).IsConcurrencyToken();

            builder.HasIndex(u => u.Email).IsUnique().HasDatabaseName(EmailIndexName);
            builder.HasIndex(u => u.PasswordResetTokenHash).IsUnique();
            builder.HasIndex(u => u.ReviewReminderToken).IsUnique();
            builder.HasIndex(u => u.ReviewReminderHour).HasFilter("review_reminder_hour IS NOT NULL");
        }
    }
}
