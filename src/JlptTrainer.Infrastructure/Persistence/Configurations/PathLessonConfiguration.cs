using JlptTrainer.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JlptTrainer.Infrastructure.Persistence.Configurations;

internal sealed class PathLessonConfiguration : IEntityTypeConfiguration<PathLesson>
{
    public void Configure(EntityTypeBuilder<PathLesson> builder)
    {
        builder.ToTable("path_lessons");
        builder.HasKey(lesson => new { lesson.UserId, lesson.Level, lesson.LessonId });
        builder.Property(lesson => lesson.LessonId).HasMaxLength(40);
        builder.HasOne<User>().WithMany().HasForeignKey(lesson => lesson.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
