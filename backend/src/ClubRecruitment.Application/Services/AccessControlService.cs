using System.Net.Mail;
using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.Common.Utilities;
using ClubRecruitment.Application.DTOs.AccessControl;
using ClubRecruitment.Application.Interfaces.Services;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.Application.Services;

public sealed class AccessControlService(
    IAppDbContext dbContext,
    ICurrentUserContext currentUserContext) : IAccessControlService
{
    public async Task<ClubPermissionResponse> GrantClubPermissionAsync(
        GrantClubPermissionRequest request,
        CancellationToken cancellationToken = default)
    {
        var actor = await StaffPermissionGuard.RequireActiveStaffAsync(dbContext, currentUserContext, cancellationToken);

        var clubExists = await dbContext.Clubs
            .AsNoTracking()
            .AnyAsync(c => c.Id == request.ClubId && c.IsActive, cancellationToken);
        if (!clubExists)
        {
            throw new NotFoundException("Club not found.", "CLUB_NOT_FOUND");
        }

        if (!Enum.IsDefined(request.Role))
        {
            throw new BadRequestException("Invalid club role.", "INVALID_CLUB_ROLE");
        }

        if (request.Role == ClubRole.CLUB_MANAGER)
        {
            if (!actor.IsSystemAdmin)
            {
                throw new ForbiddenException("Only system administrators can grant CLUB_MANAGER.", "SYSTEM_ADMIN_REQUIRED");
            }
        }
        else
        {
            await StaffPermissionGuard.RequireClubRoleAsync(
                dbContext,
                currentUserContext,
                request.ClubId,
                [ClubRole.CLUB_MANAGER],
                cancellationToken);
        }

        var trimmedEmail = request.Email?.Trim() ?? string.Empty;
        if (!MailAddress.TryCreate(trimmedEmail, out _))
        {
            throw new BadRequestException("Invalid email format.", "INVALID_EMAIL");
        }

        var normalizedEmail = StaffPermissionGuard.NormalizeEmail(trimmedEmail);

        var existingActive = await dbContext.ClubUserPermissions
            .AsNoTracking()
            .AnyAsync(
                p => p.ClubId == request.ClubId
                    && p.NormalizedEmail == normalizedEmail
                    && p.Role == request.Role
                    && p.Status == ClubPermissionStatus.ACTIVE,
                cancellationToken);

        if (existingActive)
        {
            throw new ConflictException("Active permission for this Gmail and role already exists.", "PERMISSION_ALREADY_EXISTS");
        }

        var existingUser = await dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);

        var permission = new ClubUserPermission
        {
            ClubId = request.ClubId,
            UserId = existingUser?.Id,
            Email = trimmedEmail.ToLowerInvariant(),
            NormalizedEmail = normalizedEmail,
            Role = request.Role,
            Status = ClubPermissionStatus.ACTIVE,
            GrantedByUserId = actor.Id,
            GrantedAtUtc = DateTime.UtcNow
        };

        dbContext.ClubUserPermissions.Add(permission);
        await dbContext.SaveChangesAsync(cancellationToken);

        return MapToResponse(permission);
    }

    public async Task<ClubPermissionResponse> RevokeClubPermissionAsync(
        Guid permissionId,
        CancellationToken cancellationToken = default)
    {
        var actor = await StaffPermissionGuard.RequireActiveStaffAsync(dbContext, currentUserContext, cancellationToken);

        var permission = await dbContext.ClubUserPermissions
            .FirstOrDefaultAsync(p => p.Id == permissionId, cancellationToken)
            ?? throw new NotFoundException("Permission not found.", "PERMISSION_NOT_FOUND");

        if (permission.Role == ClubRole.CLUB_MANAGER)
        {
            if (!actor.IsSystemAdmin)
            {
                throw new ForbiddenException("Only system administrators can revoke CLUB_MANAGER.", "SYSTEM_ADMIN_REQUIRED");
            }
        }
        else
        {
            await StaffPermissionGuard.RequireClubRoleAsync(
                dbContext,
                currentUserContext,
                permission.ClubId,
                [ClubRole.CLUB_MANAGER],
                cancellationToken);
        }

        if (permission.Status == ClubPermissionStatus.REVOKED)
        {
            return MapToResponse(permission);
        }

        permission.Status = ClubPermissionStatus.REVOKED;
        permission.RevokedByUserId = actor.Id;
        permission.RevokedAtUtc = DateTime.UtcNow;

        await dbContext.SaveChangesAsync(cancellationToken);
        return MapToResponse(permission);
    }

    public async Task<IReadOnlyList<ClubPermissionResponse>> GetClubPermissionsAsync(
        Guid clubId,
        CancellationToken cancellationToken = default)
    {
        await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            clubId,
            [ClubRole.CLUB_MANAGER],
            cancellationToken);

        return await dbContext.ClubUserPermissions
            .AsNoTracking()
            .Where(p => p.ClubId == clubId)
            .OrderByDescending(p => p.Status == ClubPermissionStatus.ACTIVE)
            .ThenByDescending(p => p.GrantedAtUtc)
            .Select(p => new ClubPermissionResponse(
                p.Id,
                p.ClubId,
                p.UserId,
                p.Email,
                p.NormalizedEmail,
                p.Role,
                p.Status,
                p.GrantedByUserId,
                p.GrantedAtUtc,
                p.RevokedByUserId,
                p.RevokedAtUtc))
            .ToListAsync(cancellationToken);
    }

    private static ClubPermissionResponse MapToResponse(ClubUserPermission p) => new(
        p.Id,
        p.ClubId,
        p.UserId,
        p.Email,
        p.NormalizedEmail,
        p.Role,
        p.Status,
        p.GrantedByUserId,
        p.GrantedAtUtc,
        p.RevokedByUserId,
        p.RevokedAtUtc);
}
