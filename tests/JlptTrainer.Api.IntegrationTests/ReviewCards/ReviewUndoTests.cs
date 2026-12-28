using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using JlptTrainer.Application.Dashboard.Queries.GetStudyHeatmap;
using JlptTrainer.Application.ReviewCards.Commands.SubmitReview;
using JlptTrainer.Domain.Entities;
using JlptTrainer.Domain.Enums;
using JlptTrainer.Domain.ValueObjects;
using JlptTrainer.Infrastructure.Persistence;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace JlptTrainer.Api.IntegrationTests.ReviewCards;

public sealed class ReviewUndoTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>
{
    private static readonly DateTimeOffset Due = new(2026, 12, 1, 3, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task MissingGrade_DoesNotChangeTheCardOrConsumeTheRequestId()
    {
        using var client = factory.CreateClient();
        var card = await AddCardAsync(await client.AuthenticateAsync());
        var requestId = Guid.NewGuid();
        var before = await FindAsync(card);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(Url(card), new { })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(Url(card), new { requestId })).StatusCode);
        var unchanged = await FindAsync(card);
        Assert.Equal((before.Version, before.Repetitions, before.IntervalDays, before.NextReviewDate),
            (unchanged.Version, unchanged.Repetitions, unchanged.IntervalDays, unchanged.NextReviewDate));
        Assert.Equal(0, await ReviewsTodayAsync(client));

