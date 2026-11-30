using ClubRecruitment.Application.Common.Exceptions;

namespace ClubRecruitment.UnitTests;

public class SmokeTests
{
    [Fact]
    public void AppExceptions_HaveExpectedStatusCodes()
    {
        Assert.Equal(400, new BadRequestException("bad").StatusCode);
        Assert.Equal(401, new UnauthorizedException("unauth").StatusCode);
        Assert.Equal(403, new ForbiddenException("forbidden").StatusCode);
        Assert.Equal(404, new NotFoundException("missing").StatusCode);
        Assert.Equal(409, new ConflictException("conflict").StatusCode);
    }
}
