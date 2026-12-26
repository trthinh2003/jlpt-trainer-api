using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Mail;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation;
using FluentValidation.Results;
using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Domain.Enums;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JlptTrainer.Infrastructure.Auth;

internal sealed class ExternalIdentityProvider(
    HttpClient http,
    IOptions<ExternalSignInSettings> options,
    IOptions<PasswordResetSettings> web,
    ILogger<ExternalIdentityProvider> logger) : IExternalIdentityProvider
{
    private readonly ExternalSignInSettings _settings = options.Value;

    public IReadOnlyDictionary<SignInProvider, string> SignInUrls => Enum.GetValues<SignInProvider>()
        .Where(provider => _settings.For(provider).Enabled)
        .ToDictionary(provider => provider, SignInUrl);

    public async Task<ExternalIdentity> IdentifyAsync(
        SignInProvider provider, string code, string codeVerifier, CancellationToken cancellationToken)
    {
        if (!_settings.For(provider).Enabled) throw Refused($"Chưa bật đăng nhập bằng {provider}.");

        try
        {
            var token = await ExchangeAsync(provider, code, codeVerifier, cancellationToken);
            return provider == SignInProvider.Google
                ? await GoogleAsync(token, cancellationToken)
                : await GitHubAsync(token, cancellationToken);
        }
        catch (Exception error) when (error is HttpRequestException or JsonException ||
            error is TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("{Provider} sign-in failed ({ErrorType}).", provider, error.GetType().Name);
            throw new ExternalServiceException(provider.ToString(), "Vui lòng thử lại sau.");
        }
    }

    private string SignInUrl(SignInProvider provider)
    {
        var query = new Dictionary<string, string?>
        {
            ["client_id"] = _settings.For(provider).ClientId,
            ["redirect_uri"] = RedirectUri(provider),
            ["response_type"] = "code",
            ["prompt"] = "select_account",
            ["scope"] = provider == SignInProvider.Google ? "openid email profile" : "read:user user:email"
        };
        return QueryHelpers.AddQueryString(provider == SignInProvider.Google
            ? "https://accounts.google.com/o/oauth2/v2/auth"
            : "https://github.com/login/oauth/authorize", query);
    }

    private string RedirectUri(SignInProvider provider) =>
        new Uri(new Uri(web.Value.FrontendOrigin), $"/login/{provider.ToString().ToLowerInvariant()}").AbsoluteUri;

    private async Task<string> ExchangeAsync(
        SignInProvider provider, string code, string codeVerifier, CancellationToken cancellationToken)
    {
        var client = _settings.For(provider);
        using var request = new HttpRequestMessage(HttpMethod.Post, provider == SignInProvider.Google
            ? "https://oauth2.googleapis.com/token"
            : "https://github.com/login/oauth/access_token")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code",
                ["client_id"] = client.ClientId,
                ["client_secret"] = client.ClientSecret,
                ["redirect_uri"] = RedirectUri(provider),
                ["code"] = code,
                ["code_verifier"] = codeVerifier
            })
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        using var response = await http.SendAsync(request, cancellationToken);
        if ((int)response.StatusCode >= 500) response.EnsureSuccessStatusCode();

        // GitHub trả lỗi kèm mã 200.
        var body = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken);
        if (body?.AccessToken is { Length: > 0 } token) return token;

        // Mã hết hạn hoặc đã dùng là chuyện thường. Các lỗi khác thường do cấu hình sai.
        if (body?.Error is "invalid_grant" or "bad_verification_code")
            throw Refused($"Phiên đăng nhập {provider} không còn hiệu lực. Hãy thử lại.");
        logger.LogError("{Provider} rejected the sign-in configuration ({Error}).", provider, body?.Error);
        throw new ExternalServiceException(provider.ToString(), "Máy chủ chưa cấu hình đúng cách đăng nhập này.");
    }

    private async Task<ExternalIdentity> GoogleAsync(string token, CancellationToken cancellationToken)
    {
        var profile = await GetAsync<GoogleProfile>("https://openidconnect.googleapis.com/v1/userinfo", token, cancellationToken);
        return Verified(SignInProvider.Google, profile.Subject, profile.EmailVerified ? profile.Email : null, profile.Name);
    }

    private async Task<ExternalIdentity> GitHubAsync(string token, CancellationToken cancellationToken)
    {
        var profile = await GetAsync<GitHubProfile>("https://api.github.com/user", token, cancellationToken);
        // Email trên trang cá nhân có thể trống, nên đọc danh sách đã xác minh.
        var emails = await GetAsync<GitHubEmail[]>("https://api.github.com/user/emails", token, cancellationToken);
        var email = Array.Find(emails, email => email is { Primary: true, Verified: true })?.Email;
        return Verified(SignInProvider.GitHub, profile.Id?.ToString(), email, profile.Name ?? profile.Login);
    }

    private async Task<T> GetAsync<T>(string url, string token, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.UserAgent.ParseAdd("JlptTrainer");
        using var response = await http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(cancellationToken) ?? throw new JsonException();
    }

    private static ExternalIdentity Verified(SignInProvider provider, string? subject, string? email, string? name)
    {
        if (string.IsNullOrEmpty(subject)) throw new JsonException();
        email = email?.Trim().ToLowerInvariant();
        if (email is not { Length: > 0 and <= 255 } || !MailAddress.TryCreate(email, out _))
            throw Refused($"Tài khoản {provider} này chưa có email đã xác minh.");

        name = string.IsNullOrWhiteSpace(name) ? email[..email.IndexOf('@')] : name.Trim();
        return new(provider, subject, email, name.Length > 100 ? name[..100].TrimEnd() : name);
    }

    private static ValidationException Refused(string message) => new([new ValidationFailure("Code", message)]);

    private sealed record TokenResponse(
        [property: JsonPropertyName("access_token")] string? AccessToken, string? Error);
    private sealed record GoogleProfile(
        [property: JsonPropertyName("sub")] string? Subject, string? Email,
        [property: JsonPropertyName("email_verified")] bool EmailVerified, string? Name);
    private sealed record GitHubProfile(long? Id, string? Login, string? Name);
    private sealed record GitHubEmail(string Email, bool Primary, bool Verified);
}
