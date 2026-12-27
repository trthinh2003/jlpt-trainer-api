using FluentValidation;
using JlptTrainer.Application.Common.Interfaces;
using MediatR;

namespace JlptTrainer.Application.Dashboard.Commands.RecordGame;

public sealed record RecordGameCommand(Guid PlayId, GameKind Kind) : IRequest;

public sealed class RecordGameCommandValidator : AbstractValidator<RecordGameCommand>
{
    public RecordGameCommandValidator() => RuleFor(command => command.PlayId).NotEmpty();
}

public sealed class RecordGameCommandHandler(IGamePlayStore plays, ICurrentUserService currentUser, TimeProvider timeProvider)
    : IRequestHandler<RecordGameCommand>
{
    public Task Handle(RecordGameCommand request, CancellationToken cancellationToken) =>
        plays.RecordAsync(currentUser.UserId, request.PlayId, request.Kind, timeProvider.GetUtcNow(), cancellationToken);
}
