using Microsoft.AspNetCore.Identity;

namespace ClubRecruitment.Domain.Entities.Identity;

public sealed class AppUser : IdentityUser<Guid>
{
    public string FullName { get; set; } = string.Empty;
    public string? GoogleSubjectId { get; set; }
    public bool IsSystemAdmin { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginAtUtc { get; set; }
}
