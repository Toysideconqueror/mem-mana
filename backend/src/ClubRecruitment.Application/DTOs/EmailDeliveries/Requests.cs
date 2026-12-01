using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Application.DTOs.EmailDeliveries;

public sealed record FilterEmailDeliveriesRequest(
    EmailDeliveryStatus? Status = null);
