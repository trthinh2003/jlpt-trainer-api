using JlptTrainer.Application.Auth.Commands.Register;
using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace JlptTrainer.Infrastructure.Persistence;

internal sealed class UserEmailConflictInterceptor : SaveChangesInterceptor
{
    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Exception is DbUpdateException
            {
                InnerException: PostgresException
                {
                    SqlState: PostgresErrorCodes.UniqueViolation,
                    ConstraintName: UserConfiguration.EmailIndexName
                }
            })
        {
            throw new ConflictException(RegisterCommand.DuplicateEmailMessage);
        }

        return Task.CompletedTask;
    }
}
