using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Utilities;

namespace ClubRecruitment.UnitTests;

public class FoundationTests
{
    [Fact]
    public void AppExceptions_ExposeStableErrorCodesAndStatusCodes()
    {
        var bad = new BadRequestException("Invalid input", "INVALID_INPUT");
        var unauth = new UnauthorizedException("Not logged in");
        var forbidden = new ForbiddenException("Access denied");
        var missing = new NotFoundException("Club not found", "CLUB_NOT_FOUND");
        var conflict = new ConflictException("Duplicate student code", "DUPLICATE_STUDENT_CODE");

        Assert.Equal(400, bad.StatusCode);
        Assert.Equal("INVALID_INPUT", bad.ErrorCode);

        Assert.Equal(401, unauth.StatusCode);
        Assert.Equal("UNAUTHORIZED", unauth.ErrorCode);

        Assert.Equal(403, forbidden.StatusCode);
        Assert.Equal("FORBIDDEN", forbidden.ErrorCode);

        Assert.Equal(404, missing.StatusCode);
        Assert.Equal("CLUB_NOT_FOUND", missing.ErrorCode);

        Assert.Equal(409, conflict.StatusCode);
        Assert.Equal("DUPLICATE_STUDENT_CODE", conflict.ErrorCode);
    }

    [Fact]
    public void TimeZoneHelper_ConvertsUtcToConfiguredTimeZone()
    {
        var utc = new DateTime(2026, 9, 1, 2, 30, 0, DateTimeKind.Utc);
        var vnOffset = TimeZoneHelper.ToConfiguredOffset(utc, "Asia/Ho_Chi_Minh");

        Assert.Equal(TimeSpan.FromHours(7), vnOffset.Offset);
        Assert.Equal(9, vnOffset.Hour);
        Assert.Equal(30, vnOffset.Minute);
    }
}
