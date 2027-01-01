using System.Net;
using System.Net.Http.Json;
using JlptTrainer.Application.Dashboard.Queries.GetProgressStats;
using JlptTrainer.Application.Dashboard.Queries.GetStudyHeatmap;
using JlptTrainer.Application.ReviewCards.Commands.AddToReview;
using JlptTrainer.Application.ReviewCards.Commands.SubmitReview;
using JlptTrainer.Application.Vocabs.Commands.CreateVocab;
using JlptTrainer.Domain.Entities;
using JlptTrainer.Domain.Enums;
using JlptTrainer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;

namespace JlptTrainer.Api.IntegrationTests.Dashboard;

public sealed class DashboardEndpointsTests(ClockWebApplicationFactory factory)
    : IClassFixture<ClockWebApplicationFactory>
{
    [Fact]
    public async Task Heatmap_ReviewsAroundUtcMidnightStayOnTheSameVietnamDay()
    {
        var midnight = new DateTimeOffset(2026, 12, 31, 0, 0, 0, TimeSpan.Zero);
        factory.Clock.Now = midnight.AddTicks(-10);
        using var learner = factory.CreateClient();
        using var manager = factory.CreateClient();
        await learner.AuthenticateAsync();
        await manager.AuthenticateAsCatalogManagerAsync(factory);
        var cardId = await AddCardAsync(learner, await CreateVocabAsync(manager));
        await GradeAsync(learner, cardId, Guid.NewGuid());
        factory.Clock.Now = midnight;
        await GradeAsync(learner, cardId, Guid.NewGuid());

        var heatmap = await learner.GetFromJsonAsync<List<HeatmapEntryDto>>("/api/dashboard/heatmap?days=2");
        Assert.Equal(new HeatmapEntryDto(new DateOnly(2026, 12, 31), 2), Assert.Single(heatmap!));
    }

    [Fact]
    public async Task Dashboard_GroupsReviewsByVietnamDayAndKeepsHistoryAfterCardDeletion()
    {
        // 17:00 UTC là 0:00 giờ Việt Nam.
        var lastDay = new DateTimeOffset(2026, 11, 18, 16, 59, 59, TimeSpan.Zero).AddTicks(7);
        factory.Clock.Now = lastDay;
        using var learner = factory.CreateClient();
        using var manager = factory.CreateClient();
        using var other = factory.CreateClient();
        var learnerAccount = await learner.AuthenticateAsync();
        var otherAccount = await other.AuthenticateAsync();
        await manager.AuthenticateAsCatalogManagerAsync(factory);
        var vocabId = await CreateVocabAsync(manager);
        var cardId = await AddCardAsync(learner, vocabId);
        var firstRequest = Guid.NewGuid();
        var first = await GradeAsync(learner, cardId, firstRequest);

        factory.Clock.Now = new DateTimeOffset(2026, 11, 18, 17, 0, 0, TimeSpan.Zero);
        await GradeAsync(learner, cardId, Guid.NewGuid());
        // 23:30 UTC là 6:30 sáng, vẫn thuộc ngày 19 ở Việt Nam.
        factory.Clock.Now = new DateTimeOffset(2026, 11, 18, 23, 30, 0, TimeSpan.Zero);
        await GradeAsync(learner, cardId, Guid.NewGuid());
        Assert.Equal(first, await GradeAsync(learner, cardId, firstRequest));

        Assert.Equal(HttpStatusCode.Forbidden, (await other.PostAsJsonAsync(
            $"/api/reviewcards/{cardId}/review", new { grade = ReviewGrade.Good, requestId = firstRequest })).StatusCode);
        var heatmap = await learner.GetFromJsonAsync<List<HeatmapEntryDto>>("/api/dashboard/heatmap?days=2");
        Assert.Collection(heatmap!,
            day => Assert.Equal(new HeatmapEntryDto(new DateOnly(2026, 11, 18), 1), day),
            day => Assert.Equal(new HeatmapEntryDto(new DateOnly(2026, 11, 19), 2), day));
        var today = await learner.GetFromJsonAsync<List<HeatmapEntryDto>>("/api/dashboard/heatmap?days=1");
        Assert.Equal(new HeatmapEntryDto(new DateOnly(2026, 11, 19), 2), Assert.Single(today!));
        Assert.Empty((await other.GetFromJsonAsync<List<HeatmapEntryDto>>("/api/dashboard/heatmap?days=2"))!);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.MockTests.AddRange(
            MockResult(learnerAccount.UserId, correct: 5),
            MockResult(learnerAccount.UserId, correct: 10),
            MockResult(learnerAccount.UserId, correct: 2, CardType.Kanji),
            MockResult(otherAccount.UserId, correct: 0));
        await db.SaveChangesAsync();

        var progress = await learner.GetFromJsonAsync<ProgressStatsResult>("/api/dashboard/progress");
        Assert.NotNull(progress);
        Assert.Equal(new CardTypeProgressDto(CardType.Vocab, 1, 1), Assert.Single(progress.CardProgress));
        Assert.Equal(
        [
            new(new DateOnly(2026, 11, 19), CardType.Vocab, JlptLevel.N5, 75, 2),
            new(new DateOnly(2026, 11, 19), CardType.Kanji, JlptLevel.N5, 20, 1),
        ], progress.MockTestTrend);

        Assert.Equal(HttpStatusCode.NoContent, (await manager.DeleteAsync($"/api/vocabs/{vocabId}")).StatusCode);
        var afterDeletion = await learner.GetFromJsonAsync<List<HeatmapEntryDto>>("/api/dashboard/heatmap?days=2");
        Assert.Equal(heatmap!, afterDeletion!);
    }

    [Fact]
    public async Task Heatmap_CountsAnsweredGamesByVietnamDay()
    {
        factory.Clock.Now = new DateTimeOffset(2026, 11, 22, 5, 0, 0, TimeSpan.Zero);
        using var learner = factory.CreateClient();
        using var manager = factory.CreateClient();
        using var other = factory.CreateClient();
        var learnerAccount = await learner.AuthenticateAsync();
        var otherAccount = await other.AuthenticateAsync();
        await manager.AuthenticateAsCatalogManagerAsync(factory);
        await GradeAsync(learner, await AddCardAsync(learner, await CreateVocabAsync(manager)), Guid.NewGuid());

        // 17:00 UTC ngày 20 là 0:00 ngày 21 giờ Việt Nam.
        var midnight = new DateTimeOffset(2026, 11, 20, 17, 0, 0, TimeSpan.Zero);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.Battles.AddRange(
            Game(learnerAccount.UserId, midnight.AddDays(-1).AddTicks(-10), answered: true),
            Game(learnerAccount.UserId, midnight.AddTicks(-10), answered: true),
            Game(learnerAccount.UserId, midnight, answered: false),
            Game(learnerAccount.UserId, factory.Clock.Now, answered: true),
            Game(learnerAccount.UserId, factory.Clock.Now, answered: true),
            Game(otherAccount.UserId, midnight, answered: true));
        await db.SaveChangesAsync();

        var heatmap = await learner.GetFromJsonAsync<List<HeatmapEntryDto>>("/api/dashboard/heatmap?days=3");
        Assert.Equal(
        [
            new HeatmapEntryDto(new DateOnly(2026, 11, 20), 0, 1),
            new HeatmapEntryDto(new DateOnly(2026, 11, 22), 1, 2),
        ], heatmap!);
        Assert.Equal(new HeatmapEntryDto(new DateOnly(2026, 11, 21), 0, 1),
            Assert.Single((await other.GetFromJsonAsync<List<HeatmapEntryDto>>("/api/dashboard/heatmap?days=3"))!));
    }

    [Theory]
    [InlineData("garden-plays")]
    [InlineData("stall-plays")]
    [InlineData("talk-plays")]
    public async Task GamePlays_CountOncePerRoundOnTheVietnamDayTheyHappened(string route)
    {
        using var learner = factory.CreateClient();
        using var other = factory.CreateClient();
        using var guest = factory.CreateClient();
        await learner.AuthenticateAsync();
        await other.AuthenticateAsync();
        var round = Guid.NewGuid();
        Task<HttpResponseMessage> Record(HttpClient client, Guid id) =>
            client.PutAsync($"/api/dashboard/{route}/{id}", null);

        // 16:59 UTC là 23:59 giờ Việt Nam.
        factory.Clock.Now = new DateTimeOffset(2026, 11, 24, 16, 59, 0, TimeSpan.Zero);
        var sent = await Task.WhenAll(Record(learner, round), Record(learner, round));
        Assert.All(sent, response => Assert.Equal(HttpStatusCode.NoContent, response.StatusCode));
        factory.Clock.Now += TimeSpan.FromMinutes(1);
        await Record(learner, round);
        await Record(learner, Guid.NewGuid());
        await Record(learner, Guid.NewGuid());
        Assert.Equal(HttpStatusCode.NoContent, (await Record(other, round)).StatusCode);

        Assert.Equal(
        [
            new HeatmapEntryDto(new DateOnly(2026, 11, 24), 0, 1),
            new HeatmapEntryDto(new DateOnly(2026, 11, 25), 0, 2),
        ], (await learner.GetFromJsonAsync<List<HeatmapEntryDto>>("/api/dashboard/heatmap?days=2"))!);
        Assert.Equal(HttpStatusCode.BadRequest, (await Record(learner, Guid.Empty)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Record(guest, round)).StatusCode);
    }

    [Fact]
    public async Task TalkSentLate_CountsForTheDayItEnded()
    {
        using var learner = factory.CreateClient();
        await learner.AuthenticateAsync();
        Task<HttpResponseMessage> Record(int secondsAgo) =>
            learner.PutAsync($"/api/dashboard/talk-plays/{Guid.NewGuid()}?secondsAgo={secondsAgo}", null);

        // 00:01 ngày 25 giờ Việt Nam, cuộc nói chuyện xong trước đó hai phút.
        factory.Clock.Now = new DateTimeOffset(2026, 11, 24, 17, 1, 0, TimeSpan.Zero);
        Assert.Equal(HttpStatusCode.NoContent, (await Record(120)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Record(-1)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Record(7 * 24 * 60 * 60 + 1)).StatusCode);

        Assert.Equal(new HeatmapEntryDto(new DateOnly(2026, 11, 24), 0, 1),
            Assert.Single((await learner.GetFromJsonAsync<List<HeatmapEntryDto>>("/api/dashboard/heatmap?days=10"))!));
    }

    [Fact]
    public async Task ConcurrentRetries_WithSameRequestId_RecordOnlyOneReview()
    {
        factory.Clock.Now = new DateTimeOffset(2026, 11, 20, 12, 0, 0, TimeSpan.Zero);
        using var learner = factory.CreateClient();
        using var manager = factory.CreateClient();
        await learner.AuthenticateAsync();
        await manager.AuthenticateAsCatalogManagerAsync(factory);
        var cardId = await AddCardAsync(learner, await CreateVocabAsync(manager));
        var requestId = Guid.NewGuid();

        var results = await Task.WhenAll(GradeAsync(learner, cardId, requestId), GradeAsync(learner, cardId, requestId));
        Assert.Equal(results[0], results[1]);
        var duplicateWithDifferentGrade = await learner.PostAsJsonAsync(
            $"/api/reviewcards/{cardId}/review", new { grade = ReviewGrade.Again, requestId });
        Assert.Equal(HttpStatusCode.Conflict, duplicateWithDifferentGrade.StatusCode);

        var heatmap = await learner.GetFromJsonAsync<List<HeatmapEntryDto>>("/api/dashboard/heatmap?days=1");
        Assert.Equal(1, Assert.Single(heatmap!).ReviewCount);
    }

    [Fact]
    public async Task Migration_PreservesLastReviewFromLegacyCard()
    {
        factory.Clock.Now = new DateTimeOffset(2026, 11, 20, 12, 0, 0, TimeSpan.Zero);
        using var learner = factory.CreateClient();
        var learnerAccount = await learner.AuthenticateAsync();
        var reviewId = Guid.NewGuid();
        var contentId = Guid.NewGuid();
        var reviewedAt = factory.Clock.GetUtcNow().AddDays(-1);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var migrator = db.GetService<IMigrator>();

        await migrator.MigrateAsync("20261119140735_AddUserRole");
        try
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO review_cards (id, user_id, card_type, reference_id, ease_factor, interval_days,
                                          repetitions, next_review_date, last_reviewed_at, created_at)
                VALUES ({reviewId}, {learnerAccount.UserId}, {(int)CardType.Vocab}, {contentId}, 2.5, 1,
                        1, {reviewedAt.AddDays(1)}, {reviewedAt}, {reviewedAt});
                """);
        }
        finally
        {
            await migrator.MigrateAsync();
        }

        var heatmap = await learner.GetFromJsonAsync<List<HeatmapEntryDto>>("/api/dashboard/heatmap?days=2");
        Assert.Equal(new HeatmapEntryDto(new DateOnly(2026, 11, 19), 1), Assert.Single(heatmap!));
        var backfill = await db.ReviewEvents.SingleAsync(review => review.ReviewCardId == reviewId);
        Assert.Null(backfill.Grade);
    }

    private MockTest MockResult(Guid userId, int correct, CardType cardType = CardType.Vocab) => new()
    {
        UserId = userId,
        CardType = cardType,
        Level = JlptLevel.N5,
        TotalQuestions = 10,
        CorrectAnswers = correct,
        Duration = TimeSpan.FromMinutes(1),
        TakenAt = factory.Clock.GetUtcNow(),
    };

    private static Battle Game(Guid userId, DateTimeOffset startedAt, bool answered)
    {
        var question = new BattleQuestion(Guid.NewGuid(), Guid.NewGuid(), "猫", ["mèo", "chó", "cá", "chim"], 0);
        var battle = new Battle
        {
            UserId = userId, Level = JlptLevel.N5, StartedAt = startedAt, ExpiresAt = startedAt.AddSeconds(60), Questions = [question],
        };
        if (answered) Assert.True(battle.TryPlay(Guid.NewGuid(), question.Id, 1, startedAt.AddSeconds(2)));
        return battle;
    }

    private static async Task<Guid> CreateVocabAsync(HttpClient manager)
    {
        var response = await manager.PostAsJsonAsync("/api/vocabs",
            new CreateVocabCommand($"話す{Guid.NewGuid():N}", "はなす", "nói", null, null, JlptLevel.N5));
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<Guid>();
    }

    private static async Task<Guid> AddCardAsync(HttpClient learner, Guid vocabId)
    {
        var response = await learner.PostAsJsonAsync("/api/reviewcards", new AddToReviewCommand(CardType.Vocab, vocabId));
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<Guid>();
    }

    private static async Task<SubmitReviewResult> GradeAsync(HttpClient learner, Guid cardId, Guid requestId)
    {
        var response = await learner.PostAsJsonAsync($"/api/reviewcards/{cardId}/review", new { grade = ReviewGrade.Good, requestId });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<SubmitReviewResult>())!;
    }
}
