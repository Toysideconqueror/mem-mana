using ClubRecruitment.Domain.Common;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Domain.Entities.Clubs;

public sealed class ClubUserPermission : BaseEntity
{
    public Guid ClubId { get; set; }
    public Club? Club { get; set; }

    public Guid? UserId { get; set; }
    public AppUser? User { get; set; }

    public string Email { get; set; } = string.Empty;
    public string NormalizedEmail { get; set; } = string.Empty;

    public ClubRole Role { get; set; }
    public ClubPermissionStatus Status { get; set; } = ClubPermissionStatus.ACTIVE;

    public Guid GrantedByUserId { get; set; }
    public DateTime GrantedAtUtc { get; set; }

    public Guid? RevokedByUserId { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
}
