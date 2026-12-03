using ClubRecruitment.Application.DTOs.Applications;
using ClubRecruitment.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

/// <summary>
/// Applicant status page API. The token comes only in the X-Access-Token header (the web app reads it
/// from the URL fragment), never in the URL, so it does not appear in server or proxy logs.
/// </summary>
[ApiController]
[Route("api/public/my-application")]
public sealed class MyApplicationController(ApplicationService applications) : ControllerBase
{
    public const string AccessTokenHeader = "X-Access-Token";

    [HttpGet]
    public Task<MyApplicationResponse> Get([FromHeader(Name = AccessTokenHeader)] string? accessToken,
        CancellationToken cancellationToken) =>
        applications.GetMyApplicationAsync(accessToken, cancellationToken);
}
