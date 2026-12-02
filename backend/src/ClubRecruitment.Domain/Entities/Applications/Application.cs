using ClubRecruitment.Domain.Common;
using ClubRecruitment.Domain.Entities.Evaluations;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Entities.Interviews;
using ClubRecruitment.Domain.Entities.Recruitment;
using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Domain.Entities.Applications;

public sealed class Application : BaseEntity
{
    public Guid CampaignId { get; set; }
    public Guid ApplicantId { get; set; }
    public string Motivation { get; set; } = string.Empty;
    public string? PortfolioUrl { get; set; }
    public ApplicationStatus Status { get; set; } = ApplicationStatus.Submitted;

    public Campaign Campaign { get; set; } = null!;
    public User Applicant { get; set; } = null!;
    public ICollection<Booking> Bookings { get; set; } = [];
    public ICollection<Evaluation> Evaluations { get; set; } = [];
}
