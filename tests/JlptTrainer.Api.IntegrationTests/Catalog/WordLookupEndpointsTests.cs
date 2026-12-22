using System.Net;
using System.Net.Http.Json;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Application.Vocabs.Queries.LookupWord;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace JlptTrainer.Api.IntegrationTests.Catalog;

public sealed class WordLookupEndpointsTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>
{
    private const string Path = "/api/vocabs/lookup?keyword=neko";

    [Fact]
    public async Task Lookup_HidesUpstreamFailureDetails()
    {
        using var broken = CreateApp(() => throw new HttpRequestException("proxy.internal:3128 refused"));
        using var unreadable = CreateApp(() => new HttpResponseMessage { Content = new StringContent("<html>maintenance</html>") });
        foreach (var app in new[] { broken, unreadable })
        {
            using var client = app.CreateClient();
            await client.AuthenticateAsync();
            using var response = await client.GetAsync(Path);
            Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<ErrorBody>();
            Assert.Equal("Không thể kết nối tới Jisho: Vui lòng thử lại sau.", body!.Error);
        }
    }

    [Fact]
    public async Task Lookup_LimitsEachAccount()
    {
        const string json = """{"data":[{"is_common":true,"japanese":[{"word":"猫","reading":"ねこ"}],"senses":[{"english_definitions":["cat"]}]}]}""";
        using var app = CreateApp(() => new HttpResponseMessage { Content = new StringContent(json) });
        using var client = app.CreateClient();
        using var other = app.CreateClient();
        await client.AuthenticateAsync();
        await other.AuthenticateAsync();

        var word = Assert.Single((await client.GetFromJsonAsync<List<LookupWordResultDto>>(Path))!);
        Assert.Equal(("猫", "ねこ"), (word.Word, word.Reading));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(Path)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.GetAsync(Path)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await other.GetAsync(Path)).StatusCode);
    }

    private WebApplicationFactory<Program> CreateApp(Func<HttpResponseMessage> reply) => factory.WithWebHostBuilder(builder =>
    {
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
            new Dictionary<string, string?> { ["RateLimits:WordLookupPerMinute"] = "2" }));
        builder.ConfigureTestServices(services => services.AddHttpClient(nameof(IWordLookupService))
            .ConfigurePrimaryHttpMessageHandler(() => new FakeJisho(reply)));
    });

    private sealed class FakeJisho(Func<HttpResponseMessage> reply) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(reply());
    }

    private sealed record ErrorBody(string Error);
}
