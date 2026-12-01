using ClubRecruitment.Domain.Common;

namespace ClubRecruitment.Domain.Entities.Applications;

public sealed class ApplicationAccessToken : BaseEntity
{
    public Guid ApplicationId { get; set; }
    public Application? Application { get; set; }

    public string TokenHash { get; set; } = string.Empty;
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
    public DateTime? LastUsedAtUtc { get; set; }
}
