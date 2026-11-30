using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.Interfaces.Services;

namespace ClubRecruitment.Application.Services;

public sealed class AccessControlService : IAccessControlService
{
    public AccessControlService(IAppDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
    }
}
