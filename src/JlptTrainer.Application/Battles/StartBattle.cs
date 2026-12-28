using FluentValidation;
using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Domain.Entities;
using JlptTrainer.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace JlptTrainer.Application.Battles;

/// <summary>LimitSeconds null: đấu tới khi có người hết HP.</summary>
public record StartBattle(JlptLevel Level, bool DueOnly = false, int? LimitSeconds = 60) : IRequest<BattleDto>;

public sealed class StartBattleValidator : AbstractValidator<StartBattle>
{
    public StartBattleValidator()
    {
        RuleFor(x => x.Level).Must(x => x is JlptLevel.N5 or JlptLevel.N4 or JlptLevel.N3);
        RuleFor(x => x.LimitSeconds).InclusiveBetween(30, 600);
    }
}

public sealed class StartBattleHandler(IApplicationDbContext db, ICurrentUserService user, TimeProvider clock)
    : IRequestHandler<StartBattle, BattleDto>
{
    public async Task<BattleDto> Handle(StartBattle request, CancellationToken ct)
    {
        var questions = await BattleDeck.Draw(db, user.UserId, clock.GetUtcNow(), request, ct);
        var now = clock.GetUtcNow();
        var battle = new Battle { UserId = user.UserId, Level = request.Level, DueOnly = request.DueOnly, Questions = questions,
            StartedAt = now,
            ExpiresAt = request.LimitSeconds is { } limit ? now.AddSeconds(limit) : DateTimeOffset.MaxValue };
        db.Battles.Add(battle);
        await db.SaveChangesAsync(ct);
        return BattleDto.From(battle, clock.GetUtcNow());
    }
}

internal static class BattleDeck
{
    // At most nine normal hits and four misses can leave both fighters standing.
    private const int Count = 14;
    private static string Clean(string text) => string.Join(" ", text.Normalize().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    public static async Task<BattleQuestion[]> Draw(IApplicationDbContext db, Guid userId,
        DateTimeOffset cutoff, StartBattle request, CancellationToken ct)
    {
        var rows = await db.Vocabs.Where(v => v.Level == request.Level)
            .Select(v => new
            {
                v.Id, v.Word, v.Meaning,
                Due = request.DueOnly ? db.ReviewCards
                    .Where(c => c.UserId == userId && c.CardType == CardType.Vocab &&
                                c.ReferenceId == v.Id && c.NextReviewDate <= cutoff)
                    .Select(c => (DateTimeOffset?)c.NextReviewDate).FirstOrDefault() : null
            }).ToArrayAsync(ct);
        var comparer = StringComparer.OrdinalIgnoreCase;
        var pool = rows.Select(v => new { v.Id, v.Due, Word = Clean(v.Word), Meaning = Clean(v.Meaning) })
            .Where(v => v.Word.Length > 0 && v.Meaning.Length > 0)
            .GroupBy(v => v.Word, comparer)
            .Where(group => group.Select(v => v.Meaning).Distinct(comparer).Count() == 1)
            .Select(group => group.OrderBy(v => v.Due ?? DateTimeOffset.MaxValue).ThenBy(v => v.Id).First()).ToArray();
        var meanings = pool.Select(v => v.Meaning).Distinct(comparer).ToArray();
        if (!request.DueOnly && (pool.Length < Count || meanings.Length < 4))
            throw new InsufficientDataException($"Cấp {request.Level} cần ít nhất 14 từ rõ nghĩa và 4 nghĩa khác nhau.");

        if (request.DueOnly)
        {
            pool = pool.Where(v => v.Due.HasValue).OrderBy(v => v.Due).ThenBy(v => v.Id).ToArray();
            if (pool.Length == 0)
                throw new InsufficientDataException($"Không có thẻ từ vựng đến hạn phù hợp ở {request.Level}. Hãy thử đấu thường.");
            if (meanings.Length < 4)
                throw new InsufficientDataException($"Kho {request.Level} cần ít nhất 4 nghĩa để tạo đáp án.");
        }
        else Random.Shared.Shuffle(pool.AsSpan());
        var questions = pool.Take(Count).Select(v =>
        {
            var choices = meanings.Where(m => !comparer.Equals(m, v.Meaning)).ToArray();
            Random.Shared.Shuffle(choices.AsSpan());
            var options = choices.Take(3).Append(v.Meaning).ToArray();
            Random.Shared.Shuffle(options.AsSpan());
            return new BattleQuestion(Guid.NewGuid(), v.Id, v.Word, options, Array.IndexOf(options, v.Meaning));
        }).ToArray();
        return questions;
    }
}
