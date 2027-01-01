using System.Net.Http.Json;
using JlptTrainer.Api.Auth;
using JlptTrainer.Application.Auth.Commands.Register;
using JlptTrainer.Domain.Enums;

namespace JlptTrainer.Api.IntegrationTests.Infrastructure;

public static class HttpClientAuthExtensions
{
    private const string CookieName = "jlpt_session";

    /// Cookie do HttpClient tự giữ như trình duyệt.
    public static async Task<AuthResult> AuthenticateAsync(this HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/auth/register",
            new RegisterCommand($"{Guid.NewGuid()}@example.com", "Test1234", "Integration Test User"));
        response.EnsureSuccessStatusCode();
        var session = await response.ReadSessionAsync();
        client.DefaultRequestHeaders.Add(SessionCookie.AccountHeader, session.UserId.ToString());
        return session;
    }

    public static async Task AuthenticateAsCatalogManagerAsync(this HttpClient client, CustomWebApplicationFactory factory)
    {
        var account = await client.AuthenticateAsync();
        await factory.SetUserRoleAsync(account.UserId, UserRole.CatalogManager);
    }

    /// Đổi qua lại giữa các phiên, dùng với client tạo bằng HandleCookies = false. Null là khách.
    public static void Authorize(this HttpClient client, AuthResult? session)
    {
        client.DefaultRequestHeaders.Remove("Cookie");
        client.DefaultRequestHeaders.Remove(SessionCookie.AccountHeader);
        if (session is null) return;
        client.DefaultRequestHeaders.Add("Cookie", $"{CookieName}={session.Token}");
        client.DefaultRequestHeaders.Add(SessionCookie.AccountHeader, session.UserId.ToString());
    }

    /// JSON không có token nên lấy lại từ Set-Cookie.
    public static async Task<AuthResult> ReadSessionAsync(this HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<AuthResult>())! with { Token = response.SessionToken() };

    public static string SessionToken(this HttpResponseMessage response) =>
        response.Headers.GetValues("Set-Cookie").Single().Split(';')[0][(CookieName.Length + 1)..];
}
