using System.Net;
using System.Net.Http.Json;
using JlptTrainer.Domain.Entities;
using JlptTrainer.Domain.Enums;
using JlptTrainer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace JlptTrainer.Api.IntegrationTests.MockTests;

public class MockTestAttemptBoundaryTests(ClockWebApplicationFactory factory) : IClassFixture<ClockWebApplicationFactory>
{
    [Fact]
    public async Task DeadlineRetryOwnershipAndResultCount_AreConsistentOverHttp()
    {
        using var learner = factory.CreateClient();
        using var other = factory.CreateClient();
        var account = await learner.AuthenticateAsync();
        await other.AuthenticateAsync();
        var deadline = new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
        var attempts = Enumerable.Range(0, 3).Select(_ =>
        {
            var attempt = new MockTestAttempt(
                account.UserId, CardType.Vocab, JlptLevel.N5, deadline.AddMinutes(-15), deadline);
            attempt.Questions.Add(new MockTestAttemptQuestion(0, Guid.NewGuid(), "word", "reading", ["a", "b", "c", "d"], 0));
            return attempt;
        }).ToArray();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.MockTestAttempts.AddRange(attempts);
            await db.SaveChangesAsync();
        }
        static string Url(MockTestAttempt a) => $"/api/mocktests/attempts/{a.Id}/submit";
        factory.Clock.Now = deadline.AddTicks(-10);
        using var first = await learner.PostAsJsonAsync(Url(attempts[0]), new { selectedChoices = new int?[] { 0 } });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var id = await first.Content.ReadFromJsonAsync<Guid>();
        factory.Clock.Now = deadline;
        using var at = await learner.PostAsJsonAsync(Url(attempts[1]), new { selectedChoices = new int?[] { 0 } });
        Assert.Equal(HttpStatusCode.Gone, at.StatusCode);
        factory.Clock.Now = deadline.AddTicks(10);
        using var after = await learner.PostAsJsonAsync(Url(attempts[2]), new { selectedChoices = new int?[] { 0 } });
        Assert.Equal(HttpStatusCode.Gone, after.StatusCode);
        using var retry = await learner.PostAsJsonAsync(Url(attempts[0]), new { selectedChoices = new int?[] { 0 } });
        Assert.Equal(id, await retry.Content.ReadFromJsonAsync<Guid>());
        using var changed = await learner.PostAsJsonAsync(Url(attempts[0]), new { selectedChoices = new int?[] { 1 } });
        Assert.Equal(HttpStatusCode.Conflict, changed.StatusCode);
        using var forbidden = await other.PostAsJsonAsync(Url(attempts[0]), new { selectedChoices = new int?[] { 0 } });
        Assert.Equal(HttpStatusCode.NotFound, forbidden.StatusCode);
        using var checkScope = factory.Services.CreateScope();
        var check = checkScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(1, await check.MockTests.CountAsync(m => m.UserId == account.UserId));
    }
}
