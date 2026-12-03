using ClubRecruitment.Application.Common;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Applications;
using ClubRecruitment.Domain.Entities.Applications;
using ClubRecruitment.Domain.Entities.Campaigns;
using ClubRecruitment.Domain.Entities.Email;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using ApplicationEntity = ClubRecruitment.Domain.Entities.Applications.Application;

namespace ClubRecruitment.Application.Services;

public sealed class ApplicationService(
    IAppDbContext db,
    IDatabaseErrors dbErrors,
    IEmailSender emailSender,
    AppTime appTime,
    TimeProvider timeProvider,
    IConfiguration configuration,
    ILogger<ApplicationService> logger)
{
    public const string AccessTokenInvalid = "ACCESS_TOKEN_INVALID";
    public const string CampaignNotFound = "CAMPAIGN_NOT_FOUND";
    public const string CampaignClosed = "CAMPAIGN_CLOSED";
    public const string ConsentRequired = "CONSENT_REQUIRED";
    public const string DuplicateStudentId = "DUPLICATE_STUDENT_ID";
    public const string InvalidFacebookUrl = "INVALID_FACEBOOK_URL";

    /// <summary>Version of the consent sentence; bump it whenever <see cref="ConsentText"/> changes.</summary>
    public const string ConsentVersion = "2026-12-v1";

    public static string ConsentText(string clubName) =>
        $"I understand and accept the challenges and requirements of the {clubName} recruitment process.";

    public async Task<ApplicationSubmittedResponse> SubmitAsync(Guid campaignId, SubmitApplicationRequest request,
        CancellationToken cancellationToken)
    {
        if (!request.ConsentAccepted)
        {
            throw ApiException.BadRequest(ConsentRequired, "Bạn cần đánh dấu xác nhận trước khi gửi hồ sơ.");
        }

        var facebookUrl = NormalizeFacebookUrl(request.FacebookUrl);

        // Drafts are invisible to the public: a missing or draft campaign is simply "not found".
        var campaign = await db.RecruitmentCampaigns.AsNoTracking()
                           .Where(c => c.Id == campaignId && c.Status != CampaignStatus.Draft)
                           .Select(c => new { c.Id, c.Status, c.OpenAt, c.CloseAt, ClubName = c.Club.Name })
                           .FirstOrDefaultAsync(cancellationToken)
                       ?? throw ApiException.NotFound(CampaignNotFound, "Không tìm thấy đợt tuyển.");

        var now = timeProvider.GetUtcNow().UtcDateTime;
        if (campaign.Status != CampaignStatus.Published || now < campaign.OpenAt || now >= campaign.CloseAt)
        {
            throw ApiException.Conflict(CampaignClosed, "Đợt tuyển không trong thời gian nhận hồ sơ.",
                new { campaign.OpenAt, campaign.CloseAt });
        }

        var studentId = request.StudentId.Trim().ToUpperInvariant();
        if (await db.Applications.AnyAsync(a => a.CampaignId == campaignId && a.StudentId == studentId, cancellationToken))
        {
            throw DuplicateStudent();
        }

        var application = new ApplicationEntity
        {
            Id = Guid.CreateVersion7(),
            CampaignId = campaignId,
            FullName = request.FullName.Trim(),
            StudentId = studentId,
            Major = request.Major.Trim(),
            Semester = request.Semester.Trim(),
            Email = EmailAddress.Normalize(request.Email),
            PhoneNumber = request.PhoneNumber.Trim(),
            FacebookUrl = facebookUrl,
            ConsentVersion = ConsentVersion,
            ConsentText = ConsentText(campaign.ClubName),
            ConsentedAt = now,
            SubmittedAt = now
        };
        db.Applications.Add(application);

        // T9: the status link is created in the same transaction as the application.
        var (accessToken, tokenHash) = ApplicationAccessToken.Generate();
        db.ApplicationAccessTokens.Add(new ApplicationAccessToken
        {
            Id = Guid.CreateVersion7(),
            ApplicationId = application.Id,
            TokenHash = tokenHash,
            CreatedAt = now,
            ExpiresAt = now.AddDays(configuration.GetValue("App:AccessTokenDays", 180))
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (dbErrors.IsUniqueViolation(ex))
        {
            // Two submissions with the same student ID at the same moment: the unique index decides.
            throw DuplicateStudent();
        }

        await SendReceivedEmailAsync(application, campaign.ClubName, accessToken, cancellationToken);
        return new ApplicationSubmittedResponse(application.Id, application.CampaignId, application.SubmittedAt);
    }

    /// <summary>Email #1. A failure is logged and never undoes the saved application.</summary>
    private async Task SendReceivedEmailAsync(ApplicationEntity application, string clubName, string accessToken,
        CancellationToken cancellationToken)
    {
        // Fragment (#t=...): browsers never send it to any server, so it stays out of web/proxy logs.
        var statusUrl = $"{(configuration["App:PublicWebUrl"] ?? "http://localhost:3000").TrimEnd('/')}/status#t={accessToken}";
        try
        {
            await emailSender.SendAsync(new EmailMessage(
                EmailType.ApplicationReceived,
                $"application:{application.Id}:received",
                application.Email,
                $"[{clubName}] Đã nhận hồ sơ ứng tuyển",
                $"<p>Chào {System.Net.WebUtility.HtmlEncode(application.FullName)},</p>" +
                $"<p>{System.Net.WebUtility.HtmlEncode(clubName)} đã nhận hồ sơ của bạn lúc {appTime.Format(application.SubmittedAt)}.</p>" +
                $"<p>Theo dõi trạng thái hồ sơ tại: <a href=\"{statusUrl}\">{statusUrl}</a></p>" +
                "<p>Đây là liên kết riêng của bạn, vui lòng không chia sẻ cho người khác.</p>",
                application.Id),
                cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Application {ApplicationId} saved but the confirmation email failed", application.Id);
        }
    }

    /// <summary>T9: the applicant's own submission, found only by the access token (X-Access-Token).</summary>
    public async Task<MyApplicationResponse> GetMyApplicationAsync(string? accessToken, CancellationToken cancellationToken)
    {
        var applicationId = await ResolveAccessTokenAsync(accessToken, cancellationToken);
        return await db.Applications.AsNoTracking()
            .Where(a => a.Id == applicationId)
            .Select(a => new MyApplicationResponse(a.Id, a.FullName, a.StudentId, a.CampaignId, a.Campaign.Title,
                a.Campaign.Club.Name, a.SubmittedAt, ApplicantStatus.Submitted))
            .SingleAsync(cancellationToken);
    }

    /// <summary>Application id for a valid, unexpired token; otherwise 401 ACCESS_TOKEN_INVALID.</summary>
    public async Task<Guid> ResolveAccessTokenAsync(string? accessToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(accessToken) || accessToken.Length > 100)
        {
            throw InvalidToken();
        }

        var hash = ApplicationAccessToken.Hash(accessToken.Trim());
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var applicationId = await db.ApplicationAccessTokens.AsNoTracking()
            .Where(t => t.TokenHash == hash && t.ExpiresAt > now)
            .Select(t => (Guid?)t.ApplicationId)
            .FirstOrDefaultAsync(cancellationToken);

        return applicationId ?? throw InvalidToken();
    }

    private static ApiException InvalidToken() => new(401, AccessTokenInvalid,
        "Liên kết tra cứu không hợp lệ hoặc đã hết hạn.");

    private static string NormalizeFacebookUrl(string value)
    {
        if (Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri)
            && uri.Scheme is "http" or "https"
            && (uri.Host.Equals("facebook.com", StringComparison.OrdinalIgnoreCase)
                || uri.Host.EndsWith(".facebook.com", StringComparison.OrdinalIgnoreCase)
                || uri.Host.Equals("fb.com", StringComparison.OrdinalIgnoreCase)
                || uri.Host.Equals("fb.me", StringComparison.OrdinalIgnoreCase))
            && uri.AbsolutePath.Length > 1)
        {
            return uri.ToString();
        }

        throw ApiException.BadRequest(InvalidFacebookUrl, "Link Facebook không hợp lệ.",
            new Dictionary<string, string[]> { ["FacebookUrl"] = ["Nhập link trang Facebook cá nhân, ví dụ https://facebook.com/ten.ban."] });
    }

    private static ApiException DuplicateStudent() =>
        ApiException.Conflict(DuplicateStudentId, "MSSV này đã nộp hồ sơ trong đợt tuyển.");
}
