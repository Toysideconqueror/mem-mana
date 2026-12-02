using ClubRecruitment.Domain.Common;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Entities.Recruitment;

namespace ClubRecruitment.Domain.Entities.Clubs;

public sealed class Club : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    public ICollection<User> Members { get; set; } = [];
    public ICollection<Campaign> Campaigns { get; set; } = [];
}
