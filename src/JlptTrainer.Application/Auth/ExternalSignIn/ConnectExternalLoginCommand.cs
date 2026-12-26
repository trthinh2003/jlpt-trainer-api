using JlptTrainer.Application.Auth.Commands.Register;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace JlptTrainer.Application.Auth.ExternalSignIn;

/// Gắn thêm cách đăng nhập khi đang đăng nhập, kể cả khi email bên nhà cung cấp khác email của tài khoản.
public sealed record ConnectExternalLoginCommand(SignInProvider Provider, string Code, string CodeVerifier)
    : IRequest<ExternalSignInResult>, IExternalCode;

public sealed class ConnectExternalLoginCommandValidator : ExternalCodeValidator<ConnectExternalLoginCommand>;

public sealed class ConnectExternalLoginCommandHandler(
    IApplicationDbContext dbContext,
    IExternalIdentityProvider identities,
    IExternalLinkTickets tickets,
    ICurrentUserService currentUser,
    ITokenGenerator tokenGenerator,
    TimeProvider timeProvider) : IRequestHandler<ConnectExternalLoginCommand, ExternalSignInResult>
{
    public async Task<ExternalSignInResult> Handle(ConnectExternalLoginCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        var identity = await identities.IdentifyAsync(request.Provider, request.Code, request.CodeVerifier, cancellationToken);
        var user = await dbContext.Users.AsNoTracking().SingleAsync(user => user.Id == userId, cancellationToken);
        if (!await ExternalLogins.IsLinkedAsync(dbContext, identity, userId, cancellationToken))
        {
            // Hỏi mật khẩu để người lấy được phiên không tự thêm được lối vào lâu dài.
            if (user.PasswordHash is not null) return new(null, new(tickets.Issue(new(identity, userId)), user.Email));
            await ExternalLogins.LinkAsync(dbContext, identity, userId, timeProvider, cancellationToken);
        }

        return new(new AuthResult(user.Id, user.Email, user.DisplayName, tokenGenerator.GenerateToken(user)), null);
    }
}
