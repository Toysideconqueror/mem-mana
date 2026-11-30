using ClubRecruitment.Application.Common.Interfaces;

namespace ClubRecruitment.Infrastructure.Persistence;

// TODO(Phase 1): inherit EF Core DbContext with Npgsql
public sealed class AppDbContext : IAppDbContext
{
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(0);
    }
}
