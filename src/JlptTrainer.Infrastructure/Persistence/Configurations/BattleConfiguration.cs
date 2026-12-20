using System.Text.Json;
using JlptTrainer.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JlptTrainer.Infrastructure.Persistence.Configurations;

public sealed class BattleConfiguration : IEntityTypeConfiguration<Battle>
{
    public void Configure(EntityTypeBuilder<Battle> builder)
    {
        builder.HasOne<User>().WithMany().HasForeignKey(b => b.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(b => new { b.UserId, b.StartedAt, b.Id });
        builder.Property(b => b.Version).IsConcurrencyToken();
        Snapshot(builder.Property(b => b.Questions));
        Snapshot(builder.Property(b => b.Moves));
    }

    private static void Snapshot<T>(PropertyBuilder<T[]> property)
    {
        property.HasColumnType("jsonb").HasConversion(
            values => JsonSerializer.Serialize(values, JsonSerializerOptions.Default),
            json => JsonSerializer.Deserialize<T[]>(json, JsonSerializerOptions.Default)!,
            new Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer<T[]>(
                (a, b) => a!.SequenceEqual(b!), values => values.Length, values => values.ToArray()));
    }
}
