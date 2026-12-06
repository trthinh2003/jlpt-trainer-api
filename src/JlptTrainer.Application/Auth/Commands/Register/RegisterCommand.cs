using MediatR;

namespace JlptTrainer.Application.Auth.Commands.Register
{
    public sealed record RegisterCommand(
        string Email,
        string Password,
        string DisplayName) : IRequest<AuthResult>
    {
        public const string DuplicateEmailMessage = "Email đã được đăng ký.";
    }
}
