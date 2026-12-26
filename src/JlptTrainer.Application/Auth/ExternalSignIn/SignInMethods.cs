using FluentValidation;
using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace JlptTrainer.Application.Auth.ExternalSignIn;

public sealed record GetSignInMethods : IRequest<SignInMethods>;
public sealed record SignInMethods(bool HasPassword, IReadOnlyList<SignInProvider> Providers);

public sealed class GetSignInMethodsHandler(IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<GetSignInMethods, SignInMethods>
{
    public async Task<SignInMethods> Handle(GetSignInMethods request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        var hasPassword = await dbContext.Users.AnyAsync(user => user.Id == userId && user.PasswordHash != null, cancellationToken);
        var providers = await dbContext.ExternalLogins.Where(login => login.UserId == userId)
            .OrderBy(login => login.Provider).Select(login => login.Provider).ToListAsync(cancellationToken);
        return new(hasPassword, providers);
    }
}

public sealed record UnlinkExternalLoginCommand(SignInProvider Provider) : IRequest;

public sealed class UnlinkExternalLoginCommandValidator : AbstractValidator<UnlinkExternalLoginCommand>
{
    public UnlinkExternalLoginCommandValidator() => RuleFor(command => command.Provider).IsInEnum();
}

public sealed class UnlinkExternalLoginCommandHandler(IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<UnlinkExternalLoginCommand>
{
    public async Task Handle(UnlinkExternalLoginCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        var user = await dbContext.Users.SingleAsync(user => user.Id == userId, cancellationToken);
        var logins = await dbContext.ExternalLogins.Where(login => login.UserId == userId).ToListAsync(cancellationToken);
        var login = logins.Find(login => login.Provider == request.Provider);
        if (login is null) return;

        if (logins.Count == 1 && user.PasswordHash is null)
            throw new ConflictException("Đây là cách đăng nhập duy nhất. Hãy đặt mật khẩu trước khi gỡ.");

        // Cả hai yêu cầu gỡ phải kiểm tra cùng một phiên bản dù gỡ hai nhà cung cấp khác nhau.
        user.ExternalLoginsChanged();
        dbContext.ExternalLogins.Remove(login);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            if (await dbContext.ExternalLogins.AsNoTracking().AnyAsync(
                item => item.UserId == userId && item.Provider == request.Provider, cancellationToken))
                throw ExternalLogins.Changed();
        }
    }
}
