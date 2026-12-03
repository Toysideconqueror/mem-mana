using ClubRecruitment.Domain.Entities.Applications;
using ClubRecruitment.Domain.Entities.Assignments;
using ClubRecruitment.Domain.Entities.Bookings;
using ClubRecruitment.Domain.Entities.Campaigns;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.EmailDeliveries;
using ClubRecruitment.Domain.Entities.Evaluations;
using ClubRecruitment.Domain.Entities.Screening;
using ClubRecruitment.Domain.Entities.Slots;
using ClubRecruitment.Domain.Entities.Staff;
using ClubRecruitment.Domain.Entities.StaffPermissions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Infrastructure;
using ApplicationEntity = ClubRecruitment.Domain.Entities.Applications.Application;

namespace ClubRecruitment.Application.Common.Interfaces;

/// <summary>
/// The database as the use cases see it. Implemented by Infrastructure's AppDbContext (PostgreSQL), so
/// services never depend on the provider. Raw SQL and transactions go through <see cref="Database"/>.
/// </summary>
public interface IAppDbContext
{
    DbSet<StaffUser> Users { get; }
    DbSet<Club> Clubs { get; }
    DbSet<RecruitmentCampaign> RecruitmentCampaigns { get; }
    DbSet<CampaignRound> CampaignRounds { get; }
    DbSet<ApplicationEntity> Applications { get; }
    DbSet<ApplicationAccessToken> ApplicationAccessTokens { get; }
    DbSet<ClubUserPermission> ClubUserPermissions { get; }
    DbSet<InterviewSlot> InterviewSlots { get; }
    DbSet<RoundResult> RoundResults { get; }
    DbSet<RoundResultHistory> RoundResultHistories { get; }
    DbSet<InterviewInvitation> InterviewInvitations { get; }
    DbSet<InterviewAssignment> InterviewAssignments { get; }
    DbSet<EmailDelivery> EmailDeliveries { get; }
    DbSet<InterviewBooking> InterviewBookings { get; }
    DbSet<BookingHistory> BookingHistories { get; }
    DbSet<EvaluationCriterion> EvaluationCriteria { get; }
    DbSet<InterviewEvaluation> InterviewEvaluations { get; }
    DbSet<EvaluationDetail> EvaluationDetails { get; }
    DbSet<EvaluationViewPermission> EvaluationViewPermissions { get; }

    DatabaseFacade Database { get; }

    ChangeTracker ChangeTracker { get; }

    /// <summary>Applications whose name, student id or email contains <paramref name="search"/>, ignoring case
    /// (PostgreSQL ILIKE; the pattern syntax is provider-specific, so it stays in Infrastructure).</summary>
    IQueryable<ApplicationEntity> WhereMatches(IQueryable<ApplicationEntity> query, string search);

    EntityEntry<TEntity> Entry<TEntity>(TEntity entity) where TEntity : class;

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
