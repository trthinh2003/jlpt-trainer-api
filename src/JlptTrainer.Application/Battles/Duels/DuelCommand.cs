using System.Data.Common;
using FluentValidation;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Application.Dashboard.Commands.RecordGame;
using JlptTrainer.Domain.Enums;
using MediatR;
using Microsoft.Extensions.Logging;

namespace JlptTrainer.Application.Battles.Duels;

public record DuelCommand(string Action, string? Code = null, JlptLevel? Level = null,
    Guid? QuestionId = null, int? ChoiceId = null, Guid? RequestId = null,
    int? LimitSeconds = 60) : IRequest<DuelUpdate>;

public record DuelView(string Code, JlptLevel Level, int Sequence, string Phase, int? LimitSeconds, int? RemainingMs,
    bool Ready, bool OpponentJoined, bool OpponentReady, int[] Health, int Combo, int Turns,
    bool? LastRight, QuestionDto? Question, AnswerDto[]? Answers);
public record DuelUpdate(DuelView Mine, Guid? OtherId, DuelView? Other);

public sealed class DuelValidator : AbstractValidator<DuelCommand>
{
    public DuelValidator()
    {
        RuleFor(x => x.Action).Must(a => a is "create" or "join" or "ready" or "answer" or "sync" or "leave");
        RuleFor(x => x.Level).Must(l => l is JlptLevel.N5 or JlptLevel.N4 or JlptLevel.N3)
            .When(x => x.Action == "create");
        RuleFor(x => x.LimitSeconds).InclusiveBetween(30, 600);
        RuleFor(x => x.Code).NotEmpty().Matches("^[A-Z2-9]{6}$").Unless(x => x.Action == "create");
        When(x => x.Action == "answer", () =>
        {
            RuleFor(x => x.QuestionId).NotNull().NotEqual(Guid.Empty);
            RuleFor(x => x.RequestId).NotNull().NotEqual(Guid.Empty);
            RuleFor(x => x.ChoiceId).NotNull().InclusiveBetween(0, 3);
        });
    }
}

public sealed class DuelHandler(DuelRooms rooms, IApplicationDbContext db, IGamePlayStore plays, ICurrentUserService user,
    TimeProvider clock, ILogger<DuelHandler> logger) : IRequestHandler<DuelCommand, DuelUpdate>
{
    public async Task<DuelUpdate> Handle(DuelCommand request, CancellationToken ct)
    {
        var id = user.UserId;
        if (request.Action != "create")
        {
            var update = rooms.Apply(id, request);
            if (request.Action == "answer" && update.Mine.Turns == 1) await CountAsync(id, request.QuestionId!.Value, ct);
            return update;
        }

        var level = request.Level!.Value;
        var deck = await BattleDeck.Draw(db, id, clock.GetUtcNow(), new(level), ct);
        return rooms.Create(id, level, deck, request.LimitSeconds);
    }

    // Câu đầu của mỗi người có mã riêng nên dùng làm mã lượt chơi.
    private async Task CountAsync(Guid userId, Guid firstQuestion, CancellationToken ct)
    {
        try
        {
            await plays.RecordAsync(userId, firstQuestion, GameKind.Duel, clock.GetUtcNow(), ct);
        }
        catch (DbException exception)
        {
            logger.LogWarning("Duel was not counted as study time ({ErrorType}).", exception.GetType().Name);
        }
    }
}
