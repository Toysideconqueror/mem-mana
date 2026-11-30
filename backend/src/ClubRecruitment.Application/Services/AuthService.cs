using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.Interfaces.Services;

namespace ClubRecruitment.Application.Services;

public sealed class AuthService : IAuthService
{
    public AuthService(IAppDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
    }
}
