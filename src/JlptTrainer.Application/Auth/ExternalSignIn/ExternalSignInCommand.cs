using JlptTrainer.Application.Auth.Commands.Register;
using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Domain.Entities;
using JlptTrainer.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace JlptTrainer.Application.Auth.ExternalSignIn;

public sealed record ExternalSignInCommand(SignInProvider Provider, string Code, string CodeVerifier)
    : IRequest<ExternalSignInResult>, IExternalCode;

/// `Session` khi đã đăng nhập, `Link` khi cần mật khẩu của tài khoản có `Email` để gắn nhà cung cấp này.
public sealed record ExternalSignInResult(AuthResult? Session, ExternalLinkOffer? Link);
public sealed record ExternalLinkOffer(string Ticket, string Email);

public sealed class ExternalSignInCommandValidator : ExternalCodeValidator<ExternalSignInCommand>;

public sealed class ExternalSignInCommandHandler(
    IApplicationDbContext dbContext,
    IExternalIdentityProvider identities,
    IExternalLinkTickets tickets,
    ITokenGenerator tokenGenerator,
    TimeProvider timeProvider) : IRequestHandler<ExternalSignInCommand, ExternalSignInResult>
{
    public async Task<ExternalSignInResult> Handle(ExternalSignInCommand request, CancellationToken cancellationToken)
    {
        var identity = await identities.IdentifyAsync(request.Provider, request.Code, request.CodeVerifier, cancellationToken);
        if (await ResumeAsync(identity, cancellationToken) is { } resumed) return resumed;

        var user = new User { Email = identity.Email, DisplayName = identity.DisplayName };
        dbContext.Users.Add(user);
        var login = ExternalLogins.Create(identity, user.Id, timeProvider);
        dbContext.ExternalLogins.Add(login);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (ConflictException)
        {
            // Một yêu cầu khác vừa tạo tài khoản với email này.
            dbContext.ExternalLogins.Remove(login);
            dbContext.Users.Remove(user);
            return await ResumeAsync(identity, cancellationToken) ?? throw ExternalLogins.Changed();
        }

        return SignedIn(user);
    }

    private async Task<ExternalSignInResult?> ResumeAsync(ExternalIdentity identity, CancellationToken cancellationToken)
    {
        var known = await dbContext.Users.AsNoTracking().SingleOrDefaultAsync(user => dbContext.ExternalLogins.Any(login =>
            login.UserId == user.Id && login.Provider == identity.Provider && login.Subject == identity.Subject), cancellationToken);
        if (known is not null) return SignedIn(known);

        var owner = await dbContext.Users.SingleOrDefaultAsync(user => user.Email == identity.Email, cancellationToken);
        if (owner is null) return null;

        // Email lúc đăng ký bằng mật khẩu chưa được xác minh, nên phải chứng minh là chủ tài khoản.
        if (owner.PasswordHash is not null) return ExternalLogins.AskForPassword(tickets, identity, owner, requiresSession: false);

        await ExternalLogins.LinkAsync(dbContext, identity, owner, timeProvider, cancellationToken);
        return SignedIn(owner);
    }

    private ExternalSignInResult SignedIn(User user) =>
        new(new AuthResult(user.Id, user.Email, user.DisplayName, tokenGenerator.GenerateToken(user)), null);
}
