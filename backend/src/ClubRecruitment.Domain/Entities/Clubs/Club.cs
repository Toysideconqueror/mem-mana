using ClubRecruitment.Domain.Common;

namespace ClubRecruitment.Domain.Entities.Clubs;

public sealed class Club : BaseEntity
{
    public string Slug { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? ShortDescription { get; set; }
    public string? Description { get; set; }
    public string? ContactEmail { get; set; }
    public bool IsActive { get; set; } = true;
}
