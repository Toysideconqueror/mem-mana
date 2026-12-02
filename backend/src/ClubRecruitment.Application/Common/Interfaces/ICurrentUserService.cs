using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Application.Common.Interfaces;

public interface ICurrentUserService
{
    Guid UserId { get; }
    UserRole Role { get; }
    Guid? ClubId { get; }
    bool IsAuthenticated { get; }
}
