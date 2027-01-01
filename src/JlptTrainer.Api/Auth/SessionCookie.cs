using JlptTrainer.Infrastructure.Auth;
using Microsoft.Extensions.Options;

namespace JlptTrainer.Api.Auth;

/// Giữ JWT trong cookie mà JavaScript không đọc được.
public sealed class SessionCookie(IConfiguration configuration, IWebHostEnvironment environment, IOptions<JwtSettings> jwt)
{
    /// Tab gửi kèm tài khoản đang mở. Trang khác không đặt được header này nên không mượn được cookie (CSRF).
    public const string AccountHeader = "X-Account-Id";

    private readonly bool _requireHttps = configuration.GetValue("SessionCookie:RequireHttps", !environment.IsDevelopment());

    // Với tiền tố __Host-, trình duyệt từ chối cookie thiếu Secure hoặc do tên miền con đặt.
    public string Name => _requireHttps ? "__Host-jlpt_session" : "jlpt_session";

    public void Set(HttpResponse response, string token) =>
        response.Cookies.Append(Name, token, Options(TimeSpan.FromMinutes(jwt.Value.ExpiryMinutes)));

    public void Clear(HttpResponse response) => response.Cookies.Delete(Name, Options(null));

    private CookieOptions Options(TimeSpan? maxAge) => new()
    {
        HttpOnly = true,
        Secure = _requireHttps,
        SameSite = SameSiteMode.Strict,
        Path = "/",
        IsEssential = true,
        MaxAge = maxAge
    };
}
