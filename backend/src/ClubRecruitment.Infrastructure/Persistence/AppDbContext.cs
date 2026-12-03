using System.Text.Json;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Clubs;
using ClubRecruitment.Application.DTOs.Screening;
using ClubRecruitment.Application.DTOs.Slots;
using ClubRecruitment.Application.DTOs.Staff;
using ClubRecruitment.Application.DTOs.StaffPermissions;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.Applications;
using ClubRecruitment.Domain.Entities.Assignments;
using ClubRecruitment.Domain.Entities.Campaigns;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Email;
using ClubRecruitment.Domain.Entities.Screening;
using ClubRecruitment.Domain.Entities.Slots;
using ClubRecruitment.Domain.Entities.Staff;
using ClubRecruitment.Domain.Entities.StaffPermissions;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using ApplicationEntity = ClubRecruitment.Domain.Entities.Applications.Application;

namespace ClubRecruitment.Infrastructure.Persistence;

/// <summary>
/// Identity user tables only (AspNetUsers, UserLogins for Google, UserClaims, UserTokens): no Identity
/// roles, because staff roles are per club (ClubUserPermission, T4).
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityUserContext<StaffUser, Guid>(options), IAppDbContext
{
    public DbSet<Club> Clubs => Set<Club>();
    public DbSet<RecruitmentCampaign> RecruitmentCampaigns => Set<RecruitmentCampaign>();
    public DbSet<CampaignRound> CampaignRounds => Set<CampaignRound>();
    public DbSet<ApplicationEntity> Applications => Set<ApplicationEntity>();
    public DbSet<ApplicationAccessToken> ApplicationAccessTokens => Set<ApplicationAccessToken>();
    public DbSet<ClubUserPermission> ClubUserPermissions => Set<ClubUserPermission>();
    public DbSet<InterviewSlot> InterviewSlots => Set<InterviewSlot>();
    public DbSet<RoundResult> RoundResults => Set<RoundResult>();
    public DbSet<RoundResultHistory> RoundResultHistories => Set<RoundResultHistory>();
    public DbSet<InterviewInvitation> InterviewInvitations => Set<InterviewInvitation>();
    public DbSet<InterviewAssignment> InterviewAssignments => Set<InterviewAssignment>();
    public DbSet<EmailDelivery> EmailDeliveries => Set<EmailDelivery>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // One IEntityTypeConfiguration per entity in Persistence/Configurations, so two people adding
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
