using FluentValidation;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Domain.Enums;
using MediatR;

namespace JlptTrainer.Application.Battles.Duels;

public record DuelCommand(string Action, string? Code = null, JlptLevel? Level = null,
    Guid? QuestionId = null, int? ChoiceId = null, Guid? RequestId = null) : IRequest<DuelUpdate>;

public record DuelView(string Code, JlptLevel Level, int Sequence, string Phase, int RemainingMs,
    bool Ready, bool OpponentJoined, bool OpponentReady, int[] Health, int Combo, int Turns,
    bool? LastRight, QuestionDto? Question);
public record DuelUpdate(DuelView Mine, Guid? OtherId, DuelView? Other);

public sealed class DuelValidator : AbstractValidator<DuelCommand>
{
    public DuelValidator()
    {
        RuleFor(x => x.Action).Must(a => a is "create" or "join" or "ready" or "answer" or "sync" or "leave");
        RuleFor(x => x.Level).Must(l => l is JlptLevel.N5 or JlptLevel.N4 or JlptLevel.N3)
            .When(x => x.Action == "create");
        RuleFor(x => x.Code).NotEmpty().Matches("^[A-Z2-9]{6}$").Unless(x => x.Action == "create");
        When(x => x.Action == "answer", () =>
        {
            RuleFor(x => x.QuestionId).NotNull().NotEqual(Guid.Empty);
            RuleFor(x => x.RequestId).NotNull().NotEqual(Guid.Empty);
            RuleFor(x => x.ChoiceId).NotNull().InclusiveBetween(0, 3);
        });
    }
}

public sealed class DuelHandler(DuelRooms rooms, IApplicationDbContext db, ICurrentUserService user, TimeProvider clock)
    : IRequestHandler<DuelCommand, DuelUpdate>
{
    public async Task<DuelUpdate> Handle(DuelCommand request, CancellationToken ct)
    {
        var id = user.UserId;
        if (request.Action != "create") return rooms.Apply(id, request);
        var level = request.Level!.Value;
        var deck = await BattleDeck.Draw(db, id, clock.GetUtcNow(), new(level), ct);
        return rooms.Create(id, level, deck);
    }
}
