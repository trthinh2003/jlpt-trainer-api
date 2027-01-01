using FluentValidation;
using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace JlptTrainer.Application.Battles;

public record GetBattle(Guid Id) : IRequest<BattleDto>;
public record GetBattles(int Page) : IRequest<BattleSummary[]>;

/// Đủ để hiện một dòng lịch sử. Câu hỏi và đáp án chỉ có khi mở trận.
public record BattleSummary(Guid Id, JlptLevel Level, bool DueOnly, string Phase, DateTimeOffset StartedAt);

public sealed class GetBattlesValidator : AbstractValidator<GetBattles>
{
    public GetBattlesValidator() => RuleFor(x => x.Page).InclusiveBetween(1, 100000);
}

public sealed class GetBattlesHandler(IApplicationDbContext db, ICurrentUserService user, TimeProvider clock)
    : IRequestHandler<GetBattle, BattleDto>, IRequestHandler<GetBattles, BattleSummary[]>
{
    public async Task<BattleDto> Handle(GetBattle request, CancellationToken ct)
    {
        var battle = await db.Battles.AsNoTracking()
            .SingleOrDefaultAsync(b => b.UserId == user.UserId && b.Id == request.Id, ct)
            ?? throw new NotFoundException("Trận đấu", request.Id);
        return BattleDto.From(battle, clock.GetUtcNow());
    }

    public async Task<BattleSummary[]> Handle(GetBattles request, CancellationToken ct)
    {
        var rows = await db.Battles.AsNoTracking().Where(b => b.UserId == user.UserId)
            .OrderByDescending(b => b.StartedAt).ThenByDescending(b => b.Id)
            .Skip((request.Page - 1) * 10).Take(10).ToArrayAsync(ct);
        var now = clock.GetUtcNow();
        return rows.Select(b => new BattleSummary(b.Id, b.Level, b.DueOnly, b.Phase(now), b.StartedAt)).ToArray();
    }
}
