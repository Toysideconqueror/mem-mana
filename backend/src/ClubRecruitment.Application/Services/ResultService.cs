using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.Interfaces.Services;

namespace ClubRecruitment.Application.Services;

public sealed class ResultService : IResultService
{
    public ResultService(IAppDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
    }
}
