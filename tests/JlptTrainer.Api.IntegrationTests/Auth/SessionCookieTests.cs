using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using JlptTrainer.Api.Auth;
using JlptTrainer.Application.Auth.Commands.Register;
using JlptTrainer.Application.TalkResults;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Net.Http.Headers;

namespace JlptTrainer.Api.IntegrationTests.Auth;

public sealed class SessionCookieTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>
{
    private const string Private = "/api/talk-results";
    private static readonly SaveTalkResults Talk = new([new("clerk", 1)]);

    private static Task<HttpResponseMessage> RegisterAsync(HttpClient client) => client.PostAsJsonAsync(
        "/api/auth/register", new RegisterCommand($"{Guid.NewGuid()}@example.com", "Test1234", "Cookie Test"));

    private static async Task<HttpStatusCode> SaveAsync(HttpClient client) =>
        (await client.PutAsJsonAsync(Private, Talk)).StatusCode;

    [Theory]
    [InlineData("true", "__Host-jlpt_session")]
    [InlineData("false", "jlpt_session")]
    public async Task Token_LeavesOnlyInACookieThatScriptsCannotRead(string requireHttps, string name)
    {
        using var app = factory.WithWebHostBuilder(builder => builder.UseSetting("SessionCookie:RequireHttps", requireHttps));
        using var client = app.CreateClient(new() { HandleCookies = false });

        var response = await RegisterAsync(client);

        var cookie = SetCookieHeaderValue.Parse(response.Headers.GetValues("Set-Cookie").Single());
        Assert.Equal(name, cookie.Name.Value);
        Assert.True(cookie.HttpOnly);
        Assert.Equal(requireHttps == "true", cookie.Secure);
        Assert.Equal(Microsoft.Net.Http.Headers.SameSiteMode.Strict, cookie.SameSite);
        Assert.Equal("/", cookie.Path.Value);
        Assert.False(cookie.Domain.HasValue);
        Assert.Equal(TimeSpan.FromMinutes(60), cookie.MaxAge);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(cookie.Value.Value!, body);
        Assert.DoesNotContain("token", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task HttpsIsRequiredUnlessTurnedOff()
    {
        using var app = factory.WithWebHostBuilder(builder => builder.UseEnvironment("Staging"));
        using var client = app.CreateClient(new() { HandleCookies = false });
        Assert.StartsWith("__Host-", (await RegisterAsync(client)).Headers.GetValues("Set-Cookie").Single());
    }

    [Fact]
    public async Task Token_InAnAuthorizationHeaderIsIgnored()
    {
        using var client = factory.CreateClient(new() { HandleCookies = false });
        var session = await (await RegisterAsync(client)).ReadSessionAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.Token);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Private)).StatusCode);
    }

    [Fact]
    public async Task Requests_MustNameTheAccountOfTheCookie()
    {
        using var client = factory.CreateClient();
        await client.AuthenticateAsync();
        Assert.Equal(HttpStatusCode.NoContent, await SaveAsync(client));

        client.DefaultRequestHeaders.Remove(SessionCookie.AccountHeader);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(Private)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await SaveAsync(client));

        foreach (var sender in new[] { Guid.NewGuid().ToString(), "someone" })
        {
            client.DefaultRequestHeaders.Remove(SessionCookie.AccountHeader);
            client.DefaultRequestHeaders.Add(SessionCookie.AccountHeader, sender);
            Assert.Equal(HttpStatusCode.Unauthorized, await SaveAsync(client));
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Private)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/vocabs")).StatusCode);
        }
    }

    [Fact]
    public async Task Logout_RemovesTheCookie()
    {
        using var client = factory.CreateClient();
        await client.AuthenticateAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/auth/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Private)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("/api/auth/logout", null)).StatusCode);
    }

    [Fact]
    public async Task GuestsReadTheCatalogWithinALimit_LearnersAreNotCounted()
    {
        using var app = factory.WithWebHostBuilder(builder => builder.UseSetting("RateLimits:GuestCatalogPerMinute", "3"));
        using var guest = app.CreateClient();
        using var learner = app.CreateClient();
        await learner.AuthenticateAsync();

        foreach (var path in new[] { "vocabs", "kanjis", "grammarpoints" })
            Assert.Equal(HttpStatusCode.OK, (await guest.GetAsync($"/api/{path}")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await guest.GetAsync("/api/vocabs")).StatusCode);
        for (var i = 0; i < 5; i++) Assert.Equal(HttpStatusCode.OK, (await learner.GetAsync("/api/vocabs")).StatusCode);
    }
}
