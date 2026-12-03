using ClubRecruitment.Application.Common;

namespace ClubRecruitment.API.Middleware;

/// <summary>Turns every exception into the standard <see cref="ApiError"/> body.</summary>
public sealed class ErrorHandlingMiddleware(RequestDelegate next, ILogger<ErrorHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (ApiException ex) when (!context.Response.HasStarted)
        {
            await ApiError.WriteAsync(context, ex.StatusCode, new ApiError(ex.Code, ex.Message, ex.Details));
        }
        catch (Exception ex) when (!context.Response.HasStarted && !context.RequestAborted.IsCancellationRequested)
        {
            // Log the exception, never the request: URLs and headers can carry applicant access tokens.
            logger.LogError(ex, "Unhandled exception for {Method} {Endpoint}", context.Request.Method,
                context.GetEndpoint()?.DisplayName ?? "unknown endpoint");
            await ApiError.WriteAsync(context, StatusCodes.Status500InternalServerError,
                new ApiError(ErrorCodes.InternalError, "Đã có lỗi không mong muốn. Vui lòng thử lại sau."));
        }
    }

    /// <summary>Gives empty 401/403/404/405 responses (no endpoint, auth challenge) the same JSON body.</summary>
    public static async Task WriteEmptyStatusAsync(Microsoft.AspNetCore.Diagnostics.StatusCodeContext statusContext)
    {
        var context = statusContext.HttpContext;
        var error = context.Response.StatusCode switch
        {
            401 => new ApiError(ErrorCodes.Unauthorized, "Bạn cần đăng nhập."),
            403 => new ApiError(ErrorCodes.Forbidden, "Bạn không có quyền thực hiện thao tác này."),
            404 => new ApiError(ErrorCodes.NotFound, "Không tìm thấy tài nguyên."),
            405 => new ApiError(ErrorCodes.MethodNotAllowed, "Phương thức không được hỗ trợ."),
            _ => null
        };

        if (error is not null)
        {
            await ApiError.WriteAsync(context, context.Response.StatusCode, error);
        }
    }
}
