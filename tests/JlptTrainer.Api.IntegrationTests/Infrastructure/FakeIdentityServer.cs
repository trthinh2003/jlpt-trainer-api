using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.WebUtilities;

namespace JlptTrainer.Api.IntegrationTests.Infrastructure;

/// Đóng vai Google và GitHub. Mỗi mã đăng nhập dùng được một lần, như máy chủ thật.
public sealed class FakeIdentityServer : HttpMessageHandler
{
    private readonly ConcurrentDictionary<string, Profile> _codes = new();
    private readonly ConcurrentDictionary<string, Profile> _tokens = new();

    public ConcurrentQueue<Dictionary<string, string>> Exchanges { get; } = new();
    public bool Down { get; set; }

    public sealed record Profile(string Subject, string? Email, bool Verified = true, string? Name = "Người học");

    public string Issue(Profile profile)
    {
        var code = Guid.NewGuid().ToString("N");
        _codes[code] = profile;
        return code;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (Down) return new(HttpStatusCode.ServiceUnavailable);
        var url = request.RequestUri!.GetLeftPart(UriPartial.Path);
        if (request.Method == HttpMethod.Post)
        {
            var form = QueryHelpers.ParseQuery(await request.Content!.ReadAsStringAsync(cancellationToken))
                .ToDictionary(field => field.Key, field => field.Value.ToString());
            Exchanges.Enqueue(form);
            var github = url == "https://github.com/login/oauth/access_token";
            Assert.True(github || url == "https://oauth2.googleapis.com/token");
            if (!_codes.TryRemove(form["code"], out var owner))
            {
                return github
                    ? Json(new { error = "bad_verification_code" })
                    : Json(new { error = "invalid_grant" }, HttpStatusCode.BadRequest);
            }

            var issued = Guid.NewGuid().ToString("N");
            _tokens[issued] = owner;
            return Json(new { access_token = issued, token_type = "bearer" });
        }

        var profile = _tokens[request.Headers.Authorization!.Parameter!];
        return url switch
        {
            "https://openidconnect.googleapis.com/v1/userinfo" =>
                Json(new { sub = profile.Subject, email = profile.Email, email_verified = profile.Verified, name = profile.Name }),
            "https://api.github.com/user" when request.Headers.UserAgent.Count > 0 =>
                Json(new { id = long.Parse(profile.Subject), login = "learner", name = profile.Name, email = "khong-dung@example.com" }),
            "https://api.github.com/user/emails" => Json(new[]
            {
                new { email = (string?)"phu@example.com", primary = false, verified = true },
                new { email = profile.Email, primary = true, verified = profile.Verified }
            }),
            _ => new(HttpStatusCode.NotFound)
        };
    }

    private static HttpResponseMessage Json<T>(T body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = JsonContent.Create(body) };
}
