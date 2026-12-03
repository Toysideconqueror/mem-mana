using ClubRecruitment.Application.Common;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Middleware;

/// <summary>The single error body of the API: <c>{ "code": "...", "message": "...", "details": ... }</c>.</summary>
public sealed record ApiError(string Code, string Message, object? Details = null)
{
    public static Task WriteAsync(HttpContext context, int statusCode, ApiError error)
    {
        context.Response.StatusCode = statusCode;
        return context.Response.WriteAsJsonAsync(error);
    }

    /// <summary>[ApiController] model validation → 400 VALIDATION_ERROR with field → messages in details.</summary>
    public static IActionResult FromModelState(ActionContext context)
    {
        var fields = context.ModelState
            .Where(entry => entry.Value is { Errors.Count: > 0 })
            .ToDictionary(
                entry => entry.Key,
                entry => entry.Value!.Errors.Select(e => string.IsNullOrEmpty(e.ErrorMessage) ? "Giá trị không hợp lệ." : e.ErrorMessage).ToArray());

        return new BadRequestObjectResult(new ApiError(ErrorCodes.ValidationError, "Dữ liệu gửi lên không hợp lệ.", fields));
    }
}
