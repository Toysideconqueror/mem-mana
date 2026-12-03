using ClubPass.Api.Common;
using ClubPass.Api.Features.Campaigns;
using ClubPass.Api.Infrastructure.Email;
using ClubPass.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ClubPass.Api.Features.Applications;

public sealed class ApplicationService(
    AppDbContext db,
    IEmailSender emailSender,
    AppTime appTime,
    TimeProvider timeProvider,
    ILogger<ApplicationService> logger)
{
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

        var application = new Application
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

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Two submissions with the same student ID at the same moment: the unique index decides.
            throw DuplicateStudent();
        }

        await SendReceivedEmailAsync(application, campaign.ClubName, cancellationToken);
        return new ApplicationSubmittedResponse(application.Id, application.CampaignId, application.SubmittedAt);
    }

    /// <summary>Email #1. A failure is logged and never undoes the saved application.</summary>
    private async Task SendReceivedEmailAsync(Application application, string clubName, CancellationToken cancellationToken)
    {
        try
        {
            await emailSender.SendAsync(new EmailMessage(
                EmailType.ApplicationReceived,
                $"application:{application.Id}:received",
                application.Email,
                $"[{clubName}] Đã nhận hồ sơ ứng tuyển",
                $"<p>Chào {System.Net.WebUtility.HtmlEncode(application.FullName)},</p>" +
                $"<p>{System.Net.WebUtility.HtmlEncode(clubName)} đã nhận hồ sơ của bạn lúc {appTime.Format(application.SubmittedAt)}.</p>"),
                cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Application {ApplicationId} saved but the confirmation email failed", application.Id);
        }
    }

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
