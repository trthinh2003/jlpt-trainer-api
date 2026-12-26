using FluentValidation;
using JlptTrainer.Domain.Enums;

namespace JlptTrainer.Application.Auth.ExternalSignIn;

public interface IExternalCode
{
    SignInProvider Provider { get; }
    string Code { get; }
    string CodeVerifier { get; }
}

public abstract class ExternalCodeValidator<T> : AbstractValidator<T> where T : IExternalCode
{
    protected ExternalCodeValidator()
    {
        RuleFor(command => command.Provider).IsInEnum();
        RuleFor(command => command.Code).NotEmpty().MaximumLength(2048);
        RuleFor(command => command.CodeVerifier).NotEmpty().Matches("\\A[A-Za-z0-9._~-]{43,128}\\z");
    }
}
