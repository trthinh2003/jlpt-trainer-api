using System.Net;
using System.Net.Http.Json;
using JlptTrainer.Application.Auth.Commands.Login;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace JlptTrainer.Api.IntegrationTests.Auth;

public sealed class SignInRateLimitTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>
{
    [Fact]
    public async Task Login_LimitsEachForwardedAddressBehindLoopbackProxy()
    {
        using var app = CreateApp(IPAddress.Loopback);
        using var client = app.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(client, "203.0.113.1"));
        Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(client, "203.0.113.1"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await LoginAsync(client, "203.0.113.1"));
        Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(client, "203.0.113.2"));
    }

    [Fact]
    public async Task Login_IgnoresForwardedAddressFromUntrustedPeer()
    {
        using var app = CreateApp(IPAddress.Parse("198.51.100.7"));
        using var client = app.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(client, "203.0.113.1"));
        Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(client, "203.0.113.2"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await LoginAsync(client, "203.0.113.3"));
    }

    private WebApplicationFactory<Program> CreateApp(IPAddress peer) => factory.WithWebHostBuilder(builder =>
    {
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
            new Dictionary<string, string?> { ["RateLimits:SignInPerMinute"] = "2" }));
        builder.ConfigureTestServices(services => services.AddSingleton<IStartupFilter>(new PeerAddressFilter(peer)));
    });

    private static async Task<HttpStatusCode> LoginAsync(HttpClient client, string forwardedFor)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new LoginCommand("missing@example.com", "Wrong1234"))
        };
        request.Headers.Add("X-Forwarded-For", forwardedFor);
        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }

    private sealed class PeerAddressFilter(IPAddress peer) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((HttpContext context, RequestDelegate run) =>
            {
                context.Connection.RemoteIpAddress = peer;
                return run(context);
            });
            next(app);
        };
    }
}
