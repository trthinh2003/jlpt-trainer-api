using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Application.Dashboard.Commands.OfferStudyRecommendations;
using JlptTrainer.Application.Dashboard.Commands.RecordGame;
using JlptTrainer.Application.GrammarPoints;
using JlptTrainer.Application.Kanjis;
using JlptTrainer.Application.PathProgress;
using JlptTrainer.Application.ReviewCards;
using JlptTrainer.Application.TalkResults;
using JlptTrainer.Application.Vocabs;
using JlptTrainer.Application.Vocabs.Images;
using JlptTrainer.Infrastructure.Auth;
using JlptTrainer.Infrastructure.Email;
using JlptTrainer.Infrastructure.ExcelImport;
using JlptTrainer.Infrastructure.ExternalServices.Jisho;
using JlptTrainer.Infrastructure.Media;
using JlptTrainer.Infrastructure.PdfExport;
using JlptTrainer.Infrastructure.Persistence;
using JlptTrainer.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using QuestPDF.Infrastructure;

namespace JlptTrainer.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        QuestPDF.Settings.License = LicenseType.Community;

        services.AddOptions<DatabaseConnectionSettings>()
            .BindConfiguration("ConnectionStrings")
            .Validate(settings => !string.IsNullOrWhiteSpace(settings.DefaultConnection),
                "Thiếu connection string 'DefaultConnection'.")
            .ValidateOnStart();

        services.AddSingleton<AudioLessonPublicationConflictInterceptor>();
        services.AddSingleton<UserEmailConflictInterceptor>();
        services.AddDbContext<ApplicationDbContext>((provider, options) =>
            options
                .UseNpgsql(GetConnectionString(provider), npgsqlOptions =>
                    npgsqlOptions.MigrationsAssembly(
                        typeof(ApplicationDbContext).Assembly.FullName))
                .UseSnakeCaseNamingConvention()
                .AddInterceptors(provider.GetRequiredService<AudioLessonPublicationConflictInterceptor>(),
                    provider.GetRequiredService<UserEmailConflictInterceptor>()));

        services.AddScoped<IApplicationDbContext>(
            provider => provider.GetRequiredService<ApplicationDbContext>());
        services.AddScoped<IVocabCatalogWriter, VocabCatalogWriter>();
        services.AddScoped<IKanjiCatalogWriter, KanjiCatalogWriter>();
        services.AddScoped<IGrammarCatalogWriter, GrammarCatalogWriter>();
        services.AddScoped<IVocabImageStore, VocabImageStore>();
        services.AddOptions<S3MediaSettings>().BindConfiguration("Media:S3")
            .Validate(settings => string.IsNullOrWhiteSpace(settings.Bucket) || !string.IsNullOrWhiteSpace(settings.Region),
                "Cần cấu hình AWS Region cho kho ảnh.")
            .ValidateOnStart();
        services.AddSingleton<IMediaObjectStorage, S3MediaStorage>();
        services.AddSingleton<IMediaImageNormalizer, WebpImageNormalizer>();
        services.AddSingleton<MediaCleanupSchedule>();
        services.AddSingleton<IMediaCleanupSchedule>(provider => provider.GetRequiredService<MediaCleanupSchedule>());
        services.AddHostedService<MediaCleanup>();
        services.AddScoped<IReviewCardStore, ReviewCardStore>();
        services.AddScoped<IPathProgressStore, PathProgressStore>();
        services.AddScoped<ITalkResultStore, TalkResultStore>();

        // dùng chung 1 connection string cho cả EF Core (write) và Dapper (read nặng)
        services.AddSingleton(provider => new DapperContext(GetConnectionString(provider)));
        services.AddSingleton<IDashboardReadService, DashboardReadService>();
        services.AddSingleton<IStudyRecommendationStore, StudyRecommendationStore>();
        services.AddSingleton<IGamePlayStore, GamePlayStore>();

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUserService, CurrentUserService>();

        services.AddOptions<JwtSettings>()
            .BindConfiguration(JwtSettings.SectionName)
            .Validate(settings => !string.IsNullOrWhiteSpace(settings.Issuer)
                && !string.IsNullOrWhiteSpace(settings.Audience)
                && !string.IsNullOrWhiteSpace(settings.Secret)
                && System.Text.Encoding.UTF8.GetByteCount(settings.Secret) >= 32
                && settings.ExpiryMinutes > 0, "Cấu hình Jwt không hợp lệ.")
            .ValidateOnStart();
        services.AddScoped<IPasswordHasher, BCryptPasswordHasher>();
        services.AddScoped<ITokenGenerator, JwtTokenGenerator>();

        services.AddOptions<PasswordResetSettings>()
            .BindConfiguration(PasswordResetSettings.SectionName)
            .Validate(settings => settings.IsValid(), "Cấu hình PasswordReset không hợp lệ.")
            .ValidateOnStart();

        services.AddOptions<ExternalSignInSettings>()
            .BindConfiguration(ExternalSignInSettings.SectionName)
            .Validate(settings => settings.IsValid(), "ExternalSignIn cần đủ ClientId và ClientSecret cho từng nhà cung cấp.")
            .Validate<IOptions<PasswordResetSettings>>((settings, web) => !settings.Enabled || web.Value.HasValidOrigin(),
                "ExternalSignIn cần PasswordReset:FrontendOrigin hợp lệ.")
            .ValidateOnStart();
        services.AddHttpClient<IExternalIdentityProvider, ExternalIdentityProvider>(client => client.Timeout = TimeSpan.FromSeconds(10));
        services.AddSingleton<IExternalLinkTickets, ExternalLinkTickets>();

        services.AddSingleton<GmailClient>();
        services.AddScoped<IPasswordResetEmailSender, GmailPasswordResetEmailSender>();
        services.AddSingleton<PasswordResetRequestQueue>();
        services.AddSingleton<IPasswordResetRequestQueue>(provider => provider.GetRequiredService<PasswordResetRequestQueue>());
        services.AddHostedService(provider => provider.GetRequiredService<PasswordResetRequestQueue>());

        services.AddOptions<ReviewReminderMailSettings>()
            .BindConfiguration(ReviewReminderMailSettings.SectionName)
            .Validate<IOptions<PasswordResetSettings>>((settings, mail) => !settings.Enabled || mail.Value.Enabled,
                "ReviewReminder dùng chung Gmail với PasswordReset, nên cần bật PasswordReset trước.")
            .ValidateOnStart();
        services.AddSingleton<IReviewReminderEmailSender, GmailReviewReminderEmailSender>();
        services.AddHostedService<ReviewReminderWorker>();

        services.AddScoped<IExcelReader, ClosedXmlExcelReader>();
        services.AddScoped<IExcelTemplateGenerator, ClosedXmlExcelTemplateGenerator>();
        services.AddScoped<IMockTestPdfGenerator, QuestPdfMockTestResultGenerator>();

        services.AddHttpClient<IWordLookupService, JishoWordLookupService>(client =>
        {
            client.BaseAddress = new Uri("https://jisho.org/api/v1/");
            client.Timeout = TimeSpan.FromSeconds(10);
        });

        services.AddSingleton(TimeProvider.System);

        return services;
    }

    private static string GetConnectionString(IServiceProvider provider) =>
        provider.GetRequiredService<IOptions<DatabaseConnectionSettings>>().Value.DefaultConnection;
}

internal sealed class DatabaseConnectionSettings
{
    public string DefaultConnection { get; set; } = string.Empty;
}
