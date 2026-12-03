using ClubRecruitment.Application.Common;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.Applications;
using Microsoft.Extensions.DependencyInjection;

namespace ClubRecruitment.Application;

public static class DependencyInjection
{
    /// <summary>Use cases (Controller → Service → IAppDbContext and other Application interfaces).</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<AppTime>();
        services.AddScoped<ClubAccessService>();
        // T19: every feature sends through EmailDeliveryService (tracking + idempotency), which calls the
        // IEmailTransport registered by Infrastructure.
        services.AddScoped<EmailDeliveryService>();
        services.AddScoped<IEmailSender>(provider => provider.GetRequiredService<EmailDeliveryService>());
        services.AddScoped<ClubService>();
        services.AddScoped<StaffAccountService>();
        services.AddScoped<ApplicationService>();
        services.AddScoped<StaffPermissionService>();
        services.AddScoped<InterviewSlotService>();
        services.AddScoped<ScreeningService>();
        services.AddScoped<StaffApplicationService>();
        services.AddScoped<BookingService>();
        services.AddScoped<EvaluationAccess>();
        services.AddScoped<EvaluationService>();
        services.AddScoped<InterviewResultService>();
        services.AddScoped<CampaignStatsService>();
        services.AddScoped<InterviewAssignmentService>();
        services.AddScoped<CampaignService>();
        services.AddScoped<AuthService>();
        return services;
    }
}
