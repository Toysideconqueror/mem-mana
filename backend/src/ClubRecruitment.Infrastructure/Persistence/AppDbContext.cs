using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Domain.Common;
using ClubRecruitment.Domain.Entities.Applications;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Evaluations;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Entities.Interviews;
using ClubRecruitment.Domain.Entities.Recruitment;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ApplicantEntity = ClubRecruitment.Domain.Entities.Applications.Application;

namespace ClubRecruitment.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options), IAppDbContext
{
    public DbSet<Club> Clubs => Set<Club>();
    public DbSet<ClubUserPermission> ClubUserPermissions => Set<ClubUserPermission>();
    public DbSet<RecruitmentCampaign> RecruitmentCampaigns => Set<RecruitmentCampaign>();
    public DbSet<CampaignRound> CampaignRounds => Set<CampaignRound>();
    public DbSet<CampaignQuestion> CampaignQuestions => Set<CampaignQuestion>();
    public DbSet<CampaignQuestionOption> CampaignQuestionOptions => Set<CampaignQuestionOption>();
    public DbSet<ApplicantEntity> Applications => Set<ApplicantEntity>();
    public DbSet<ApplicationAnswer> ApplicationAnswers => Set<ApplicationAnswer>();
    public DbSet<ApplicationAccessToken> ApplicationAccessTokens => Set<ApplicationAccessToken>();
    public DbSet<RoundResult> RoundResults => Set<RoundResult>();
    public DbSet<RoundResultHistory> RoundResultHistories => Set<RoundResultHistory>();
    public DbSet<InterviewInvitation> InterviewInvitations => Set<InterviewInvitation>();
    public DbSet<InterviewSlot> InterviewSlots => Set<InterviewSlot>();
    public DbSet<InterviewAssignment> InterviewAssignments => Set<InterviewAssignment>();
    public DbSet<InterviewBooking> InterviewBookings => Set<InterviewBooking>();
    public DbSet<BookingHistory> BookingHistories => Set<BookingHistory>();
    public DbSet<EvaluationCriterion> EvaluationCriteria => Set<EvaluationCriterion>();
    public DbSet<InterviewEvaluation> InterviewEvaluations => Set<InterviewEvaluation>();
    public DbSet<EvaluationDetail> EvaluationDetails => Set<EvaluationDetail>();
    public DbSet<EvaluationViewPermission> EvaluationViewPermissions => Set<EvaluationViewPermission>();
    public DbSet<EmailDelivery> EmailDeliveries => Set<EmailDelivery>();
    public DbSet<ClubCalendarConfig> ClubCalendarConfigs => Set<ClubCalendarConfig>();
    public DbSet<CalendarSyncEvent> CalendarSyncEvents => Set<CalendarSyncEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var utcNow = DateTime.UtcNow;

        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                if (entry.Entity.Id == Guid.Empty)
                {
                    entry.Entity.Id = Guid.NewGuid();
                }

                if (entry.Entity.CreatedAtUtc == default)
                {
                    entry.Entity.CreatedAtUtc = utcNow;
                }
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAtUtc = utcNow;
            }
        }

        return base.SaveChangesAsync(cancellationToken);
    }
}
