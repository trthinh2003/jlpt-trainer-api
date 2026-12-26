using FluentValidation;
using FluentValidation.Results;
using JlptTrainer.Application.Auth.Commands.Register;
using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace JlptTrainer.Application.Auth.ExternalSignIn;

public sealed record LinkExternalLoginCommand(string Ticket, string Password) : IRequest<AuthResult>;

public sealed class LinkExternalLoginCommandValidator : AbstractValidator<LinkExternalLoginCommand>
{
    public LinkExternalLoginCommandValidator()
    {
        RuleFor(command => command.Ticket).NotEmpty().MaximumLength(4096);
        RuleFor(command => command.Password).NotEmpty().WithMessage("Vui lòng nhập mật khẩu.");
    }
}

public sealed class LinkExternalLoginCommandHandler(
    IApplicationDbContext dbContext,
    IExternalLinkTickets tickets,
    IPasswordHasher passwordHasher,
    ITokenGenerator tokenGenerator,
    TimeProvider timeProvider) : IRequestHandler<LinkExternalLoginCommand, AuthResult>
{
    public async Task<AuthResult> Handle(LinkExternalLoginCommand request, CancellationToken cancellationToken)
    {
        var identity = tickets.Read(request.Ticket) ?? throw new ValidationException([
            new ValidationFailure(nameof(request.Ticket), "Đã quá thời gian gắn tài khoản. Hãy đăng nhập lại từ đầu.")
        ]);

        var user = await dbContext.Users.AsNoTracking()
            .SingleOrDefaultAsync(user => user.Email == identity.Email, cancellationToken);
        if (user?.PasswordHash is null || !passwordHasher.Verify(request.Password, user.PasswordHash))
            throw new InvalidCredentialsException();

        await ExternalLogins.LinkAsync(dbContext, identity, user.Id, timeProvider, cancellationToken);
        return new AuthResult(user.Id, user.Email, user.DisplayName, tokenGenerator.GenerateToken(user));
    }
}
