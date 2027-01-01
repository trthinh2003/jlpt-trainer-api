using FluentValidation;
using JlptTrainer.Application.Common.Interfaces;
using MediatR;

namespace JlptTrainer.Application.TalkResults;

public sealed record SaveTalkResults(IReadOnlyList<TalkResult> Results) : IRequest;

public sealed class SaveTalkResultsValidator : AbstractValidator<SaveTalkResults>
{
    public const int MaxResults = 100;

    public SaveTalkResultsValidator()
    {
        RuleFor(command => command.Results).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Cần ít nhất một cuộc hội thoại.")
            .Must(results => results.Count <= MaxResults).WithMessage($"Mỗi lần gửi tối đa {MaxResults} cuộc hội thoại.")
            .Must(results => results.All(IsValid)).WithMessage("Kết quả của một cuộc hội thoại không hợp lệ.")
            .Must(results => results.DistinctBy(result => result.Id).Count() == results.Count)
            .WithMessage("Một cuộc hội thoại bị gửi hai lần.");
    }

    private static bool IsValid(TalkResult? result) =>
        result is { Id.Length: > 0 and <= 40, Slips: >= 0 and < 100 } && result.Id.All(char.IsAsciiLetterOrDigit);
}

public sealed class SaveTalkResultsHandler(ITalkResultStore store, ICurrentUserService currentUser) : IRequestHandler<SaveTalkResults>
{
    public Task Handle(SaveTalkResults command, CancellationToken cancellationToken) =>
        store.MergeAsync(currentUser.UserId, command.Results, cancellationToken);
}
