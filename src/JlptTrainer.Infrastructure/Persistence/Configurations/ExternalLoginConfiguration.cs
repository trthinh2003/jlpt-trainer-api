using JlptTrainer.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JlptTrainer.Infrastructure.Persistence.Configurations;

internal sealed class ExternalLoginConfiguration : IEntityTypeConfiguration<ExternalLogin>
{
    public void Configure(EntityTypeBuilder<ExternalLogin> builder)
    {
        builder.ToTable(table => table.HasCheckConstraint("ck_external_logins_valid_provider", "provider IN (0, 1)"));
        builder.HasKey(login => new { login.Provider, login.Subject });
        builder.HasIndex(login => new { login.UserId, login.Provider }).IsUnique();
        builder.Property(login => login.Subject).HasMaxLength(255);
        builder.HasOne<User>().WithMany().HasForeignKey(login => login.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
