using FluentValidation;
using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace JlptTrainer.Application.Battles;

public record AnswerBattle(Guid Id, Guid QuestionId, int ChoiceId, Guid RequestId) : IRequest<BattleDto>;

public sealed class AnswerBattleValidator : AbstractValidator<AnswerBattle>
{
    public AnswerBattleValidator()
    {
        RuleFor(x => x.QuestionId).NotEmpty();
        RuleFor(x => x.RequestId).NotEmpty();
        RuleFor(x => x.ChoiceId).InclusiveBetween(0, 3);
    }
}

public sealed class AnswerBattleHandler(IApplicationDbContext db, ICurrentUserService user, TimeProvider clock)
    : IRequestHandler<AnswerBattle, BattleDto>
{
    public async Task<BattleDto> Handle(AnswerBattle request, CancellationToken ct)
    {
        var owned = db.Battles.Where(b => b.Id == request.Id && b.UserId == user.UserId);
        var battle = await owned.SingleOrDefaultAsync(ct) ?? throw new NotFoundException("Trận đấu", request.Id);
        var now = clock.GetUtcNow();
        if (!battle.TryPlay(request.RequestId, request.QuestionId, request.ChoiceId, now))
            return Resolve(battle, request, now);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            var saved = await owned.AsNoTracking().SingleAsync(ct);
            return Resolve(saved, request, clock.GetUtcNow());
        }
        return BattleDto.From(battle, clock.GetUtcNow());
    }

    private static BattleDto Resolve(Battle battle, AnswerBattle request, DateTimeOffset now)
    {
        var move = battle.Moves.SingleOrDefault(m => m.RequestId == request.RequestId);
        if (move != null ? move.QuestionId == request.QuestionId && move.Choice == request.ChoiceId
            : battle.Phase(now) == "timeout")
            return BattleDto.From(battle, now);
        throw new ConflictException("Câu hỏi đã thay đổi hoặc lượt trả lời không hợp lệ.");
    }
}
