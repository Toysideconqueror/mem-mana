using ClubPass.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ClubPass.Api.Tests;

/// <summary>
/// Runs the real API against a throwaway PostgreSQL database (created, migrated, then dropped).
/// Server: env CLUBPASS_TEST_POSTGRES (default Host=localhost;Port=5432;Username=postgres;Password=postgres).
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string SystemAdminEmail = "admin@clubpass.test";

    private readonly string _connectionString =
        $"{System.Environment.GetEnvironmentVariable("CLUBPASS_TEST_POSTGRES") ?? "Host=localhost;Port=5432;Username=postgres;Password=postgres"};Database=clubpass_test_{Guid.NewGuid():N}";

    protected virtual string Environment => "Development";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(Environment);
        builder.UseSetting("ConnectionStrings:DefaultConnection", _connectionString);
        builder.UseSetting("Database:AutoMigrate", "false");
        builder.UseSetting("Jwt:Key", "test-only-signing-key-that-is-long-enough-32b");
        builder.UseSetting("Auth:SystemAdminEmails", $" {SystemAdminEmail.ToUpperInvariant()} , other@clubpass.test");
    }

    public async Task InitializeAsync()
    {
        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        using (var scope = Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureDeletedAsync();
        }

        await DisposeAsync();
    }
}

public sealed class ProductionApiFactory : ApiFactory
{
    protected override string Environment => "Production";
}
