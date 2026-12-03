using System.Text.Json;
using ClubPass.Api.Features.Applications;
using ClubPass.Api.Features.Assignments;
using ClubPass.Api.Features.Bookings;
using ClubPass.Api.Features.Campaigns;
using ClubPass.Api.Features.Clubs;
using ClubPass.Api.Features.EmailDeliveries;
using ClubPass.Api.Features.Evaluations;
using ClubPass.Api.Features.Screening;
using ClubPass.Api.Features.Slots;
using ClubPass.Api.Features.Staff;
using ClubPass.Api.Features.StaffPermissions;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace ClubPass.Api.Infrastructure.Persistence;

/// <summary>
/// Identity user tables only (AspNetUsers, UserLogins for Google, UserClaims, UserTokens): no Identity
/// roles, because staff roles are per club (ClubUserPermission, T4).
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityUserContext<StaffUser, Guid>(options)
{
    public DbSet<Club> Clubs => Set<Club>();
    public DbSet<RecruitmentCampaign> RecruitmentCampaigns => Set<RecruitmentCampaign>();
    public DbSet<CampaignRound> CampaignRounds => Set<CampaignRound>();
    public DbSet<Application> Applications => Set<Application>();
    public DbSet<ApplicationAccessToken> ApplicationAccessTokens => Set<ApplicationAccessToken>();
    public DbSet<ClubUserPermission> ClubUserPermissions => Set<ClubUserPermission>();
    public DbSet<InterviewSlot> InterviewSlots => Set<InterviewSlot>();
    public DbSet<RoundResult> RoundResults => Set<RoundResult>();
    public DbSet<RoundResultHistory> RoundResultHistories => Set<RoundResultHistory>();
    public DbSet<InterviewInvitation> InterviewInvitations => Set<InterviewInvitation>();
    public DbSet<InterviewAssignment> InterviewAssignments => Set<InterviewAssignment>();
    public DbSet<EmailDelivery> EmailDeliveries => Set<EmailDelivery>();
    public DbSet<InterviewBooking> InterviewBookings => Set<InterviewBooking>();
    public DbSet<BookingHistory> BookingHistories => Set<BookingHistory>();
    public DbSet<EvaluationCriterion> EvaluationCriteria => Set<EvaluationCriterion>();
    public DbSet<InterviewEvaluation> InterviewEvaluations => Set<InterviewEvaluation>();
    public DbSet<EvaluationDetail> EvaluationDetails => Set<EvaluationDetail>();
    public DbSet<EvaluationViewPermission> EvaluationViewPermissions => Set<EvaluationViewPermission>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Each feature keeps its own IEntityTypeConfiguration next to its entity, so two people adding
        // tables never edit the same lines here.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Enums are stored as the same UPPER_SNAKE text the API returns (SCREENING, CLUB_MANAGER...).
        foreach (var property in modelBuilder.Model.GetEntityTypes().SelectMany(type => type.GetProperties()))
        {
            var enumType = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
            if (enumType.IsEnum)
            {
                property.SetValueConverter((ValueConverter)Activator.CreateInstance(
                    typeof(UpperSnakeEnumConverter<>).MakeGenericType(enumType))!);
                property.SetMaxLength(32);
            }
        }
    }
}

public sealed class UpperSnakeEnumConverter<TEnum>() : ValueConverter<TEnum, string>(
    value => JsonNamingPolicy.SnakeCaseUpper.ConvertName(value.ToString()),
    text => Enum.Parse<TEnum>(text.Replace("_", string.Empty), ignoreCase: true))
    where TEnum : struct, Enum;
