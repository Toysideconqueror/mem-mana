using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.Application.Common.Interfaces;

/// <summary>Reads provider-specific database errors, so services never reference the PostgreSQL driver.</summary>
public interface IDatabaseErrors
{
    /// <summary>
    /// True when the save failed on a unique index (optionally only the one named
    /// <paramref name="constraintName"/>): a parallel request already wrote the same row.
    /// </summary>
    bool IsUniqueViolation(DbUpdateException exception, string? constraintName = null);
}
