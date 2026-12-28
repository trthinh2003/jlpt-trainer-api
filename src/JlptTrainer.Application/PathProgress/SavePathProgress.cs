using FluentValidation;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Domain.Enums;
using MediatR;

namespace JlptTrainer.Application.PathProgress;

public sealed record SavePathProgress(JlptLevel Level, string Active, IReadOnlyList<LessonProgress> Lessons) : IRequest;

public sealed class SavePathProgressValidator : AbstractValidator<SavePathProgress>
{
    public const int MaxLessons = 100;

    public SavePathProgressValidator()
    {
        RuleFor(command => command.Level).Must(level => level is JlptLevel.N5 or JlptLevel.N4 or JlptLevel.N3 or JlptLevel.N2)
            .WithMessage("Lộ trình có cấp N5, N4, N3 và N2.");
        RuleFor(command => command.Lessons).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Cần ít nhất một buổi học.")
            .Must(lessons => lessons.Count <= MaxLessons).WithMessage($"Mỗi lần gửi tối đa {MaxLessons} buổi học.")
            .Must(lessons => lessons.All(IsValid)).WithMessage("Tiến độ của một buổi học không hợp lệ.")
            .Must(lessons => lessons.DistinctBy(lesson => lesson.Id).Count() == lessons.Count)
            .WithMessage("Một buổi học bị gửi hai lần.")
            .Must((command, lessons) => lessons.Any(lesson => lesson.Id == command.Active))
            .WithMessage("Buổi đang mở phải nằm trong danh sách gửi.");
    }

    private static bool IsValid(LessonProgress? lesson) =>
        lesson is { Id.Length: > 0 and <= 40, Step: >= -1 and < 100, Round: >= 0 and < 10_000, Missed: not null }
        && lesson.Id.All(char.IsAsciiLetterOrDigit)
        && lesson.Missed.All(question => question >= 0 && question <= lesson.Step)
        && lesson.Missed.Distinct().Count() == lesson.Missed.Length
        && (lesson.Completed || !lesson.Recap);
}

public sealed class SavePathProgressHandler(
    IPathProgressStore store, ICurrentUserService currentUser, TimeProvider timeProvider) : IRequestHandler<SavePathProgress>
{
    public Task Handle(SavePathProgress command, CancellationToken cancellationToken) =>
        store.MergeAsync(currentUser.UserId, command.Level, command.Active, command.Lessons, timeProvider.GetUtcNow(), cancellationToken);
}
