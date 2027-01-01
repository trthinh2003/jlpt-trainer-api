using System.Net;
using System.Net.Http.Json;
using JlptTrainer.Application.Battles;
using JlptTrainer.Domain.Entities;
using JlptTrainer.Domain.Enums;
using JlptTrainer.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;

namespace JlptTrainer.Api.IntegrationTests.Battles;

public sealed class BattleEndpointsTests(ClockWebApplicationFactory factory) : IClassFixture<ClockWebApplicationFactory>
{
    [Fact]
    public async Task DueBattle_UsesOwnOverdueCardsOnly_AndDoesNotGradeThem()
    {
        var now = new DateTimeOffset(2026, 12, 20, 0, 0, 0, TimeSpan.Zero);
        factory.Clock.Now = now;
        using var client = factory.CreateClient();
        using var other = factory.CreateClient();
        var owner = await client.AuthenticateAsync();
        var peer = await other.AuthenticateAsync();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var words = Enumerable.Range(1, 6).Select(i => new Vocab
            { Level = JlptLevel.N4, Word = $"復習{i}", Reading = $"ふくしゅう{i}", Meaning = $"nghĩa{i}" }).ToArray();
        db.Vocabs.AddRange(words);
        await db.SaveChangesAsync();
        var body = new { level = 4, dueOnly = true };
        const string url = "/api/battles";
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await client.PostAsJsonAsync(url, body)).StatusCode);
        ReviewCard Card(Guid userId, int i, int offset) =>
            new(userId, CardType.Vocab, words[i].Id, new(2.5, 3, 2, now.AddSeconds(offset)));
        db.ReviewCards.AddRange(Card(owner.UserId, 0, 0), Card(owner.UserId, 1, -30),
            Card(owner.UserId, 2, 1), Card(peer.UserId, 3, -60));
        await db.SaveChangesAsync();
        var response = await client.PostAsJsonAsync(url, body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var battle = (await response.Content.ReadFromJsonAsync<BattleDto>())!;
        Assert.True(battle.DueOnly);
        foreach (var i in new[] { 1, 0 })
        {
            var q = battle.Question!;
            Assert.Equal(words[i].Word, q.Prompt);
            var wrong = Array.FindIndex(q.Choices, c => c != words[i].Meaning);
            var turn = await client.PostAsJsonAsync($"{url}/{battle.Id}/answers",
                new { questionId = q.Id, choiceId = wrong, requestId = Guid.NewGuid() });
            battle = (await turn.Content.ReadFromJsonAsync<BattleDto>())!;
            Assert.Equal(words[i].Id, battle.Answers[^1].ReviewVocabId);
        }
        Assert.Equal("completed", battle.Phase);
        Assert.Null(battle.Question);
        factory.Clock.Now = now.AddHours(1);
        Assert.Equal("completed", (await client.GetFromJsonAsync<BattleDto>($"{url}/{battle.Id}"))!.Phase);
        var ids = battle.Answers.Select(a => a.ReviewVocabId).ToArray();
        var batch = await client.PostAsJsonAsync("/api/reviewcards/batch", new { cardType = CardType.Vocab, referenceIds = ids });
        batch.EnsureSuccessStatusCode();
        var result = await batch.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        Assert.Equal(2, result.GetProperty("alreadyAddedIds").GetArrayLength());
        var cards = await db.ReviewCards.AsNoTracking().Where(c => c.UserId == owner.UserId).ToListAsync();
        Assert.Equal(3, cards.Count);
        Assert.All(cards, c => Assert.Equal(2, c.Repetitions));
        Assert.Equal(now, cards.Single(c => c.ReferenceId == words[0].Id).NextReviewDate);
        Assert.False(await db.ReviewEvents.AnyAsync(e => e.UserId == owner.UserId));
    }

    [Fact]
    public async Task Battle_ProtectsDeckAndOwner_SerializesConcurrentTurns_AndPreservesHistory()
    {
        factory.Clock.Now = DateTimeOffset.UtcNow;
        using var client = factory.CreateClient();
        using var other = factory.CreateClient();
        const string url = "/api/battles";
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(url)).StatusCode);
        await client.AuthenticateAsync();
        await other.AuthenticateAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(url, new { level = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await client.PostAsJsonAsync(url, new { level = 5 })).StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var words = Enumerable.Range(1, 14).Select(i => new Vocab
            { Level = JlptLevel.N5, Word = $"語{i}", Reading = $"ご{i}", Meaning = $"nghĩa{i}" }).ToArray();
        db.Vocabs.AddRange(words);
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(url, new { level = 5, limitSeconds = 5 })).StatusCode);
        async Task<BattleDto> Start(object? request = null)
        {
            using var response = await client.PostAsJsonAsync(url, request ?? new { level = 5 });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            Assert.DoesNotContain("correct", await response.Content.ReadAsStringAsync());
            return (await response.Content.ReadFromJsonAsync<BattleDto>())!;
        }
        var battle = await Start();
        var timed = await Start();
        var race = await Start();
        var endless = await Start(new { level = 5, limitSeconds = (int?)null });
        Assert.Equal((60, (int?)null), (timed.LimitSeconds, endless.LimitSeconds));
        var competing = await Task.WhenAll(Enumerable.Range(0, 2).Select(index =>
            client.PostAsJsonAsync($"{url}/{race.Id}/answers",
                new { questionId = race.Question!.Id, choiceId = index, requestId = Guid.NewGuid() })));
        Assert.Single(competing, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(competing, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Single((await client.GetFromJsonAsync<BattleDto>($"{url}/{race.Id}"))!.Answers);
        db.Vocabs.RemoveRange(words);
        await db.SaveChangesAsync();
        var path = $"{url}/{battle.Id}";
        var turns = path + "/answers";
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(path)).StatusCode);
        Assert.Empty((await other.GetFromJsonAsync<BattleSummary[]>(url))!);
        for (var i = 1; i <= 8; i++)
        {
            var q = battle.Question!;
            Assert.Equal(4, q.Choices.Distinct().Count());
            var index = Array.IndexOf(q.Choices, "nghĩa" + q.Prompt[1..]);
            var payload = new { questionId = q.Id, choiceId = index, requestId = Guid.NewGuid() };
            if (i == 1)
            {
                Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync(turns, payload)).StatusCode);
                Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(turns, payload with { choiceId = 4 })).StatusCode);
            }
            var responses = await Task.WhenAll(client.PostAsJsonAsync(turns, payload), client.PostAsJsonAsync(turns, payload));
            Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
            battle = (await responses[0].Content.ReadFromJsonAsync<BattleDto>())!;
            Assert.Equal(i, battle.Answers.Length);
            Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(turns, payload with { requestId = Guid.NewGuid() })).StatusCode);
        }
        Assert.Equal("won", battle.Phase);
        Assert.Null(battle.Question);
        Assert.Equal(0, battle.Health[1]);
        factory.Clock.Now = factory.Clock.Now.AddMinutes(1);
        var late = await client.PostAsJsonAsync($"{url}/{timed.Id}/answers",
            new { questionId = timed.Question!.Id, choiceId = 0, requestId = Guid.NewGuid() });
        var expired = (await late.Content.ReadFromJsonAsync<BattleDto>())!;
        Assert.Equal("timeout", expired.Phase);
        Assert.Empty(expired.Answers);
        using var history = await client.GetAsync(url);
        Assert.DoesNotContain("answers", await history.Content.ReadAsStringAsync());
        var rows = (await history.Content.ReadFromJsonAsync<BattleSummary[]>())!;
        Assert.Equal(new[] { endless.Id, race.Id, timed.Id, battle.Id }.Order(), rows.Select(row => row.Id).Order());
        Assert.Equal(new[] { "won", "timeout", "playing" },
            new[] { battle, timed, endless }.Select(shown => rows.Single(row => row.Id == shown.Id).Phase));
        endless = (await client.GetFromJsonAsync<BattleDto>($"{url}/{endless.Id}"))!;
        Assert.Equal(("playing", (int?)null, (int?)null), (endless.Phase, endless.LimitSeconds, endless.RemainingMs));
        Assert.Equal("won", (await client.GetFromJsonAsync<BattleDto>(path))!.Phase);
    }
}
