using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.Interfaces.Services;

namespace ClubRecruitment.Application.Services;

public sealed class DepartmentService : IDepartmentService
{
    public DepartmentService(IAppDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
    }
}
