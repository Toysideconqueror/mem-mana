using ClubRecruitment.Application.Common;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.Services;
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
        services.AddScoped<ClubService>();
        services.AddScoped<StaffAccountService>();
        services.AddScoped<ApplicationService>();
        services.AddScoped<StaffPermissionService>();
        services.AddScoped<InterviewSlotService>();
        services.AddScoped<ScreeningService>();
        services.AddScoped<InterviewAssignmentService>();
        services.AddScoped<CampaignService>();
        services.AddScoped<EmailDeliveryService>();
        services.AddScoped<IEmailSender>(provider => provider.GetRequiredService<EmailDeliveryService>());
        return services;
    }
}
