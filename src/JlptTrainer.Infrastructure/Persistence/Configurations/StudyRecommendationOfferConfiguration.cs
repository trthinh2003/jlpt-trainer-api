using JlptTrainer.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JlptTrainer.Infrastructure.Persistence.Configurations;

internal sealed class StudyRecommendationOfferConfiguration : IEntityTypeConfiguration<StudyRecommendationOffer>
{
    public void Configure(EntityTypeBuilder<StudyRecommendationOffer> builder)
    {
        builder.ToTable("study_recommendation_offers");
        builder.HasKey(offer => new { offer.UserId, offer.CardType, offer.ReferenceId });
        builder.HasIndex(offer => offer.FirstOfferedAt);
        builder.HasOne<User>().WithMany().HasForeignKey(offer => offer.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
