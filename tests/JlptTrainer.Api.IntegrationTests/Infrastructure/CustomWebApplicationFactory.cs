using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Infrastructure.Persistence;
using JlptTrainer.Domain.Enums;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Testcontainers.PostgreSql;

namespace JlptTrainer.Api.IntegrationTests.Infrastructure
{
    public class CustomWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
    {
        private readonly PostgreSqlContainer _dbContainer = new PostgreSqlBuilder("postgres:16-alpine")
            .WithDatabase("jlpttrainer_test")
            .WithUsername("test_user")
            .WithPassword("test_password")
            .Build();

        protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
        {
            builder.ConfigureAppConfiguration((_, configBuilder) =>
            {
                configBuilder.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = _dbContainer.GetConnectionString(),
                    ["Jwt:Secret"] = "IntegrationTest_SecretKey_AtLeast32CharsLong_1234567890",
                    ["Jwt:Issuer"] = "JlptTrainer.Api.Tests",
                    ["Jwt:Audience"] = "JlptTrainer.Client.Tests",
                    ["Jwt:ExpiryMinutes"] = "60",
                    // Các test dùng chung một IP giả. SignInRateLimitTests đặt hạn mức riêng.
                    ["RateLimits:SignInPerMinute"] = "10000",
                    ["PasswordReset:Enabled"] = "true",
                    ["PasswordReset:GmailAddress"] = "fixture@example.invalid",
                    ["PasswordReset:GmailAppPassword"] = "fixture-only"
                });
            });
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<TestPasswordResetEmailSender>();
                services.AddSingleton<IPasswordResetEmailSender>(provider => provider.GetRequiredService<TestPasswordResetEmailSender>());
            });
        }

        public async Task InitializeAsync()
        {
            await _dbContainer.StartAsync();

            using var scope = Services.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var expected = new NpgsqlConnectionStringBuilder(_dbContainer.GetConnectionString());
            var actual = new NpgsqlConnectionStringBuilder(dbContext.Database.GetConnectionString());
            if (expected.Host != actual.Host || expected.Port != actual.Port ||
                expected.Database != actual.Database || expected.Username != actual.Username)
            {
                throw new InvalidOperationException("Integration tests must use their own PostgreSQL container.");
            }
            await dbContext.Database.MigrateAsync();
        }

        public async Task SetUserRoleAsync(Guid userId, UserRole role)
        {
            using var scope = Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var updated = await db.Users.Where(user => user.Id == userId)
                .ExecuteUpdateAsync(update => update.SetProperty(user => user.Role, role));
            Assert.Equal(1, updated);
        }

        public new async Task DisposeAsync()
        {
            await _dbContainer.DisposeAsync();
        }
    }
}
