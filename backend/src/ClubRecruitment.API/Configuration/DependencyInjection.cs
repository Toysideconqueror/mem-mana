using ClubRecruitment.API.Authorization;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.Interfaces.Services;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Infrastructure.Auth;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.API.Configuration;

public static class DependencyInjection
{
    public static IServiceCollection AddClubRecruitmentServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is required.");

        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName)));

        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());

        var jwtOptions = new JwtOptions();
        configuration.GetSection(JwtOptions.SectionName).Bind(jwtOptions);
        if (string.IsNullOrWhiteSpace(jwtOptions.Key))
        {
            jwtOptions.Key = configuration["JWT_SECRET"]
                ?? "dev-only-clubpass-jwt-signing-key-change-in-production-32chars";
        }

        services.AddSingleton(jwtOptions);
        services.AddSingleton<IJwtTokenGenerator, JwtTokenGenerator>();
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUserService, CurrentUserService>();

        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IProfileService, ProfileService>();
        services.AddScoped<IClubService, ClubService>();
        services.AddScoped<IDepartmentService, DepartmentService>();
        services.AddScoped<IAccessControlService, AccessControlService>();
        services.AddScoped<ICampaignService, CampaignService>();
        services.AddScoped<IApplicationFormService, ApplicationFormService>();
        services.AddScoped<IApplicationService, ApplicationService>();
        services.AddScoped<IScreeningService, ScreeningService>();
        services.AddScoped<IInterviewSlotService, InterviewSlotService>();
        services.AddScoped<IBookingService, BookingService>();
        services.AddScoped<IInterviewerAssignmentService, InterviewerAssignmentService>();
        services.AddScoped<IEvaluationService, EvaluationService>();
        services.AddScoped<IResultService, ResultService>();

        return services;
    }
}
