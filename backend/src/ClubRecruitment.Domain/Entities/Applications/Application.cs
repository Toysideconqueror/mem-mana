using ClubRecruitment.Domain.Common;
using ClubRecruitment.Domain.Entities.Recruitment;

namespace ClubRecruitment.Domain.Entities.Applications;

public sealed class Application : BaseEntity
{
    public Guid CampaignId { get; set; }
    public RecruitmentCampaign? Campaign { get; set; }

    public string FullName { get; set; } = string.Empty;
    public string StudentCode { get; set; } = string.Empty;
    public string NormalizedStudentCode { get; set; } = string.Empty;
    public string Major { get; set; } = string.Empty;
    public string Semester { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string NormalizedEmail { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string FacebookUrl { get; set; } = string.Empty;

    public string AcceptedTermsText { get; set; } = string.Empty;
    public string TermsVersion { get; set; } = string.Empty;
    public DateTime AcceptedTermsAtUtc { get; set; }
    public DateTime SubmittedAtUtc { get; set; }

    public ICollection<ApplicationAnswer> Answers { get; set; } = new List<ApplicationAnswer>();
}
