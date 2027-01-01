using System.ComponentModel.DataAnnotations;
using JlptTrainer.Api.Auth;
using JlptTrainer.Application.Auth.Commands.ChangePassword;
using JlptTrainer.Application.Auth.Commands.Login;
using JlptTrainer.Application.Auth.Commands.Register;
using JlptTrainer.Application.Auth.Commands.ResetPassword;
using JlptTrainer.Application.Auth.ExternalSignIn;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace JlptTrainer.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController(ISender mediator, SessionCookie cookie) : ControllerBase
    {
        [EnableRateLimiting("sign-in")]
        [HttpPost("register")]
        public async Task<ActionResult<AuthResult>> Register(RegisterCommand command, CancellationToken cancellationToken) =>
            Enter(await mediator.Send(command, cancellationToken));

        [EnableRateLimiting("sign-in")]
        [HttpPost("login")]
        public async Task<ActionResult<AuthResult>> Login(LoginCommand command, CancellationToken cancellationToken) =>
            Enter(await mediator.Send(command, cancellationToken));

        [Authorize]
        [HttpPost("logout")]
        public IActionResult Logout()
        {
            cookie.Clear(Response);
            return NoContent();
        }

        [HttpGet("external")]
        public IEnumerable<ExternalSignInOption> GetExternalSignIn([FromServices] IExternalIdentityProvider identities) =>
            identities.SignInUrls.Select(option => new ExternalSignInOption(option.Key.ToString(), option.Value));

        [EnableRateLimiting("sign-in")]
        [HttpPost("external/{provider}")]
        public async Task<ActionResult<ExternalSignInResult>> SignInExternally(
            SignInProvider provider, ExternalSignInRequest request, CancellationToken cancellationToken) =>
            Enter(await mediator.Send(new ExternalSignInCommand(provider, request.Code, request.CodeVerifier), cancellationToken));

        [Authorize]
        [EnableRateLimiting("sign-in")]
        [HttpPost("external/{provider}/connect")]
        public async Task<ActionResult<ExternalSignInResult>> ConnectExternally(
            SignInProvider provider, ExternalSignInRequest request, CancellationToken cancellationToken) =>
            Enter(await mediator.Send(new ConnectExternalLoginCommand(provider, request.Code, request.CodeVerifier), cancellationToken));

        [EnableRateLimiting("sign-in")]
        [HttpPost("external/link")]
        public async Task<ActionResult<AuthResult>> LinkExternalLogin(LinkExternalLoginCommand command, CancellationToken cancellationToken) =>
            Enter(await mediator.Send(command, cancellationToken));

        [Authorize]
        [HttpDelete("external/{provider}")]
        public async Task<IActionResult> UnlinkExternalLogin(SignInProvider provider, CancellationToken cancellationToken)
        {
            await mediator.Send(new UnlinkExternalLoginCommand(provider), cancellationToken);
            return NoContent();
        }

        [Authorize]
        [HttpGet("sign-in-methods")]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<ActionResult<SignInMethodsResponse>> GetSignInMethods(CancellationToken cancellationToken)
        {
            var methods = await mediator.Send(new GetSignInMethods(), cancellationToken);
            return Ok(new SignInMethodsResponse(methods.HasPassword, methods.Providers.Select(provider => provider.ToString())));
        }

        [Authorize]
        [HttpGet("me")]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<ActionResult<AccountCapabilities>> GetCurrentAccount([FromServices] IAuthorizationService authorization)
        {
            var permission = await authorization.AuthorizeAsync(User, CatalogAuthorization.ManagePolicy);
            return Ok(new AccountCapabilities(permission.Succeeded));
        }

        [Authorize]
        [HttpPost("change-password")]
        public async Task<IActionResult> ChangePassword(ChangePasswordCommand command, CancellationToken cancellationToken)
        {
            await mediator.Send(command, cancellationToken);
            cookie.Clear(Response);
            return NoContent();
        }

        [EnableRateLimiting("password-reset")]
        [HttpPost("forgot-password")]
        public IActionResult ForgotPassword(ForgotPasswordRequest request, [FromServices] IPasswordResetRequestQueue requests)
        {
            if (!requests.TryEnqueue(request.Email))
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = "Tạm thời chưa thể gửi email đặt lại mật khẩu. Vui lòng thử lại sau." });
            }

            return Accepted(value: new { message = "Nếu email này đã được đăng ký, bạn sẽ nhận được hướng dẫn đặt lại mật khẩu." });
        }

        [EnableRateLimiting("password-reset")]
        [HttpPost("reset-password")]
        public async Task<IActionResult> ResetPassword(ResetPasswordCommand command, CancellationToken cancellationToken)
        {
            await mediator.Send(command, cancellationToken);
            // Máy này có thể đang mở phiên của một tài khoản khác.
            cookie.Clear(Response);
            return NoContent();
        }

        private OkObjectResult Enter(AuthResult session)
        {
            cookie.Set(Response, session.Token);
            return Ok(session);
        }

        private OkObjectResult Enter(ExternalSignInResult result)
        {
            if (result.Session is { } session) cookie.Set(Response, session.Token);
            return Ok(result);
        }
    }

    public sealed record ForgotPasswordRequest([Required, EmailAddress, StringLength(255)] string Email);
    public sealed record AccountCapabilities(bool CanManageCatalog);
    public sealed record ExternalSignInOption(string Provider, string SignInUrl);
    public sealed record ExternalSignInRequest([Required] string Code, [Required] string CodeVerifier);
    public sealed record SignInMethodsResponse(bool HasPassword, IEnumerable<string> Providers);
}
