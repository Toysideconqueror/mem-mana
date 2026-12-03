using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ClubRecruitment.Infrastructure.Persistence;

/// <summary>
/// Used only by `dotnet ef` (migrations add / database update). Reads ConnectionStrings__DefaultConnection,
/// so `dotnet ef database update` targets whatever database that variable points to (local or Neon).
/// </summary>
public sealed class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? "Host=localhost;Port=5432;Database=clubpass;Username=postgres;Password=postgres";

        return new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).Options);
    }
}
