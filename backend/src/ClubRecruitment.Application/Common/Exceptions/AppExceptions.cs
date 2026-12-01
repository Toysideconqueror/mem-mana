namespace ClubRecruitment.Application.Common.Exceptions;

public abstract class AppException(string message, int statusCode, string errorCode) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public string ErrorCode { get; } = errorCode;
}

public sealed class BadRequestException(string message, string errorCode = "BAD_REQUEST")
    : AppException(message, 400, errorCode);

public sealed class UnauthorizedException(string message, string errorCode = "UNAUTHORIZED")
    : AppException(message, 401, errorCode);

public sealed class ForbiddenException(string message, string errorCode = "FORBIDDEN")
    : AppException(message, 403, errorCode);

public sealed class NotFoundException(string message, string errorCode = "NOT_FOUND")
    : AppException(message, 404, errorCode);

public sealed class ConflictException(string message, string errorCode = "CONFLICT")
    : AppException(message, 409, errorCode);
