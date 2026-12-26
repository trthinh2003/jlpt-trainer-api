using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using JlptTrainer.Application.Battles.Duels;
using JlptTrainer.Application.Dashboard.Queries.GetStudyHeatmap;
using JlptTrainer.Domain.Entities;
using JlptTrainer.Domain.Enums;
using JlptTrainer.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace JlptTrainer.Api.IntegrationTests.Battles;

public class DuelEndpointsTests(ClockWebApplicationFactory factory) : IClassFixture<ClockWebApplicationFactory>
{
    private const string Url = "/api/duels";
    private static async Task<DuelView> Send(HttpClient client, object body)
    {
        var response = await client.PostAsJsonAsync(Url, body);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<DuelView>())!;
    }

    [Fact]
    public async Task Friends_ReceivePrivateState_ReplayOnce_AndForfeitAfterGrace()
    {
        using var a = factory.CreateClient();
        using var b = factory.CreateClient();
        using var outsider = factory.CreateClient();
        const string negotiate = Url + "/live/negotiate?negotiateVersion=1";
        Assert.Equal(HttpStatusCode.Unauthorized, (await outsider.PostAsync(negotiate, null)).StatusCode);
        await a.AuthenticateAsync();
        await b.AuthenticateAsync();
        await outsider.AuthenticateAsync();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.Vocabs.AddRange(Enumerable.Range(1, 14).Select(i => new Vocab
            { Level = JlptLevel.N5, Word = $"word{i}", Reading = $"read{i}", Meaning = $"word{i}!" }));
        await db.SaveChangesAsync();

        var code = (await Send(a, new { action = "create", level = 5 })).Code;
        var join = new { action = "join", code };
        var sync = new { action = "sync", code };
        var ready = new { action = "ready", code };
        Assert.False((await Send(a, join)).OpponentJoined);
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.PostAsJsonAsync(Url, sync)).StatusCode);

        // Exercise the SignalR JSON handshake through TestServer using the same bearer as HTTP.
        var connection = await (await a.PostAsync(negotiate, null)).Content.ReadFromJsonAsync<JsonElement>();
        var live = Url + "/live?id=" + connection.GetProperty("connectionToken").GetString();
        Assert.Empty(await a.GetStringAsync(live));
        (await a.PostAsync(live, new StringContent("{\"protocol\":\"json\",\"version\":1}\u001e"))).EnsureSuccessStatusCode();
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        Assert.Contains("{}", await a.GetStringAsync(live, limit.Token));
        await Send(b, join);
        var message = await a.GetStringAsync(live, limit.Token);
        Assert.Contains("\"target\":\"State\"", message);
        Assert.Contains("\"opponentJoined\":true", message);
        await a.DeleteAsync(live);

        Assert.Equal(HttpStatusCode.Conflict, (await outsider.PostAsJsonAsync(Url, join)).StatusCode);
        await Send(a, ready);
        var countdown = await Send(b, ready);
        Assert.Equal("countdown", countdown.Phase);
        Assert.Null(countdown.Question);
        factory.Clock.Now += TimeSpan.FromSeconds(3);
        var q = (await Send(a, sync)).Question!;
        var peer = (await Send(b, sync)).Question!;
        Assert.Equal(q.Prompt, peer.Prompt);
        Assert.NotEqual(q.Id, peer.Id);
        var answer = new { action = "answer", code, questionId = q.Id,
            choiceId = Array.IndexOf(q.Choices, q.Prompt + "!"), requestId = Guid.NewGuid() };
        Assert.Equal(0, await GamesTodayAsync(a));
        var results = await Task.WhenAll(Send(a, answer), Send(a, answer));
        Assert.All(results, v => Assert.Equal(1, v.Turns));
        Assert.All(results, v => Assert.Null(v.Answers));
        factory.Clock.Now += TimeSpan.FromSeconds(9);
        Assert.Equal(90, (await Send(b, sync)).Health[0]);
        factory.Clock.Now += TimeSpan.FromSeconds(1);
        var won = await Send(b, sync);
        Assert.Equal("won", won.Phase);
        Assert.Empty(won.Answers!);
        var lost = await Send(a, sync);
        Assert.Equal("lost", lost.Phase);
        Assert.Equal(q.Prompt, Assert.Single(lost.Answers!).Prompt);

        // Người đã trả lời được tính một lượt chơi, gửi trùng không tính thêm.
        Assert.Equal(1, await GamesTodayAsync(a));
        Assert.Equal(0, await GamesTodayAsync(b));
    }

    private static async Task<long> GamesTodayAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<List<HeatmapEntryDto>>("/api/dashboard/heatmap?days=1"))!.Sum(day => day.GameCount);
}
