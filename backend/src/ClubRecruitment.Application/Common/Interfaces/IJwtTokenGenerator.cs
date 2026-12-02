using ClubRecruitment.Domain.Entities.Identity;

namespace ClubRecruitment.Application.Common.Interfaces;

public interface IJwtTokenGenerator
{
    string GenerateToken(User user);
}
