using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ClubPass.Api.Infrastructure.Persistence;

public static class DatabaseErrors
{
    /// <summary>
    /// True when the save failed on a unique index (optionally only the one named
    /// <paramref name="constraintName"/>): a parallel request already wrote the same row.
    /// </summary>
    public static bool IsUniqueViolation(DbUpdateException exception, string? constraintName = null) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } postgres
        && (constraintName is null || postgres.ConstraintName == constraintName);
}
