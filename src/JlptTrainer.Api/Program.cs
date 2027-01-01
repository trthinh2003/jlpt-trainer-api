using System.Net;
using System.Text;
using System.Threading.RateLimiting;
using System.Security.Claims;
using JlptTrainer.Api.Controllers;
using JlptTrainer.Application.Battles.Duels;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.HttpOverrides;
using JlptTrainer.Api.Auth;
using JlptTrainer.Api.Health;
using JlptTrainer.Api.Middleware;
using JlptTrainer.Api.Swagger;
using JlptTrainer.Application;
using JlptTrainer.Infrastructure;
using JlptTrainer.Infrastructure.Auth;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddSingleton<DuelRooms>();
builder.Services.AddSignalR();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SupportNonNullableReferenceTypes();
    options.UseAllOfToExtendReferenceSchemas();
    options.SchemaFilter<SchemaDetailsFilter>();
    options.DocumentFilter<RequiredPropertiesFilter>();

    options.AddSecurityDefinition("Account", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Name = SessionCookie.AccountHeader,
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.ApiKey,
        In = Microsoft.OpenApi.Models.ParameterLocation.Header,
        Description = "Gọi POST /api/auth/login trước để nhận cookie, rồi dán userId trong kết quả vào đây."
    });

    options.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
    {
        {
            new Microsoft.OpenApi.Models.OpenApiSecurityScheme
            {
                Reference = new Microsoft.OpenApi.Models.OpenApiReference
                {
                    Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                    Id = "Account"
                }
            },
            Array.Empty<string>()
        }
    });
});

builder.Services.AddApplication();
builder.Services.AddInfrastructure();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer();

builder.Services.AddSingleton<SessionCookie>();
builder.Services.AddScoped<CredentialVersionJwtEvents>();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtSettings>>((options, jwtOptions) =>
    {
        var jwtSettings = jwtOptions.Value;
        options.EventsType = typeof(CredentialVersionJwtEvents);
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidAudience = jwtSettings.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.Secret)),
            ClockSkew = TimeSpan.Zero
        };
    });

builder.Services.AddAuthorization(options => options.AddPolicy(CatalogAuthorization.ManagePolicy,
    policy => policy.RequireAuthenticatedUser().RequireClaim(CatalogAuthorization.ManageClaim, "true")));
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("duels", context => RateLimitPartition.GetTokenBucketLimiter(
        context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous",
        _ => new TokenBucketRateLimiterOptions
        {
            TokenLimit = 12, TokensPerPeriod = 6, ReplenishmentPeriod = TimeSpan.FromSeconds(1),
            AutoReplenishment = true
        }));
    options.AddPolicy("sign-in", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = context.RequestServices.GetRequiredService<IConfiguration>()
                .GetValue("RateLimits:SignInPerMinute", 20),
            Window = TimeSpan.FromMinutes(1)
        }));
    options.AddPolicy("word-lookup", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = context.RequestServices.GetRequiredService<IConfiguration>()
                .GetValue("RateLimits:WordLookupPerMinute", 30),
            Window = TimeSpan.FromMinutes(1)
        }));
    // Khách xem kho không cần tài khoản nên giới hạn theo IP.
    options.AddPolicy("catalog", context => context.User.Identity?.IsAuthenticated == true
        ? RateLimitPartition.GetNoLimiter("account")
        : RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = context.RequestServices.GetRequiredService<IConfiguration>()
                    .GetValue("RateLimits:GuestCatalogPerMinute", 120),
                Window = TimeSpan.FromMinutes(1)
            }));
    options.AddPolicy("password-reset", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
});

builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("postgresql", tags: ["ready"], timeout: TimeSpan.FromSeconds(5));

var app = builder.Build();

// Chỉ tin header do reverse proxy trên cùng máy gửi.
var forwarded = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
    ForwardLimit = 1
};
forwarded.KnownIPNetworks.Clear();
forwarded.KnownProxies.Clear();
forwarded.KnownProxies.Add(IPAddress.Loopback);
app.UseForwardedHeaders(forwarded);

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseMiddleware<ExceptionHandlingMiddleware>();

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapControllers();
app.MapHealthChecks("/api/health/live", new() { Predicate = _ => false });
app.MapHealthChecks("/api/health/ready", new() { Predicate = check => check.Tags.Contains("ready") });
app.MapHub<DuelHub>("/api/duels/live", options =>
{
    options.Transports = HttpTransportType.LongPolling;
    options.LongPolling.PollTimeout = TimeSpan.FromSeconds(25);
    options.CloseOnAuthenticationExpiration = true;
});

app.Run();

public partial class Program { }
