using System.Net;
using System.Net.Http.Json;
using JlptTrainer.Application.Dashboard.Commands.OfferStudyRecommendations;
using JlptTrainer.Application.ReviewCards.Commands.AddToReview;
using JlptTrainer.Domain.Entities;
using JlptTrainer.Domain.Enums;
using JlptTrainer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace JlptTrainer.Api.IntegrationTests.Dashboard;

public sealed class StudyRecommendationEndpointsTests(ClockWebApplicationFactory factory)
    : IClassFixture<ClockWebApplicationFactory>
{
    private const string Path = "/api/dashboard/study-recommendations";

    [Fact]
    public async Task Recommendations_RequireAuthenticationAndAValidDestination()
    {
        using var client = factory.CreateClient();
        using var anonymous = await client.PostAsJsonAsync(Path, new { cardType = CardType.Vocab, level = JlptLevel.N5 });
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        await client.AuthenticateAsync();
        foreach (var invalid in new object[]
        {
            new { cardType = 30, level = JlptLevel.N5 },
            new { cardType = CardType.Vocab, level = JlptLevel.N2 },
            new { level = JlptLevel.N5 },
            new { cardType = CardType.Vocab }
        })
        {
            using var response = await client.PostAsJsonAsync(Path, invalid);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
    }

    [Fact]
    public async Task Recommendations_LimitResultsPerLearnerAndRecordEachItemOnce()
    {
        using var client = factory.CreateClient();
        using var other = factory.CreateClient();
        var learner = await client.AuthenticateAsync();
        await other.AuthenticateAsync();
        var firstOffer = new DateTimeOffset(2026, 11, 29, 2, 0, 0, TimeSpan.Zero);
        factory.Clock.Now = firstOffer;

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var vocabs = new[] { "あ", "い", "う", "え", "お" }.Select(word => Word(word, JlptLevel.N5)).ToArray();
        db.Vocabs.AddRange(vocabs);
        var otherLevel = Word("か", JlptLevel.N4);
        db.Vocabs.Add(otherLevel);
        await db.SaveChangesAsync();

        await SaveAsync(client, CardType.Vocab, vocabs[0].Id);
        await SaveAsync(other, CardType.Vocab, vocabs[1].Id);
        var responses = await Task.WhenAll(
            OfferAsync(client, CardType.Vocab, JlptLevel.N5),
            OfferAsync(client, CardType.Vocab, JlptLevel.N5));
        var offered = responses[0];
        Assert.Equal(3, offered.Length);
        Assert.Equal(offered, responses[1]);
        Assert.DoesNotContain(offered, item => item.Id == vocabs[0].Id || item.Id == otherLevel.Id);
        Assert.Contains(offered, item => item.Id == vocabs[1].Id && item.Reading == "い" && item.Meaning == "nghĩa");

        var otherOffers = await OfferAsync(other, CardType.Vocab, JlptLevel.N5);
        Assert.Contains(otherOffers, item => item.Id == vocabs[0].Id);
        Assert.DoesNotContain(otherOffers, item => item.Id == vocabs[1].Id);

        factory.Clock.Now = firstOffer.AddDays(1);
        Assert.Equal(offered, await OfferAsync(client, CardType.Vocab, JlptLevel.N5));
        var savedId = offered[0].Id;
        await SaveAsync(client, CardType.Vocab, savedId);
        var remaining = await OfferAsync(client, CardType.Vocab, JlptLevel.N5);
        Assert.Equal(3, remaining.Length);
        Assert.DoesNotContain(remaining, item => item.Id == savedId);

        var storedOfferTimes = await db.Database.SqlQuery<DateTimeOffset>($"""
            SELECT first_offered_at AS "Value" FROM study_recommendation_offers
            WHERE user_id = {learner.UserId} AND card_type = {(int)CardType.Vocab}
            ORDER BY first_offered_at
            """).ToListAsync();
        Assert.Equal(new[] { firstOffer, firstOffer, firstOffer, factory.Clock.Now }, storedOfferTimes);
    }

    [Fact]
    public async Task Recommendations_UseTheRequestedCatalogAndLevel()
    {
        using var client = factory.CreateClient();
        await client.AuthenticateAsync();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var easy = new Kanji { Character = "山", Meaning = "núi", StrokeCount = 3, Level = JlptLevel.N4 };
        var harder = new Kanji { Character = "焼", Meaning = "nướng", StrokeCount = 12, Level = JlptLevel.N4 };
        var grammar = new GrammarPoint { Pattern = "〜ように", Meaning = "để", Level = JlptLevel.N3 };
        db.Kanjis.AddRange(harder, easy);
        db.GrammarPoints.Add(grammar);
        await db.SaveChangesAsync();

        var kanji = await OfferAsync(client, CardType.Kanji, JlptLevel.N4);
        Assert.Equal(new[] { easy.Id, harder.Id }, kanji.Select(item => item.Id));
        Assert.Empty(await OfferAsync(client, CardType.Kanji, JlptLevel.N3));
        Assert.Equal(new StudyRecommendationDto(grammar.Id, grammar.Pattern, null, grammar.Meaning),
            Assert.Single(await OfferAsync(client, CardType.Grammar, JlptLevel.N3)));
    }

    private static Vocab Word(string word, JlptLevel level) =>
        new() { Word = word, Reading = word, Meaning = "nghĩa", Level = level };

    private static async Task<StudyRecommendationDto[]> OfferAsync(HttpClient client, CardType cardType, JlptLevel level)
    {
        using var response = await client.PostAsJsonAsync(Path, new { cardType, level });
        response.EnsureSuccessStatusCode();
        Assert.True(response.Headers.CacheControl?.NoStore);
        return (await response.Content.ReadFromJsonAsync<StudyRecommendationDto[]>())!;
    }

    private static async Task SaveAsync(HttpClient client, CardType cardType, Guid referenceId)
    {
        using var response = await client.PostAsJsonAsync("/api/reviewcards", new AddToReviewCommand(cardType, referenceId));
        response.EnsureSuccessStatusCode();
    }
}
