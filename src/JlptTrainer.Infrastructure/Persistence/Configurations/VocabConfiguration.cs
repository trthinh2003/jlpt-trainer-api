using JlptTrainer.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JlptTrainer.Infrastructure.Persistence.Configurations
{
    public class VocabConfiguration : IEntityTypeConfiguration<Vocab>
    {
        public void Configure(EntityTypeBuilder<Vocab> builder)
        {
            builder.Property(v => v.Word).HasMaxLength(100).IsRequired();
            builder.Property(v => v.Reading).HasMaxLength(100).IsRequired();
            builder.Property(v => v.Meaning).HasMaxLength(500).IsRequired();
            builder.HasQueryFilter(v => v.RetiredAt == null);
            builder.HasIndex(v => new { v.Word, v.Reading }).IsUnique().HasFilter("retired_at IS NULL");
            builder.HasOne(v => v.Image).WithOne().HasForeignKey<VocabImage>(image => image.VocabId)
                .OnDelete(DeleteBehavior.SetNull);

            builder.HasIndex(v => v.Level);  // lọc theo Level rất thường xuyên (màn hình luyện tập lọc theo N5/N4...)
        }
    }
}
