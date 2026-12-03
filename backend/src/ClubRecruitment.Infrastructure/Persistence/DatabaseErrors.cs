using ClubRecruitment.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ClubRecruitment.Infrastructure.Persistence;

/// <summary>PostgreSQL reading of <see cref="IDatabaseErrors"/>.</summary>
public sealed class DatabaseErrors : IDatabaseErrors
{
    public bool IsUniqueViolation(DbUpdateException exception, string? constraintName = null) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } postgres
        && (constraintName is null || postgres.ConstraintName == constraintName);
}
