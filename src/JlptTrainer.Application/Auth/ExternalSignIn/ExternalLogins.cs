using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace JlptTrainer.Application.Auth.ExternalSignIn;

internal static class ExternalLogins
{
    public static ExternalSignInResult AskForPassword(
        IExternalLinkTickets tickets, ExternalIdentity identity, User user, bool requiresSession)
    {
        var ticket = new ExternalLinkTicket(identity, user.Id, user.CredentialVersion, user.ExternalLoginVersion, requiresSession);
        return new(null, new(tickets.Issue(ticket), user.Email));
    }

    public static ExternalLogin Create(ExternalIdentity identity, Guid userId, TimeProvider timeProvider) => new()
    {
        Provider = identity.Provider,
        Subject = identity.Subject,
        UserId = userId,
        CreatedAt = timeProvider.GetUtcNow()
    };

    public static async Task<bool> IsLinkedAsync(
        IApplicationDbContext dbContext, ExternalIdentity identity, Guid userId, CancellationToken cancellationToken)
    {
        var taken = await dbContext.ExternalLogins.AsNoTracking()
            .Where(login => login.Provider == identity.Provider && (login.UserId == userId || login.Subject == identity.Subject))
            .ToListAsync(cancellationToken);
        if (taken.Find(login => login.UserId == userId) is { } own)
        {
            return own.Subject == identity.Subject
                ? true
                : throw new ConflictException($"Tài khoản này đã gắn với một tài khoản {identity.Provider} khác.");
        }

        return taken.Count == 0
            ? false
            : throw new ConflictException($"Tài khoản {identity.Provider} này đã gắn với một tài khoản JLPT Trainer khác.");
    }

    public static async Task LinkAsync(IApplicationDbContext dbContext, ExternalIdentity identity, User user,
        TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        if (await IsLinkedAsync(dbContext, identity, user.Id, cancellationToken))
        {
            if (user.PasswordHash is not null) throw Changed();
            return;
        }

        user.ExternalLoginsChanged();
        dbContext.ExternalLogins.Add(Create(identity, user.Id, timeProvider));
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            throw Changed();
        }
    }

    public static ConflictException Changed() => new("Thông tin tài khoản vừa thay đổi. Vui lòng thử lại.");
}
