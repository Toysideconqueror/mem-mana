namespace ClubRecruitment.Application.Common;

/// <summary>
/// A business error with a stable code the frontend can switch on, e.g. CAMPAIGN_CLOSED, SLOT_FULL.
/// Written to the client as <c>{ "code", "message", "details" }</c> by <see cref="ErrorHandlingMiddleware"/>.
/// </summary>
public class ApiException(int statusCode, string code, string message, object? details = null) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public string Code { get; } = code;
    public object? Details { get; } = details;

    public static ApiException BadRequest(string code, string message, object? details = null) => new(400, code, message, details);
    public static ApiException Unauthorized(string message = "Bạn cần đăng nhập.") => new(401, ErrorCodes.Unauthorized, message);
    public static ApiException Forbidden(string code, string message) => new(403, code, message);
    public static ApiException NotFound(string code, string message) => new(404, code, message);
    public static ApiException Conflict(string code, string message, object? details = null) => new(409, code, message, details);
}

/// <summary>Error codes shared by the whole API. Feature-specific codes live next to their feature.</summary>
public static class ErrorCodes
{
    public const string ValidationError = "VALIDATION_ERROR";
    public const string Unauthorized = "UNAUTHORIZED";
    public const string Forbidden = "FORBIDDEN";
    public const string NotFound = "NOT_FOUND";
    public const string MethodNotAllowed = "METHOD_NOT_ALLOWED";
    public const string InternalError = "INTERNAL_ERROR";
}
