using FluentValidation;
using JlptTrainer.Application.AudioLessons.Lyrics;
using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace JlptTrainer.Application.AudioLessons.Commands.TranslateAudioLyrics;

public sealed record TranslateAudioLyrics(Guid Id, string? English) : IRequest;

public sealed class TranslateAudioLyricsValidator : AbstractValidator<TranslateAudioLyrics>
{
    public TranslateAudioLyricsValidator() => RuleFor(request => request.English).WithLrcLength();
}

public sealed class TranslateAudioLyricsHandler(IApplicationDbContext db) : IRequestHandler<TranslateAudioLyrics>
{
    public async Task Handle(TranslateAudioLyrics request, CancellationToken ct)
    {
        var lesson = await db.PublishedAudioLessons().AsTracking().SingleOrDefaultAsync(lesson => lesson.Id == request.Id, ct)
            ?? throw new NotFoundException(nameof(AudioLesson), request.Id);
        EnglishLyrics.AddTo(LrcLyrics.Parse(lesson.Lyrics), request.English);
        lesson.EnglishLyrics = EnglishLyrics.Stored(request.English);
        await db.SaveChangesAsync(ct);
    }
}
