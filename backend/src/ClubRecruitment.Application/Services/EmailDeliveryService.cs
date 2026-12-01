using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.Common.Utilities;
using ClubRecruitment.Application.DTOs.EmailDeliveries;
using ClubRecruitment.Application.Interfaces.Services;
using ClubRecruitment.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.Application.Services;

public sealed class EmailDeliveryService(
    IAppDbContext dbContext,
    ICurrentUserContext currentUserContext,
    IApplicantEmailService emailService) : IEmailDeliveryService
{
    public async Task<IReadOnlyList<EmailDeliveryResponse>> GetClubDeliveriesAsync(
        Guid clubId,
        EmailDeliveryStatus? status = null,
        CancellationToken cancellationToken = default)
    {
        await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            clubId,
            [ClubRole.CLUB_MANAGER, ClubRole.RECRUITER],
            cancellationToken);

        var query = dbContext.EmailDeliveries
            .AsNoTracking()
            .Where(d => d.ClubId == clubId);

        if (status.HasValue)
        {
            query = query.Where(d => d.Status == status.Value);
        }

        return await query
            .OrderByDescending(d => d.CreatedAtUtc)
            .Select(d => new EmailDeliveryResponse(
                d.Id,
                d.ClubId,
                d.ApplicationId,
                d.RecipientEmail,
                d.Subject,
                d.TemplateType,
                d.Status,
                d.AttemptCount,
                d.LastAttemptAtUtc,
                d.SentAtUtc,
                d.LastError))
            .ToListAsync(cancellationToken);
    }

    public async Task<EmailDeliveryResponse> RetryDeliveryAsync(
        Guid emailDeliveryId,
        CancellationToken cancellationToken = default)
    {
        var delivery = await dbContext.EmailDeliveries
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == emailDeliveryId, cancellationToken)
            ?? throw new NotFoundException("Email delivery record not found.", "EMAIL_DELIVERY_NOT_FOUND");

        await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            delivery.ClubId,
            [ClubRole.CLUB_MANAGER, ClubRole.RECRUITER],
            cancellationToken);

        await emailService.RetryStoredDeliveryAsync(emailDeliveryId, cancellationToken);

        var updated = await dbContext.EmailDeliveries
            .AsNoTracking()
            .FirstAsync(d => d.Id == emailDeliveryId, cancellationToken);

        return new EmailDeliveryResponse(
            updated.Id,
            updated.ClubId,
            updated.ApplicationId,
            updated.RecipientEmail,
            updated.Subject,
            updated.TemplateType,
            updated.Status,
            updated.AttemptCount,
            updated.LastAttemptAtUtc,
            updated.SentAtUtc,
            updated.LastError);
    }
}
