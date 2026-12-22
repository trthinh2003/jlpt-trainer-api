using System.Net;
using System.Net.Http.Json;
using JlptTrainer.Application.ReviewCards.Commands.SubmitReview;
using JlptTrainer.Domain.Entities;
using JlptTrainer.Domain.Enums;
using JlptTrainer.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace JlptTrainer.Api.IntegrationTests.ReviewCards;

public class ReviewHttpConcurrencyTests(ReviewRaceFactory factory) : IClassFixture<ReviewRaceFactory>
{
    [Fact]
    public async Task DifferentRequestsOnSameVersion_ReturnOneSuccessAndOneConflict()
    {
        using var client = factory.CreateClient();
        var account = await client.AuthenticateAsync();
        var card = new ReviewCard(account.UserId, CardType.Vocab, Guid.NewGuid(), SrsCalculator.InitialState(DateTimeOffset.UtcNow));
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.ReviewCards.Add(card);
            await db.SaveChangesAsync();
        }
        factory.Gate.CardId = card.Id;
        var url = $"/api/reviewcards/{card.Id}/review";
        var responses = await Task.WhenAll(
            client.PostAsJsonAsync(url, new { grade = ReviewGrade.Good, requestId = Guid.NewGuid() }),
            client.PostAsJsonAsync(url, new { grade = ReviewGrade.Good, requestId = Guid.NewGuid() }));
        try
        {
            Assert.Equal(new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }, responses.Select(r => r.StatusCode).Order().ToArray());
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            Assert.Equal(1, await db.ReviewEvents.CountAsync(e => e.ReviewCardId == card.Id));
            Assert.Equal(1, (await db.ReviewCards.SingleAsync(c => c.Id == card.Id)).Version);
        }
        finally { foreach (var response in responses) response.Dispose(); }
    }
}

public sealed class ReviewRaceFactory : CustomWebApplicationFactory
{
    internal ReviewGate Gate { get; } = new();
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services => services.ConfigureDbContext<ApplicationDbContext>(options => options.AddInterceptors(Gate)));
    }

    internal sealed class ReviewGate : SaveChangesInterceptor
    {
        public Guid CardId { get; set; }
        private int arrivals;
        private readonly TaskCompletionSource both = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData data, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (data.Context?.ChangeTracker.Entries<ReviewEvent>().Any(e => e.State == EntityState.Added && e.Entity.ReviewCardId == CardId) == true)
            {
                if (Interlocked.Increment(ref arrivals) == 2) both.TrySetResult();
                await both.Task.WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);
            }
            return result;
        }
    }
}
