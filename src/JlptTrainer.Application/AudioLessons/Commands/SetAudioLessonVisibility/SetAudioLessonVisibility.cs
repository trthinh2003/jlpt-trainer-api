using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace JlptTrainer.Application.AudioLessons.Commands.SetAudioLessonVisibility;

public sealed record SetAudioLessonVisibility(Guid Id, bool IsHidden) : IRequest;

public sealed class SetAudioLessonVisibilityHandler(IApplicationDbContext db) : IRequestHandler<SetAudioLessonVisibility>
{
    public async Task Handle(SetAudioLessonVisibility request, CancellationToken ct)
    {
        var changed = await db.PublishedAudioLessons().Where(lesson => lesson.Id == request.Id)
            .ExecuteUpdateAsync(update => update.SetProperty(lesson => lesson.IsHidden, request.IsHidden), ct);
        if (changed == 0) throw new NotFoundException(nameof(AudioLesson), request.Id);
    }
}
