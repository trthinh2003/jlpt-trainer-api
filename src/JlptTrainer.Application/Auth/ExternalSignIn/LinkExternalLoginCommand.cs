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
    ICurrentUserService currentUser,
    IPasswordHasher passwordHasher,
    ITokenGenerator tokenGenerator,
    TimeProvider timeProvider) : IRequestHandler<LinkExternalLoginCommand, AuthResult>
{
    public async Task<AuthResult> Handle(LinkExternalLoginCommand request, CancellationToken cancellationToken)
    {
        var ticket = tickets.Read(request.Ticket) ?? throw InvalidTicket();
        if (ticket.RequiresSession && currentUser.UserId != ticket.UserId) throw new InvalidCredentialsException();
        var user = await dbContext.Users.SingleOrDefaultAsync(user => user.Id == ticket.UserId, cancellationToken);
        if (user is null || user.CredentialVersion != ticket.CredentialVersion ||
            user.ExternalLoginVersion != ticket.ExternalLoginVersion) throw InvalidTicket();
        if (user.PasswordHash is null || !passwordHasher.Verify(request.Password, user.PasswordHash))
            throw new InvalidCredentialsException();

        await ExternalLogins.LinkAsync(dbContext, ticket.Identity, user, timeProvider, cancellationToken);
        return new AuthResult(user.Id, user.Email, user.DisplayName, tokenGenerator.GenerateToken(user));
    }

    private static ValidationException InvalidTicket() => new([
        new ValidationFailure(nameof(LinkExternalLoginCommand.Ticket), "Yêu cầu gắn tài khoản không còn hiệu lực. Hãy thử lại từ đầu.")
    ]);
}
