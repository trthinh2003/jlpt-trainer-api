using JlptTrainer.Application.Common.Interfaces;
using MediatR;

namespace JlptTrainer.Application.TalkResults;

public sealed record GetTalkResults : IRequest<IReadOnlyList<TalkResult>>;

public sealed class GetTalkResultsHandler(ITalkResultStore store, ICurrentUserService currentUser)
    : IRequestHandler<GetTalkResults, IReadOnlyList<TalkResult>>
{
    public Task<IReadOnlyList<TalkResult>> Handle(GetTalkResults request, CancellationToken cancellationToken) =>
        store.LoadAsync(currentUser.UserId, cancellationToken);
}
