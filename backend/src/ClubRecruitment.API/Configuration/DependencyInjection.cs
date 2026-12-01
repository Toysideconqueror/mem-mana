using System.Text;
using ClubRecruitment.API.Authorization;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.Interfaces.Services;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Infrastructure.Calendar;
using ClubRecruitment.Infrastructure.Email;
using ClubRecruitment.Infrastructure.Identity;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace ClubRecruitment.API.Configuration;

public static class DependencyInjection
{
    public static IServiceCollection AddClubRecruitmentServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? "Host=localhost;Port=5432;Database=club_recruitment;Username=postgres;Password=postgres";

        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName)));

        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());

        services.AddIdentityCore<AppUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>();

        var jwtIssuer = configuration["Jwt:Issuer"] ?? "ClubRecruitment.API";
        var jwtAudience = configuration["Jwt:Audience"] ?? "ClubRecruitment.Web";
        var jwtSecret = configuration["Jwt:Secret"];

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = true;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwtIssuer,
                    ValidateAudience = true,
                    ValidAudience = jwtAudience,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromMinutes(1),
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = !string.IsNullOrWhiteSpace(jwtSecret) && jwtSecret.Length >= 32
                        ? new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret))
                        : new SymmetricSecurityKey(new byte[32])
                };
            });

        services.AddAuthorization();
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUserContext, HttpCurrentUserContext>();

        services.Configure<ApiBehaviorOptions>(options =>
        {
            options.InvalidModelStateResponseFactory = context =>
            {
                var errors = context.ModelState
                    .Where(kvp => kvp.Value is { Errors.Count: > 0 })
                    .ToDictionary(
                        kvp => kvp.Key,
                        kvp => kvp.Value!.Errors.Select(e => e.ErrorMessage).ToArray());

                var problem = new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Detail = "One or more validation errors occurred.",
                    Instance = context.HttpContext.Request.Path
                };
                problem.Extensions["errorCode"] = "VALIDATION_ERROR";
                problem.Extensions["errors"] = errors;

                return new BadRequestObjectResult(problem)
                {
                    ContentTypes = { "application/problem+json" }
                };
            };
        });

        services.AddScoped<IGoogleTokenVerifier, GoogleAuthTokenVerifier>();
        services.AddScoped<IJwtTokenGenerator, JwtTokenGenerator>();
        services.AddScoped<ISmtpTransport, SmtpEmailTransport>();
        services.AddScoped<IApplicantEmailService>(sp =>
            new TrackedApplicantEmailService(
                sp.GetRequiredService<IAppDbContext>(),
                sp.GetRequiredService<ISmtpTransport>(),
                configuration["App:PublicBaseUrl"] ?? "http://localhost:3000"));
        services.AddHttpClient<IGoogleCalendarClient, GoogleWorkspaceCalendarClient>();
        services.AddScoped<ICalendarSyncService, CalendarSyncService>();
        services.AddScoped<IEmailDeliveryService, EmailDeliveryService>();
        services.AddScoped<IAuthService>(sp =>
        {
            var bootstrapRaw = configuration["SystemAdmin:BootstrapEmails"] ?? string.Empty;
            var bootstrapSection = configuration.GetSection("SystemAdmin:BootstrapEmailList").Get<string[]>() ?? [];
            var bootstrapEmails = bootstrapRaw
                .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Concat(bootstrapSection)
                .Distinct(StringComparer.OrdinalIgnoreCase);

            return new AuthService(
                sp.GetRequiredService<IAppDbContext>(),
                sp.GetRequiredService<ICurrentUserContext>(),
                sp.GetRequiredService<IGoogleTokenVerifier>(),
                sp.GetRequiredService<IJwtTokenGenerator>(),
                bootstrapEmails);
        });
        services.AddScoped<IClubService, ClubService>();
        services.AddScoped<IAccessControlService, AccessControlService>();
        services.AddScoped<ICampaignService, CampaignService>();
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
