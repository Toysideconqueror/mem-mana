using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.Interfaces.Services;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Infrastructure.Persistence;

namespace ClubRecruitment.API.Configuration;

public static class DependencyInjection
{
    public static IServiceCollection AddClubRecruitmentServices(this IServiceCollection services)
    {
        services.AddScoped<IAppDbContext, AppDbContext>();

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
