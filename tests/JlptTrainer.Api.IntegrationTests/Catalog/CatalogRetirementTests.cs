using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using JlptTrainer.Application.ReviewCards.Commands.AddToReview;
using JlptTrainer.Application.ReviewCards.Queries.GetDueCards;
using JlptTrainer.Application.ReviewCards.Queries.ListStudyCards;
using JlptTrainer.Domain.Enums;

namespace JlptTrainer.Api.IntegrationTests.Catalog;

public sealed class CatalogRetirementTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>
{
    [Theory]
    [InlineData(CardType.Vocab, "vocabs", "辞書")]
    [InlineData(CardType.Kanji, "kanjis", "辞")]
    [InlineData(CardType.Grammar, "grammarpoints", "〜やめる")]
    public async Task DeletingAnItemInUse_HidesItFromTheCatalogAndKeepsExistingCards(CardType type, string path, string title)
    {
        using var manager = factory.CreateClient();
        using var learner = factory.CreateClient();
        using var newcomer = factory.CreateClient();
        await manager.AuthenticateAsCatalogManagerAsync(factory);
        await learner.AuthenticateAsync();
        await newcomer.AuthenticateAsync();
        var id = await CreateAsync(manager, type, path, title);
        var item = $"/api/{path}/{id}";
        var card = await AddAsync(learner, type, id);

        Assert.Equal(HttpStatusCode.NoContent, (await manager.DeleteAsync(item)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await manager.DeleteAsync(item)).StatusCode);

        Assert.Empty(await ListIdsAsync(manager, path, title));
        Assert.Equal(HttpStatusCode.NotFound,
            (await newcomer.PostAsJsonAsync("/api/reviewcards", new AddToReviewCommand(type, id))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await manager.PutAsJsonAsync($"{item}/content", new { meaning = "nghĩa mới", onYomi = "", kunYomi = "" })).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await learner.GetAsync(item)).StatusCode);
        var due = (await learner.GetFromJsonAsync<List<DueCardDto>>("/api/reviewcards/due?level=2"))!;
        Assert.Equal(card, Assert.Single(due).ReviewCardId);
        var deck = (await learner.GetFromJsonAsync<StudyCardPage>("/api/reviewcards"))!;
        Assert.Equal(title, Assert.Single(deck.Items).Prompt);
        using var review = await learner.PostAsJsonAsync($"/api/reviewcards/{card}/review", new { grade = ReviewGrade.Good });
        Assert.Equal(HttpStatusCode.OK, review.StatusCode);

        var replacement = await CreateAsync(manager, type, path, title);
        Assert.NotEqual(id, replacement);
        Assert.Equal([replacement], await ListIdsAsync(manager, path, title));
        Assert.Equal(HttpStatusCode.NoContent, (await manager.DeleteAsync($"/api/{path}/{replacement}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await manager.GetAsync($"/api/{path}/{replacement}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await learner.GetAsync(item)).StatusCode);
    }

    [Fact]
    public async Task RetiredItems_AreNotRecommended()
    {
        using var manager = factory.CreateClient();
        using var learner = factory.CreateClient();
        await manager.AuthenticateAsCatalogManagerAsync(factory);
        await learner.AuthenticateAsync();
        var retired = await CreateAsync(manager, CardType.Vocab, "vocabs", "推薦", level: 3);
        var active = await CreateAsync(manager, CardType.Vocab, "vocabs", "推奨", level: 3);
        await AddAsync(manager, CardType.Vocab, retired);
        Assert.Equal(HttpStatusCode.NoContent, (await manager.DeleteAsync($"/api/vocabs/{retired}")).StatusCode);

        using var response = await learner.PostAsJsonAsync("/api/dashboard/study-recommendations",
            new { cardType = CardType.Vocab, level = 3 });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains(active.ToString(), body);
        Assert.DoesNotContain(retired.ToString(), body);
    }

    private static async Task<Guid> CreateAsync(HttpClient manager, CardType type, string path, string title, int level = 2)
    {
        object body = type switch
        {
            CardType.Vocab => new { word = title, reading = "よみ", meaning = "nghĩa", level },
            CardType.Kanji => new { character = title, onYomi = "ジ", kunYomi = "", meaning = "nghĩa", strokeCount = 13, level },
            _ => new { pattern = title, meaning = "nghĩa", level }
        };
        using var response = await manager.PostAsJsonAsync($"/api/{path}", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<Guid>();
    }

    private static async Task<Guid> AddAsync(HttpClient client, CardType type, Guid id)
    {
        using var response = await client.PostAsJsonAsync("/api/reviewcards", new AddToReviewCommand(type, id));
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<Guid>();
    }

    private static async Task<Guid[]> ListIdsAsync(HttpClient client, string path, string title)
    {
        var page = await client.GetFromJsonAsync<JsonElement>($"/api/{path}?search={Uri.EscapeDataString(title)}");
        return page.GetProperty("items").EnumerateArray().Select(entry => entry.GetProperty("id").GetGuid()).ToArray();
    }
}