        await GradeAsync(client, card, ReviewGrade.Again, requestId);
        var reviewed = await FindAsync(card);
        Assert.Equal((before.Version + 1, 0, 1), (reviewed.Version, reviewed.Repetitions, reviewed.IntervalDays));
        Assert.Equal(1, await ReviewsTodayAsync(client));
    }

    [Fact]
    public async Task Undo_RestoresScheduleAndHeatmap_AndIsSafeToRepeat()
    {
        using var client = factory.CreateClient();
        var card = await AddCardAsync(await client.AuthenticateAsync());
        var requestId = Guid.NewGuid();
        await GradeAsync(client, card, ReviewGrade.Easy, requestId);
        Assert.Equal(1, await ReviewsTodayAsync(client));

        Assert.Equal(HttpStatusCode.NoContent, (await UndoAsync(client, card, requestId)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await UndoAsync(client, card, requestId)).StatusCode);

        var restored = await FindAsync(card);
        Assert.Equal((2.2, 12, 3, Due, null, 2),
            (restored.EaseFactor, restored.IntervalDays, restored.Repetitions, restored.NextReviewDate, restored.LastReviewedAt, restored.Version));
        Assert.Equal(0, await ReviewsTodayAsync(client));

        // Bản gửi lại đến trễ của lượt đã hoàn tác không được chấm thẻ lần nữa.
        var late = await client.PostAsJsonAsync(Url(card), new { grade = ReviewGrade.Easy, requestId });
        Assert.Equal(HttpStatusCode.Conflict, late.StatusCode);

        var again = await GradeAsync(client, card, ReviewGrade.Good, Guid.NewGuid());
        Assert.Equal(26, again.IntervalDays);
        Assert.Equal(1, await ReviewsTodayAsync(client));
    }

    [Fact]
    public async Task Undo_OnlyAcceptsTheLatestReview()
    {
        using var client = factory.CreateClient();
        var card = await AddCardAsync(await client.AuthenticateAsync());
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var afterFirst = await GradeAsync(client, card, ReviewGrade.Good, first);
        await GradeAsync(client, card, ReviewGrade.Easy, second);

        Assert.Equal(HttpStatusCode.Conflict, (await UndoAsync(client, card, first)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await UndoAsync(client, card, second)).StatusCode);
        Assert.Equal(afterFirst.NextReviewDate, (await FindAsync(card)).NextReviewDate);
        Assert.Equal(HttpStatusCode.Conflict, (await UndoAsync(client, card, first)).StatusCode);
    }

    [Fact]
    public async Task Undo_RejectsOtherLearnersMissingReviewsAndHistoryWithoutOldSchedule()
    {
        using var owner = factory.CreateClient();
        using var other = factory.CreateClient();
        using var guest = factory.CreateClient();
        var card = await AddCardAsync(await owner.AuthenticateAsync());
        await other.AuthenticateAsync();
        var requestId = Guid.NewGuid();
        var graded = await GradeAsync(owner, card, ReviewGrade.Good, requestId);

        Assert.Equal(HttpStatusCode.Unauthorized, (await UndoAsync(guest, card, requestId)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await UndoAsync(other, card, requestId)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await UndoAsync(owner, card, Guid.NewGuid())).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await UndoAsync(owner, card, Guid.Empty)).StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.ReviewEvents.Where(review => review.RequestId == requestId).ExecuteUpdateAsync(update => update
                .SetProperty(review => review.CardVersion, (int?)null)
                .SetProperty(review => review.PreviousEaseFactor, (double?)null));
        }
        Assert.Equal(HttpStatusCode.Conflict, (await UndoAsync(owner, card, requestId)).StatusCode);
        Assert.Equal(graded.NextReviewDate, (await FindAsync(card)).NextReviewDate);
    }

    [Fact]
    public async Task ConcurrentUndoAndGrade_KeepOneConsistentSchedule()
    {
        using var client = factory.CreateClient();
        var account = await client.AuthenticateAsync();
        for (var round = 0; round < 5; round++)
        {
            var card = await AddCardAsync(account);
            var requestId = Guid.NewGuid();
            await GradeAsync(client, card, ReviewGrade.Easy, requestId);

            var undoes = await Task.WhenAll(UndoAsync(client, card, requestId), UndoAsync(client, card, requestId));
            Assert.All(undoes, response => Assert.Equal(HttpStatusCode.NoContent, response.StatusCode));
            Assert.Equal((Due, 2), ((await FindAsync(card)).NextReviewDate, (await FindAsync(card)).Version));

            var latest = Guid.NewGuid();
            await GradeAsync(client, card, ReviewGrade.Good, latest);
            var undo = UndoAsync(client, card, latest);
            var grade = client.PostAsJsonAsync(Url(card), new { grade = ReviewGrade.Hard, requestId = Guid.NewGuid() });
            await Task.WhenAll(undo, grade);
            Assert.Contains((await undo).StatusCode, new[] { HttpStatusCode.NoContent, HttpStatusCode.Conflict });
            Assert.Contains((await grade).StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict });
            var saved = await FindAsync(card);
            using var scope = factory.Services.CreateScope();
            var counted = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().ReviewEvents
                .Where(review => review.ReviewCardId == card && review.UndoneAt == null).ToListAsync();
            var changes = new[] { (await undo).IsSuccessStatusCode, (await grade).IsSuccessStatusCode }.Count(done => done);
            Assert.Equal(3 + changes, saved.Version);
            Assert.Equal(counted.Count == 0 ? Due : counted.MaxBy(review => review.CardVersion)!.NextReviewDate, saved.NextReviewDate);
        }
    }

    [Fact]
    public async Task RepeatedUndo_FinishingBetweenTheFirstOnesReads_StillSucceeds()
    {
        var pause = new PauseAfterRead();
        using var app = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.ConfigureDbContext<ApplicationDbContext>(options => options.AddInterceptors(pause))));
        using var client = app.CreateClient();
        var card = await AddCardAsync(await client.AuthenticateAsync());
        var requestId = Guid.NewGuid();
        await GradeAsync(client, card, ReviewGrade.Good, requestId);

        pause.Arm();
        var first = UndoAsync(client, card, requestId);
        await pause.Reached.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(HttpStatusCode.NoContent, (await UndoAsync(client, card, requestId)).StatusCode);
        pause.Resume();
        Assert.Equal(HttpStatusCode.NoContent, (await first).StatusCode);
        Assert.Equal(Due, (await FindAsync(card)).NextReviewDate);
    }

    private sealed class PauseAfterRead : DbCommandInterceptor
    {
        private readonly TaskCompletionSource _reached = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _resume = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _armed;

        public Task Reached => _reached.Task;
        public void Arm() => _armed = 1;
        public void Resume() => _resume.TrySetResult();

        public override async ValueTask<DbDataReader> ReaderExecutedAsync(
            DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("FROM review_") && Interlocked.Exchange(ref _armed, 0) == 1)
            {
                _reached.SetResult();
                await _resume.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
            }
            return result;
        }
    }

    private static string Url(Guid card) => $"/api/reviewcards/{card}/review";
    private static Task<HttpResponseMessage> UndoAsync(HttpClient client, Guid card, Guid requestId) =>
        client.DeleteAsync($"{Url(card)}/{requestId}");

    private static async Task<SubmitReviewResult> GradeAsync(HttpClient client, Guid card, ReviewGrade grade, Guid requestId)
    {
        var response = await client.PostAsJsonAsync(Url(card), new { grade, requestId });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<SubmitReviewResult>())!;
    }

    private static async Task<long> ReviewsTodayAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<List<HeatmapEntryDto>>("/api/dashboard/heatmap?days=2"))!.Sum(day => day.ReviewCount);

    private async Task<Guid> AddCardAsync(JlptTrainer.Application.Auth.Commands.Register.AuthResult account)
    {
        var card = new ReviewCard(account.UserId, CardType.Vocab, Guid.NewGuid(), new SrsResult(2.2, 12, 3, Due));
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.ReviewCards.Add(card);
        await db.SaveChangesAsync();
        return card.Id;
    }

    private async Task<ReviewCard> FindAsync(Guid card)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().ReviewCards.AsNoTracking().SingleAsync(c => c.Id == card);
    }
}
