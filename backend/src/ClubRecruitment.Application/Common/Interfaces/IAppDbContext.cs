using ClubRecruitment.Domain.Entities.Applications;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Evaluations;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Entities.Interviews;
using ClubRecruitment.Domain.Entities.Recruitment;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using ApplicantEntity = ClubRecruitment.Domain.Entities.Applications.Application;

namespace ClubRecruitment.Application.Common.Interfaces;

public interface IAppDbContext
{
    DbSet<Club> Clubs { get; }
    DbSet<AppUser> Users { get; }
    DbSet<ClubUserPermission> ClubUserPermissions { get; }
    DbSet<RecruitmentCampaign> RecruitmentCampaigns { get; }
    DbSet<CampaignRound> CampaignRounds { get; }
    DbSet<CampaignQuestion> CampaignQuestions { get; }
    DbSet<CampaignQuestionOption> CampaignQuestionOptions { get; }
    DbSet<ApplicantEntity> Applications { get; }
    DbSet<ApplicationAnswer> ApplicationAnswers { get; }
    DbSet<ApplicationAccessToken> ApplicationAccessTokens { get; }
    DbSet<RoundResult> RoundResults { get; }
    DbSet<RoundResultHistory> RoundResultHistories { get; }
    DbSet<InterviewInvitation> InterviewInvitations { get; }
    DbSet<InterviewSlot> InterviewSlots { get; }
    DbSet<InterviewAssignment> InterviewAssignments { get; }
    DbSet<InterviewBooking> InterviewBookings { get; }
    DbSet<BookingHistory> BookingHistories { get; }
    DbSet<EvaluationCriterion> EvaluationCriteria { get; }
    DbSet<InterviewEvaluation> InterviewEvaluations { get; }
    DbSet<EvaluationDetail> EvaluationDetails { get; }
    DbSet<EvaluationViewPermission> EvaluationViewPermissions { get; }
    DbSet<EmailDelivery> EmailDeliveries { get; }
    DbSet<ClubCalendarConfig> ClubCalendarConfigs { get; }
    DbSet<CalendarSyncEvent> CalendarSyncEvents { get; }
    DatabaseFacade Database { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
