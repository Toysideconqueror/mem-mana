using ClubRecruitment.Domain.Entities.Assignments;
using ClubRecruitment.Domain.Entities.Campaigns;
using ClubRecruitment.Domain.Entities.StaffPermissions;

namespace ClubRecruitment.Domain.Entities.Evaluations;

/// <summary>
/// T17: a CLUB_MANAGER lets one RECRUITER read the interview evaluations (and the round-2 summary) of one
/// campaign. This table exists only because InterviewAssignment cannot express a recruiter's read access
/// (recruiters are not assigned to slots). Revoking keeps the row; the grant also stops working as soon as the
/// recruiter's club permission is revoked.
/// </summary>
public sealed class EvaluationViewPermission
{
    public Guid Id { get; set; }
    public Guid CampaignId { get; set; }
    public RecruitmentCampaign Campaign { get; set; } = null!;

    /// <summary>The RECRUITER club permission this grant is for.</summary>
    public Guid PermissionId { get; set; }
    public ClubUserPermission Permission { get; set; } = null!;

    public PermissionStatus Status { get; set; } = PermissionStatus.Active;
    public required string GrantedBy { get; set; }
    public DateTime GrantedAt { get; set; }
    public string? RevokedBy { get; set; }
    public DateTime? RevokedAt { get; set; }
}
