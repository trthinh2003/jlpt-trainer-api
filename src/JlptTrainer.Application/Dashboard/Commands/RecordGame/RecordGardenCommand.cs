using FluentValidation;
using JlptTrainer.Application.Common.Interfaces;
using MediatR;

namespace JlptTrainer.Application.Dashboard.Commands.RecordGame;

public sealed record RecordGardenCommand(Guid PlayId) : IRequest;

public sealed class RecordGardenCommandValidator : AbstractValidator<RecordGardenCommand>
{
    public RecordGardenCommandValidator() => RuleFor(command => command.PlayId).NotEmpty();
}

public sealed class RecordGardenCommandHandler(IGamePlayStore plays, ICurrentUserService currentUser, TimeProvider timeProvider)
    : IRequestHandler<RecordGardenCommand>
{
    public Task Handle(RecordGardenCommand request, CancellationToken cancellationToken) =>
        plays.RecordAsync(currentUser.UserId, request.PlayId, GameKind.Garden, timeProvider.GetUtcNow(), cancellationToken);
}
