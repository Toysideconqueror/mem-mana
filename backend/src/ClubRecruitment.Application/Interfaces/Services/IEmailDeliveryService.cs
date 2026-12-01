using ClubRecruitment.Application.DTOs.EmailDeliveries;
using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Application.Interfaces.Services;

public interface IEmailDeliveryService
{
    Task<IReadOnlyList<EmailDeliveryResponse>> GetClubDeliveriesAsync(
        Guid clubId,
        EmailDeliveryStatus? status = null,
        CancellationToken cancellationToken = default);

    Task<EmailDeliveryResponse> RetryDeliveryAsync(
        Guid emailDeliveryId,
        CancellationToken cancellationToken = default);
}
