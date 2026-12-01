using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.Common.Utilities;
using ClubRecruitment.Application.DTOs.Clubs;
using ClubRecruitment.Application.Interfaces.Services;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.Application.Services;

public sealed class ClubService(
    IAppDbContext dbContext,
    ICurrentUserContext? currentUserContext = null) : IClubService
{
    public async Task<IReadOnlyList<ClubSummaryResponse>> GetPublicClubsAsync(CancellationToken cancellationToken = default)
    {
        return await dbContext.Clubs
            .AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.Name)
            .Select(c => new ClubSummaryResponse(
                c.Id,
                c.Slug,
                c.Name,
                c.ShortDescription,
                c.ContactEmail))
            .ToListAsync(cancellationToken);
    }

    public async Task<ClubDetailResponse> GetPublicClubByIdAsync(Guid clubId, CancellationToken cancellationToken = default)
    {
        var club = await dbContext.Clubs
            .AsNoTracking()
            .Where(c => c.Id == clubId && c.IsActive)
            .Select(c => new ClubDetailResponse(
                c.Id,
                c.Slug,
                c.Name,
                c.ShortDescription,
                c.Description,
                c.ContactEmail,
                c.CreatedAtUtc))
            .FirstOrDefaultAsync(cancellationToken);

        return club ?? throw new NotFoundException("Club not found.", "CLUB_NOT_FOUND");
    }

    public async Task<ClubDetailResponse> CreateClubAsync(CreateClubRequest request, CancellationToken cancellationToken = default)
    {
        EnsureCurrentUserContext();
        await StaffPermissionGuard.RequireSystemAdminAsync(dbContext, currentUserContext!, cancellationToken);

        var slug = request.Slug.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(slug) || string.IsNullOrWhiteSpace(request.Name))
        {
            throw new BadRequestException("Club slug and name are required.", "INVALID_CLUB_DATA");
        }

        var duplicateSlug = await dbContext.Clubs.AsNoTracking().AnyAsync(c => c.Slug == slug, cancellationToken);
        if (duplicateSlug)
        {
            throw new ConflictException("Club slug already exists.", "CLUB_SLUG_EXISTS");
        }

        var club = new Club
        {
            Slug = slug,
            Name = request.Name.Trim(),
            ShortDescription = request.ShortDescription?.Trim(),
            Description = request.Description?.Trim(),
            ContactEmail = request.ContactEmail?.Trim().ToLowerInvariant(),
            IsActive = true
        };

        dbContext.Clubs.Add(club);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new ClubDetailResponse(
            club.Id,
            club.Slug,
            club.Name,
            club.ShortDescription,
            club.Description,
            club.ContactEmail,
            club.CreatedAtUtc);
    }

    public async Task<ClubDetailResponse> UpdateClubAsync(Guid clubId, UpdateClubRequest request, CancellationToken cancellationToken = default)
    {
        EnsureCurrentUserContext();
        await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext!,
            clubId,
            [ClubRole.CLUB_MANAGER],
            cancellationToken);

        var club = await dbContext.Clubs.FirstOrDefaultAsync(c => c.Id == clubId, cancellationToken)
            ?? throw new NotFoundException("Club not found.", "CLUB_NOT_FOUND");

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw new BadRequestException("Club name is required.", "INVALID_CLUB_DATA");
        }

        club.Name = request.Name.Trim();
        club.ShortDescription = request.ShortDescription?.Trim();
        club.Description = request.Description?.Trim();
        club.ContactEmail = request.ContactEmail?.Trim().ToLowerInvariant();
        club.IsActive = request.IsActive;

        await dbContext.SaveChangesAsync(cancellationToken);

        return new ClubDetailResponse(
            club.Id,
            club.Slug,
            club.Name,
            club.ShortDescription,
            club.Description,
            club.ContactEmail,
            club.CreatedAtUtc);
    }

    private void EnsureCurrentUserContext()
    {
        if (currentUserContext is null)
        {
            throw new UnauthorizedException("Authentication is required.", "UNAUTHENTICATED");
        }
    }
}
