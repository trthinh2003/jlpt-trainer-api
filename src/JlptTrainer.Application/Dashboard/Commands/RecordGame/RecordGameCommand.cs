using FluentValidation;
using JlptTrainer.Application.Common.Interfaces;
using MediatR;

namespace JlptTrainer.Application.Dashboard.Commands.RecordGame;

/// `SecondsAgo` dùng khi kết quả gửi muộn vì mất mạng, để vẫn tính cho đúng ngày đã học.
public sealed record RecordGameCommand(Guid PlayId, GameKind Kind, int SecondsAgo = 0) : IRequest;

public sealed class RecordGameCommandValidator : AbstractValidator<RecordGameCommand>
{
    private const int MaxSecondsAgo = 7 * 24 * 60 * 60;

    public RecordGameCommandValidator()
    {
        RuleFor(command => command.PlayId).NotEmpty();
        RuleFor(command => command.SecondsAgo).InclusiveBetween(0, MaxSecondsAgo);
    }
}

public sealed class RecordGameCommandHandler(IGamePlayStore plays, ICurrentUserService currentUser, TimeProvider timeProvider)
    : IRequestHandler<RecordGameCommand>
{
    public Task Handle(RecordGameCommand request, CancellationToken cancellationToken) =>
        plays.RecordAsync(currentUser.UserId, request.PlayId, request.Kind,
            timeProvider.GetUtcNow().AddSeconds(-request.SecondsAgo), cancellationToken);
}
