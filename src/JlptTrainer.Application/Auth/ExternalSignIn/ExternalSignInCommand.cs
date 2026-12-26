using FluentValidation;
using JlptTrainer.Application.Auth.Commands.Register;
using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Domain.Entities;
using JlptTrainer.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace JlptTrainer.Application.Auth.ExternalSignIn;

public sealed record ExternalSignInCommand(SignInProvider Provider, string Code, string CodeVerifier)
    : IRequest<ExternalSignInResult>;

/// `Session` khi đã đăng nhập, `Link` khi email thuộc một tài khoản có mật khẩu và chưa gắn nhà cung cấp này.
public sealed record ExternalSignInResult(AuthResult? Session, ExternalLinkOffer? Link);
public sealed record ExternalLinkOffer(string Ticket, string Email);

public sealed class ExternalSignInCommandValidator : AbstractValidator<ExternalSignInCommand>
{
    public ExternalSignInCommandValidator()
    {
        RuleFor(command => command.Provider).IsInEnum();
        RuleFor(command => command.Code).NotEmpty().MaximumLength(2048);
        RuleFor(command => command.CodeVerifier).NotEmpty().Matches("\\A[A-Za-z0-9._~-]{43,128}\\z");
    }
}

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
        dbContext.ExternalLogins.Add(ExternalLogins.Create(identity, user.Id, timeProvider));
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (ConflictException)
        {
            // Một yêu cầu khác vừa tạo tài khoản với email này.
            return await ResumeAsync(identity, cancellationToken) ?? throw ExternalLogins.Changed();
        }

        return SignedIn(user);
    }

    private async Task<ExternalSignInResult?> ResumeAsync(ExternalIdentity identity, CancellationToken cancellationToken)
    {
        var known = await dbContext.Users.AsNoTracking().SingleOrDefaultAsync(user => dbContext.ExternalLogins.Any(login =>
            login.UserId == user.Id && login.Provider == identity.Provider && login.Subject == identity.Subject), cancellationToken);
        if (known is not null) return SignedIn(known);

        var owner = await dbContext.Users.AsNoTracking().SingleOrDefaultAsync(user => user.Email == identity.Email, cancellationToken);
        if (owner is null) return null;

        // Email lúc đăng ký bằng mật khẩu chưa được xác minh, nên phải chứng minh là chủ tài khoản.
        if (owner.PasswordHash is not null) return new(null, new(tickets.Issue(identity), identity.Email));

        await ExternalLogins.LinkAsync(dbContext, identity, owner.Id, timeProvider, cancellationToken);
        return SignedIn(owner);
    }

    private ExternalSignInResult SignedIn(User user) =>
        new(new AuthResult(user.Id, user.Email, user.DisplayName, tokenGenerator.GenerateToken(user)), null);
}
