using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Application.Common.Interfaces;
using JlptTrainer.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace JlptTrainer.Application.Auth.ExternalSignIn;

internal static class ExternalLogins
{
    public static ExternalLogin Create(ExternalIdentity identity, Guid userId, TimeProvider timeProvider) => new()
    {
        Provider = identity.Provider,
        Subject = identity.Subject,
        UserId = userId,
        CreatedAt = timeProvider.GetUtcNow()
    };

    public static async Task LinkAsync(IApplicationDbContext dbContext, ExternalIdentity identity, Guid userId,
        TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        var linked = await dbContext.ExternalLogins.AsNoTracking()
            .SingleOrDefaultAsync(login => login.UserId == userId && login.Provider == identity.Provider, cancellationToken);
        if (linked is not null)
        {
            if (linked.Subject == identity.Subject) return;
            throw new ConflictException($"Tài khoản này đã gắn với một tài khoản {identity.Provider} khác.");
        }

        dbContext.ExternalLogins.Add(Create(identity, userId, timeProvider));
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
