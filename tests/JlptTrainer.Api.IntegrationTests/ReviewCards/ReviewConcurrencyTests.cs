using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Application.ReviewCards.Commands.SubmitReview;
using JlptTrainer.Domain.Entities;
using JlptTrainer.Domain.Enums;
using JlptTrainer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace JlptTrainer.Api.IntegrationTests.ReviewCards;

public class ReviewConcurrencyTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>
{
    private sealed class Current(Guid id) : ICurrentUserService { public Guid UserId => id; public bool CanManageCatalog => false; }

    private sealed class BothReadBarrier : SaveChangesInterceptor
    {
        private int arrivals;
        private readonly TaskCompletionSource both = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData data, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (Interlocked.Increment(ref arrivals) == 2) both.TrySetResult();
            await both.Task.WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);
            return result;
        }
    }

    [Fact]
    public async Task DifferentRequestsReadSameVersion_OnlyOneScheduleAndEventAreCommitted()
    {
        using var client = factory.CreateClient();
        var account = await client.AuthenticateAsync();
        var at = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        var card = new ReviewCard(account.UserId, CardType.Vocab, Guid.NewGuid(), SrsCalculator.InitialState(at));
        string connection;
        using (var scope = factory.Services.CreateScope())
        {
            var seed = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            connection = seed.Database.GetConnectionString()!;
            seed.ReviewCards.Add(card);
            await seed.SaveChangesAsync();
        }
        var barrier = new BothReadBarrier();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(connection).UseSnakeCaseNamingConvention().AddInterceptors(barrier).Options;
        async Task<bool> Submit()
        {
            await using var db = new ApplicationDbContext(options);
            var handler = new SubmitReviewCommandHandler(db, new Current(account.UserId), TimeProvider.System);
            try { await handler.Handle(new(card.Id, ReviewGrade.Good, Guid.NewGuid()), default); return true; }
            catch (ConflictException) { return false; }
        }
        var outcomes = await Task.WhenAll(Submit(), Submit());
        Assert.Single(outcomes, success => success);
        Assert.Single(outcomes, success => !success);
        using var checkScope = factory.Services.CreateScope();
        var check = checkScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(1, await check.ReviewEvents.CountAsync(e => e.ReviewCardId == card.Id));
        Assert.Equal(1, (await check.ReviewCards.SingleAsync(c => c.Id == card.Id)).Version);
    }
}
