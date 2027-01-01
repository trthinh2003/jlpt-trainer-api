using FluentAssertions;
using JlptTrainer.Application.Auth.Commands.ChangePassword;
using JlptTrainer.Application.Auth.Commands.Login;
using JlptTrainer.Application.Auth.Commands.Register;
using System.Net;
using System.Net.Http.Json;

namespace JlptTrainer.Api.IntegrationTests.Auth
{
    public class AuthEndpointsTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>
    {
        private readonly HttpClient _client = factory.CreateClient(new() { HandleCookies = false });

        [Fact]
        public async Task ChangePassword_WithValidCredentials_ShouldInvalidateExistingTokens()
        {
            var email = $"{Guid.NewGuid()}@example.com";
            const string oldPassword = "Initial123";
            const string newPassword = "Updated456";
            await RegisterAndAuthenticateAsync(email, oldPassword);

            var secondSession = await _client.PostAsJsonAsync("/api/auth/login", new LoginCommand(email, oldPassword));
            secondSession.EnsureSuccessStatusCode();
            var second = await secondSession.ReadSessionAsync();

            var change = await _client.PostAsJsonAsync(
                "/api/auth/change-password", new ChangePasswordCommand(oldPassword, newPassword));
            change.StatusCode.Should().Be(HttpStatusCode.NoContent);
            change.SessionToken().Should().BeEmpty();

            var staleSession = await _client.GetAsync("/api/reviewcards/due");
            staleSession.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            _client.Authorize(second);
            var anotherStaleSession = await _client.GetAsync("/api/reviewcards/due");
            anotherStaleSession.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

            _client.Authorize(null);
            var oldLogin = await _client.PostAsJsonAsync("/api/auth/login", new LoginCommand(email, oldPassword));
            oldLogin.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            var newLogin = await _client.PostAsJsonAsync("/api/auth/login", new LoginCommand(email, newPassword));
            newLogin.StatusCode.Should().Be(HttpStatusCode.OK);

            _client.Authorize(await newLogin.ReadSessionAsync());
            var newSession = await _client.GetAsync("/api/reviewcards/due");
            newSession.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        [Fact]
        public async Task ChangePassword_WithoutSession_ShouldReturnUnauthorized()
        {
            var response = await _client.PostAsJsonAsync(
                "/api/auth/change-password", new ChangePasswordCommand("Initial123", "Updated456"));

            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        [Theory]
        [InlineData("Wrong123", "Updated456")]
        [InlineData("Initial123", "abc")]
        [InlineData("Initial123", "Initial123")]
        public async Task ChangePassword_WithInvalidInput_ShouldKeepCurrentPassword(string currentPassword, string newPassword)
        {
            var email = $"{Guid.NewGuid()}@example.com";
            const string oldPassword = "Initial123";
            await RegisterAndAuthenticateAsync(email, oldPassword);

            var change = await _client.PostAsJsonAsync(
                "/api/auth/change-password", new ChangePasswordCommand(currentPassword, newPassword));
            change.StatusCode.Should().Be(HttpStatusCode.BadRequest);

            var activeSession = await _client.GetAsync("/api/reviewcards/due");
            activeSession.StatusCode.Should().Be(HttpStatusCode.OK);
            var login = await _client.PostAsJsonAsync("/api/auth/login", new LoginCommand(email, oldPassword));
            login.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        private async Task RegisterAndAuthenticateAsync(string email, string password)
        {
            var response = await _client.PostAsJsonAsync("/api/auth/register", new RegisterCommand(email, password, "Password Test"));
            response.EnsureSuccessStatusCode();
            _client.Authorize(await response.ReadSessionAsync());
        }

        [Fact]
        public async Task Register_WithValidData_ShouldSetSessionCookieAndCreateUser()
        {
            var command = new RegisterCommand(
                Email: $"{Guid.NewGuid()}@example.com", // email random tránh đụng test khác
                Password: "Test1234",
                DisplayName: "Test User");

            var response = await _client.PostAsJsonAsync("/api/auth/register", command);

            response.StatusCode.Should().Be(HttpStatusCode.OK);

            var result = await response.ReadSessionAsync();
            result.Token.Should().NotBeNullOrEmpty();
            result.Email.Should().Be(command.Email.ToLowerInvariant());
        }

        [Fact]
        public async Task Register_WithDuplicateEmail_ShouldReturnConflict()
        {
            var email = $"{Guid.NewGuid()}@example.com";
            var command = new RegisterCommand(email, "Test1234", "First User");

            // đănh ký lần đầu -> phải thành công
            var firstResponse = await _client.PostAsJsonAsync("/api/auth/register", command);
            firstResponse.StatusCode.Should().Be(HttpStatusCode.OK);

            // đăng ký lần 2 với cùng email -> phải bị chặn 409, không phải 500
            var duplicateCommand = new RegisterCommand(email, "Different123", "Second User");
            var secondResponse = await _client.PostAsJsonAsync("/api/auth/register", duplicateCommand);

            secondResponse.StatusCode.Should().Be(HttpStatusCode.Conflict);
        }

        [Fact]
        public async Task Login_WithCorrectCredentials_ShouldSetSessionCookie()
        {
            var email = $"{Guid.NewGuid()}@example.com";
            var password = "Test1234";

            await _client.PostAsJsonAsync(
                "/api/auth/register",
                new RegisterCommand(email, password, "Login Test User"));

            var loginResponse = await _client.PostAsJsonAsync(
                "/api/auth/login",
                new LoginCommand(email, password));

            loginResponse.StatusCode.Should().Be(HttpStatusCode.OK);
            loginResponse.SessionToken().Should().NotBeNullOrEmpty();
        }

        [Fact]
        public async Task Login_WithWrongPassword_ShouldReturnUnauthorized()
        {
            var email = $"{Guid.NewGuid()}@example.com";

            await _client.PostAsJsonAsync(
                "/api/auth/register",
                new RegisterCommand(email, "CorrectPassword1", "Wrong Password Test"));

            var loginResponse = await _client.PostAsJsonAsync(
                "/api/auth/login",
                new LoginCommand(email, "WrongPassword1"));

            loginResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }
    }
}
