using JlptTrainer.Application.Common.Interfaces;
using MediatR;

namespace JlptTrainer.Application.PathProgress;

public sealed record GetPathProgress : IRequest<IReadOnlyList<PathProgressDto>>;

public sealed class GetPathProgressHandler(IPathProgressStore store, ICurrentUserService currentUser)
    : IRequestHandler<GetPathProgress, IReadOnlyList<PathProgressDto>>
{
    public Task<IReadOnlyList<PathProgressDto>> Handle(GetPathProgress request, CancellationToken cancellationToken) =>
        store.LoadAsync(currentUser.UserId, cancellationToken);
}
