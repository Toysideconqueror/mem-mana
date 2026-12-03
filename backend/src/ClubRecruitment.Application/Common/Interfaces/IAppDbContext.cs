using ClubRecruitment.Domain.Entities.Applications;
using ClubRecruitment.Domain.Entities.Assignments;
using ClubRecruitment.Domain.Entities.Campaigns;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Email;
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

    DatabaseFacade Database { get; }

    EntityEntry<TEntity> Entry<TEntity>(TEntity entity) where TEntity : class;

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
