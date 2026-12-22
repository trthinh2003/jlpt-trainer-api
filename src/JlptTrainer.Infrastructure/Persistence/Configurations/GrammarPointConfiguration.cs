using JlptTrainer.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JlptTrainer.Infrastructure.Persistence.Configurations
{
    public class GrammarPointConfiguration : IEntityTypeConfiguration<GrammarPoint>
    {
        internal const string CatalogKeyIndexName = "ix_grammar_points_pattern_meaning_level";

        public void Configure(EntityTypeBuilder<GrammarPoint> builder)
        {
            builder.Property(g => g.Pattern).HasMaxLength(200).IsRequired();
            builder.Property(g => g.Meaning).HasMaxLength(500).IsRequired();

            builder.HasQueryFilter(g => g.RetiredAt == null);
            builder.HasIndex(g => g.Level);
            builder.HasIndex(g => new { g.Pattern, g.Meaning, g.Level })
                .IsUnique()
                .HasFilter("retired_at IS NULL")
                .HasDatabaseName(CatalogKeyIndexName);
        }
    }
}
