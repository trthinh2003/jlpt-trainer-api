using JlptTrainer.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JlptTrainer.Infrastructure.Persistence.Configurations;

internal sealed class GamePlayConfiguration : IEntityTypeConfiguration<GamePlay>
{
    public void Configure(EntityTypeBuilder<GamePlay> builder)
    {
        builder.ToTable("game_plays");
        builder.HasKey(play => new { play.UserId, play.Id });
        builder.HasIndex(play => new { play.UserId, play.PlayedAt });
        builder.HasOne<User>().WithMany().HasForeignKey(play => play.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
