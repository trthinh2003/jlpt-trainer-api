using System.Net;
using System.Net.Http.Json;
using JlptTrainer.Application.TalkResults;

namespace JlptTrainer.Api.IntegrationTests.TalkResults;

public sealed class TalkResultsEndpointsTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>
{
    private const string Route = "/api/talk-results";

    private static Task<HttpResponseMessage> Send(HttpClient client, params TalkResult?[] results) =>
        client.PutAsJsonAsync(Route, new { results });

    private static async Task Save(HttpClient client, params TalkResult[] results) =>
        Assert.Equal(HttpStatusCode.NoContent, (await Send(client, results)).StatusCode);

    private static async Task<TalkResult[]> Load(HttpClient client) => (await client.GetFromJsonAsync<TalkResult[]>(Route))!;

    [Fact]
    public async Task Results_BelongToTheSignedInLearner()
    {
        using var learner = factory.CreateClient();
        using var other = factory.CreateClient();
        using var guest = factory.CreateClient();
        await learner.AuthenticateAsync();
        await other.AuthenticateAsync();

        Assert.Empty(await Load(learner));
        await Save(learner, new("postbox", 0), new("clerk", 2));
        await Save(other, new TalkResult("clerk", 1));

        Assert.Equal([new("clerk", 2), new("postbox", 0)], await Load(learner));
        Assert.Equal([new("clerk", 1)], await Load(other));
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.GetAsync(Route)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(guest, new TalkResult("clerk", 0))).StatusCode);
    }

    [Fact]
    public async Task TalksFinishedOnTwoDevices_KeepTheFewestSlips()
    {
        using var learner = factory.CreateClient();
        await learner.AuthenticateAsync();
        await Save(learner, new TalkResult("clerk", 2));
        await Save(learner, new("clerk", 3), new("granny", 1));
        Assert.Equal([new("clerk", 2), new("granny", 1)], await Load(learner));

        await Task.WhenAll(Enumerable.Range(0, 8).Select(i => i % 2 == 0
            ? Save(learner, new("clerk", i), new("officer", i))
            : Save(learner, new("officer", i), new("clerk", i))));
        Assert.Equal([new("clerk", 0), new("granny", 1), new("officer", 0)], await Load(learner));
    }

    [Fact]
    public async Task InvalidResults_AreRejectedWithoutSavingTheRest()
    {
        using var learner = factory.CreateClient();
        await learner.AuthenticateAsync();
        var valid = new TalkResult("clerk", 1);
        TalkResult?[][] rejected =
        [
            [],
            [valid, valid],
            [valid, null],
            [valid, new("", 0)],
            [valid, new("a b", 0)],
            [valid, new(new string('a', 41), 0)],
            [valid, new("granny", -1)],
            [valid, new("granny", 100)],
            [valid, .. Enumerable.Range(0, SaveTalkResultsValidator.MaxResults).Select(i => new TalkResult($"t{i}", 0))],
        ];

        foreach (var results in rejected)
            Assert.Equal(HttpStatusCode.BadRequest, (await Send(learner, results)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await learner.PutAsJsonAsync(Route, new { })).StatusCode);
        Assert.Empty(await Load(learner));
    }
}
