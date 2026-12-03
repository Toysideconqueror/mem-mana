using System.Net.Http.Headers;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Domain.Entities.Staff;
using ClubRecruitment.Infrastructure.Auth;
using ClubRecruitment.Infrastructure.Email;
using ClubRecruitment.Infrastructure.Google;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace ClubRecruitment.Infrastructure;

public static class DependencyInjection
{
    /// <summary>PostgreSQL, staff accounts (ASP.NET Core Identity), JWT issuing, Google sign-in and email.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration,
        IHostEnvironment environment)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "ConnectionStrings:DefaultConnection is required (env ConnectionStrings__DefaultConnection).");
        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IAppDbContext>(provider => provider.GetRequiredService<AppDbContext>());
        services.AddSingleton<IDatabaseErrors, DatabaseErrors>();

        // Staff accounts (no passwords: Google Sign-In links an external login in T5).
        services
            .AddIdentityCore<StaffUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.User.AllowedUserNameCharacters = string.Empty; // user name = Gmail address, any character
            })
            .AddEntityFrameworkStores<AppDbContext>();

        services.AddSingleton(JwtOptions.From(configuration, environment));
        services.AddSingleton<IJwtTokenService, JwtTokenService>();
        services.AddSingleton<IGoogleTokenVerifier, GoogleTokenVerifier>();

        // Email provider: Resend over HTTPS when configured (Render free blocks SMTP), otherwise only a log
        // (and files in Development). Stored bodies are encrypted.
        services.AddSingleton<IEmailContentProtector, EmailContentProtector>();
        if (ResendEmailTransport.IsConfigured(configuration))
        {
            services.AddHttpClient<IEmailTransport, ResendEmailTransport>(client =>
            {
                var baseUrl = configuration["Email:Resend:BaseUrl"] ?? "https://api.resend.com";
                client.BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/");
                client.DefaultRequestHeaders.Authorization =
                    new AuthenticationHeaderValue("Bearer", configuration["Email:Resend:ApiKey"]);
                client.Timeout = TimeSpan.FromSeconds(15);
            });
        }
        else
        {
            services.AddSingleton<IEmailTransport, LoggingEmailTransport>();
        }

        return services;
    }
}
