using JlptTrainer.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JlptTrainer.Infrastructure.Persistence.Configurations;

internal sealed class SavedTalkConfiguration : IEntityTypeConfiguration<SavedTalk>
{
    public void Configure(EntityTypeBuilder<SavedTalk> builder)
    {
        builder.ToTable("talk_results");
        builder.HasKey(talk => new { talk.UserId, talk.TalkId });
        builder.Property(talk => talk.TalkId).HasMaxLength(40);
        builder.HasOne<User>().WithMany().HasForeignKey(talk => talk.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
