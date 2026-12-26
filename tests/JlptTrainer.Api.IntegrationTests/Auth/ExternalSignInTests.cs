using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using JlptTrainer.Api.Controllers;
using JlptTrainer.Application.Auth.Commands.ChangePassword;
using JlptTrainer.Application.Auth.Commands.Login;
using JlptTrainer.Application.Auth.Commands.Register;
using JlptTrainer.Application.Auth.Commands.ResetPassword;
using JlptTrainer.Application.Auth.ExternalSignIn;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Domain.Enums;
using JlptTrainer.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Profile = JlptTrainer.Api.IntegrationTests.Infrastructure.FakeIdentityServer.Profile;

namespace JlptTrainer.Api.IntegrationTests.Auth;

public sealed class ExternalSignInTests : IClassFixture<CustomWebApplicationFactory>, IDisposable
{
    private const string Password = "Initial123";
    private static readonly string Verifier = new('v', 43);

    private readonly FakeIdentityServer _server = new();
    private readonly CustomWebApplicationFactory _factory;
    private readonly WebApplicationFactory<Program> _app;
    private readonly HttpClient _client;

    public ExternalSignInTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
        _app = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["PasswordReset:FrontendOrigin"] = "https://learn.example.invalid",
                ["ExternalSignIn:Google:ClientId"] = "google-id",
                ["ExternalSignIn:Google:ClientSecret"] = "google-secret",
                ["ExternalSignIn:GitHub:ClientId"] = "github-id",
                ["ExternalSignIn:GitHub:ClientSecret"] = "github-secret"
            }));
            builder.ConfigureTestServices(services => services.ConfigureHttpClientDefaults(
                http => http.ConfigurePrimaryHttpMessageHandler(() => _server)));
        });
        _client = _app.CreateClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _app.Dispose();
    }

    [Fact]
    public async Task Options_ListOnlyConfiguredProviders()
    {
        using var plain = _factory.CreateClient();
        Assert.Empty((await plain.GetFromJsonAsync<ExternalSignInOption[]>("/api/auth/external"))!);
        var refused = await plain.PostAsJsonAsync("/api/auth/external/google", new { code = "x", codeVerifier = Verifier });
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);

        var options = (await _client.GetFromJsonAsync<ExternalSignInOption[]>("/api/auth/external"))!;
        Assert.Equal(["Google", "GitHub"], options.Select(option => option.Provider));
        var query = QueryHelpers.ParseQuery(new Uri(options[1].SignInUrl).Query);
        Assert.StartsWith("https://github.com/login/oauth/authorize?", options[1].SignInUrl);
        Assert.Equal("https://learn.example.invalid/login/github", query["redirect_uri"]);
        Assert.DoesNotContain(options, option => option.SignInUrl.Contains("secret"));
    }

    [Theory]
    [InlineData("google")]
    [InlineData("github")]
    public async Task FirstSignIn_CreatesAccount_AndLaterSignInsReturnToIt(string provider)
    {
        var profile = NewProfile();
        var first = await SignInAsync(provider, profile);
        Assert.Equal(profile.Email!.ToLowerInvariant(), first.Session!.Email);
        Assert.Equal("Người học", first.Session.DisplayName);

        var exchange = _server.Exchanges.Last();
        Assert.Equal(Verifier, exchange["code_verifier"]);
        Assert.Equal($"{provider}-secret", exchange["client_secret"]);
        Assert.Equal($"https://learn.example.invalid/login/{provider}", exchange["redirect_uri"]);

        // Email bên nhà cung cấp đổi thì vẫn vào đúng tài khoản cũ.
        var later = await SignInAsync(provider, profile with { Email = $"{Guid.NewGuid()}@example.com" });
        Assert.Equal(first.Session.UserId, later.Session!.UserId);

        Authorize(first.Session);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/api/reviewcards/due")).StatusCode);
    }

    [Fact]
    public async Task ExistingPasswordAccount_IsLinkedOnlyWithItsPassword()
    {
        var profile = NewProfile();
        var account = await RegisterAsync(profile.Email!);

        var pending = await SignInAsync("google", profile);
        Assert.Null(pending.Session);
        Assert.Equal(account.Email, pending.Link!.Email);

        var wrong = await LinkAsync(pending.Link.Ticket, "Wrong1234");
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await LinkAsync("ve-gia", Password)).StatusCode);
        Assert.Null((await SignInAsync("google", profile)).Session);

        var linked = await LinkAsync(pending.Link.Ticket, Password);
        Assert.Equal(account.UserId, (await linked.Content.ReadFromJsonAsync<AuthResult>())!.UserId);
        Assert.Equal(account.UserId, (await SignInAsync("google", profile)).Session!.UserId);

        // Mật khẩu cũ vẫn dùng được.
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(account.Email, Password)).StatusCode);

        // Một tài khoản Google khác có cùng email không chiếm được chỗ đã gắn.
        var other = await SignInAsync("google", profile with { Subject = NewProfile().Subject });
        Assert.Equal(HttpStatusCode.Conflict, (await LinkAsync(other.Link!.Ticket, Password)).StatusCode);
    }

    [Fact]
    public async Task AccountWithoutPassword_AcceptsSecondProviderWithSameVerifiedEmail()
    {
        var profile = NewProfile();
        var account = (await SignInAsync("google", profile)).Session!;
        Assert.Equal(account.UserId, (await SignInAsync("github", profile with { Subject = NewProfile().Subject })).Session!.UserId);

        Authorize(account);
        Assert.Equal(["Google", "GitHub"], (await MethodsAsync()).Providers);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync("/api/auth/external/google")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync("/api/auth/external/google")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _client.DeleteAsync("/api/auth/external/github")).StatusCode);
        Assert.Equal(["GitHub"], (await MethodsAsync()).Providers);
    }

    [Fact]
    public async Task AccountWithoutPassword_RejectsPasswordSignInUntilOneIsSetByEmail()
    {
        var profile = NewProfile();
        var account = (await SignInAsync("google", profile)).Session!;
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(account.Email, Password)).StatusCode);

        Authorize(account);
        Assert.False((await MethodsAsync()).HasPassword);
        var change = await _client.PostAsJsonAsync("/api/auth/change-password", new ChangePasswordCommand(Password, "Updated456"));
        Assert.Equal(HttpStatusCode.Conflict, change.StatusCode);

        _client.DefaultRequestHeaders.Authorization = null;
        await _client.PostAsJsonAsync("/api/auth/forgot-password", new ForgotPasswordRequest(account.Email));
        var token = await _app.Services.GetRequiredService<TestPasswordResetEmailSender>().ReceiveAsync(account.Email);
        (await _client.PostAsJsonAsync("/api/auth/reset-password", new ResetPasswordCommand(token, Password))).EnsureSuccessStatusCode();

        var login = await LoginAsync(account.Email, Password);
        Authorize((await login.Content.ReadFromJsonAsync<AuthResult>())!);
        Assert.True((await MethodsAsync()).HasPassword);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync("/api/auth/external/google")).StatusCode);
    }

    [Fact]
    public async Task SignedInAccount_ConnectsProviderWithAnotherEmail_AfterItsPassword()
    {
        var account = await RegisterAsync(NewProfile().Email!);
        var profile = NewProfile();
        Assert.Equal(HttpStatusCode.Unauthorized, (await ConnectAsync("github", profile)).StatusCode);

        Authorize(account);
        var offered = await ReadAsync(await ConnectAsync("github", profile));
        Assert.Null(offered.Session);
        Assert.Equal(account.Email, offered.Link!.Email);
        Assert.Empty((await MethodsAsync()).Providers);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LinkAsync(offered.Link.Ticket, "Wrong1234")).StatusCode);
        (await LinkAsync(offered.Link.Ticket, Password)).EnsureSuccessStatusCode();
        Assert.Equal(["GitHub"], (await MethodsAsync()).Providers);

        // Gắn lại đúng tài khoản cũ thì không hỏi thêm. Tài khoản GitHub thứ hai bị từ chối.
        Assert.Equal(account.UserId, (await ReadAsync(await ConnectAsync("github", profile))).Session!.UserId);
        Assert.Equal(HttpStatusCode.Conflict, (await ConnectAsync("github", NewProfile())).StatusCode);

        // Đăng nhập bằng GitHub vào đúng tài khoản dù khác email, người khác không gắn được GitHub này.
        Assert.Equal(account.UserId, (await SignInAsync("github", profile)).Session!.UserId);
        Authorize((await SignInAsync("google", NewProfile())).Session!);
        Assert.Equal(HttpStatusCode.Conflict, (await ConnectAsync("github", profile)).StatusCode);
        Assert.NotNull((await ReadAsync(await ConnectAsync("github", NewProfile()))).Session);
        Assert.Equal(["Google", "GitHub"], (await MethodsAsync()).Providers);
    }

    [Theory]
    [InlineData("google")]
    [InlineData("github")]
    public async Task UnusableIdentity_IsRefusedWithoutCreatingAccount(string provider)
    {
        var unverified = NewProfile() with { Verified = false };
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(provider, _server.Issue(unverified))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(provider, _server.Issue(NewProfile() with { Email = null }))).StatusCode);

        var code = _server.Issue(NewProfile());
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(provider, code)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(provider, code)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(provider, _server.Issue(NewProfile()), "ngan")).StatusCode);

        _server.Down = true;
        Assert.Equal(HttpStatusCode.BadGateway, (await SendAsync(provider, _server.Issue(NewProfile()))).StatusCode);

        using var scope = _app.Services.CreateScope();
        var email = unverified.Email!.ToLowerInvariant();
        Assert.False(await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Users.AnyAsync(user => user.Email == email));
    }

    [Fact]
    public async Task SimultaneousFirstSignIns_ShareOneAccount()
    {
        var profile = NewProfile();
        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => SignInAsync("google", profile)));
        Assert.Single(results.Select(result => result.Session!.UserId).Distinct());
    }

    [Fact]
    public async Task ConnectTicket_RequiresTheOriginalAccount()
    {
        var owner = await RegisterAsync(NewProfile().Email!);
        var other = await RegisterAsync(NewProfile().Email!);
        Authorize(owner);
        var ticket = (await ReadAsync(await ConnectAsync("github", NewProfile()))).Link!.Ticket;
        Authorize(other);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LinkAsync(ticket, Password)).StatusCode);
        Assert.Empty((await MethodsAsync()).Providers);
        _client.DefaultRequestHeaders.Authorization = null;
        Assert.Equal(HttpStatusCode.Unauthorized, (await LinkAsync(ticket, Password)).StatusCode);
        Authorize(owner);
        Assert.Empty((await MethodsAsync()).Providers);
        (await LinkAsync(ticket, Password)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task SignInTicket_StopsWorkingAfterUseOrUnlink()
    {
        var profile = NewProfile();
        var owner = await RegisterAsync(profile.Email!);
        var ticket = (await SignInAsync("google", profile)).Link!.Ticket;
        (await LinkAsync(ticket, Password)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.BadRequest, (await LinkAsync(ticket, Password)).StatusCode);
        Authorize(owner);
        (await _client.DeleteAsync("/api/auth/external/google")).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.BadRequest, (await LinkAsync(ticket, Password)).StatusCode);
        Assert.Empty((await MethodsAsync()).Providers);
    }

    [Fact]
    public async Task PasswordChange_InvalidatesPendingLinkAndExternalSession()
    {
        var profile = NewProfile();
        await RegisterAsync(profile.Email!);
        var first = (await SignInAsync("google", profile)).Link!;
        var login = await LinkAsync(first.Ticket, Password);
        Authorize((await login.Content.ReadFromJsonAsync<AuthResult>())!);
        var pending = (await SignInAsync("github", profile)).Link!;
        (await _client.PostAsJsonAsync("/api/auth/change-password", new ChangePasswordCommand(Password, "Updated456"))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/auth/sign-in-methods")).StatusCode);
        _client.DefaultRequestHeaders.Authorization = null;
        Assert.Equal(HttpStatusCode.BadRequest, (await LinkAsync(pending.Ticket, "Updated456")).StatusCode);
    }

    [Fact]
    public async Task SimultaneousUnlinks_KeepOneSignInMethod()
    {
        var owner = (await SignInAsync("google", NewProfile())).Session!;
        Authorize(owner);
        (await ConnectAsync("github", NewProfile())).EnsureSuccessStatusCode();
        var gate = new UnlinkGate();
        using var app = _app.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.ConfigureDbContext<ApplicationDbContext>(options => options.AddInterceptors(gate))));
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Authorization = _client.DefaultRequestHeaders.Authorization;
        var results = await Task.WhenAll(client.DeleteAsync("/api/auth/external/google"), client.DeleteAsync("/api/auth/external/github"));
        Assert.Single((await MethodsAsync()).Providers);
        Assert.Equal([HttpStatusCode.NoContent, HttpStatusCode.Conflict], results.Select(r => r.StatusCode).Order());
    }

    private sealed class UnlinkGate : SaveChangesInterceptor
    {
        private int _arrivals;
        private readonly TaskCompletionSource _both = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData data, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (data.Context!.ChangeTracker.Entries<Domain.Entities.ExternalLogin>().Any(entry => entry.State == EntityState.Deleted))
            {
                if (Interlocked.Increment(ref _arrivals) == 2) _both.TrySetResult();
                await _both.Task.WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);
            }
            return result;
        }
    }

    [Fact]
    public async Task LinkTicket_CannotBeEdited()
    {
        var tickets = _app.Services.GetRequiredService<IExternalLinkTickets>();
        var pending = new ExternalLinkTicket(new(SignInProvider.GitHub, "42", "a@example.com", "A"), Guid.NewGuid(), 1, 2, true);
        var ticket = tickets.Issue(pending);
        Assert.Equal(pending, tickets.Read(ticket));
        Assert.Null(tickets.Read(ticket[..^4] + "AAAA"));
        Assert.Null(tickets.Read(""));
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/auth/sign-in-methods")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.DeleteAsync("/api/auth/external/google")).StatusCode);
    }

    private static Profile NewProfile() =>
        new(Random.Shared.NextInt64(1, long.MaxValue).ToString(), $"Hoc-{Guid.NewGuid()}@Example.com");

    private Task<HttpResponseMessage> SendAsync(string provider, string code, string? verifier = null) =>
        _client.PostAsJsonAsync($"/api/auth/external/{provider}", new { code, codeVerifier = verifier ?? Verifier });

    private Task<HttpResponseMessage> ConnectAsync(string provider, Profile profile) =>
        _client.PostAsJsonAsync($"/api/auth/external/{provider}/connect", new { code = _server.Issue(profile), codeVerifier = Verifier });

    private async Task<ExternalSignInResult> SignInAsync(string provider, Profile profile) =>
        await ReadAsync(await SendAsync(provider, _server.Issue(profile)));

    private static async Task<ExternalSignInResult> ReadAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ExternalSignInResult>())!;
    }

    private Task<HttpResponseMessage> LinkAsync(string ticket, string password) =>
        _client.PostAsJsonAsync("/api/auth/external/link", new LinkExternalLoginCommand(ticket, password));

    private Task<HttpResponseMessage> LoginAsync(string email, string password) =>
        _client.PostAsJsonAsync("/api/auth/login", new LoginCommand(email, password));

    private async Task<AuthResult> RegisterAsync(string email)
    {
        var response = await _client.PostAsJsonAsync("/api/auth/register", new RegisterCommand(email, Password, "Có mật khẩu"));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AuthResult>())!;
    }

    private async Task<SignInMethodsResponse> MethodsAsync() =>
        (await _client.GetFromJsonAsync<SignInMethodsResponse>("/api/auth/sign-in-methods"))!;

    private void Authorize(AuthResult session) =>
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.Token);
}
