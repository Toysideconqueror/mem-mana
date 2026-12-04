using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubPass.Api.Features.Staff;

/// <summary>
/// A club staff account (ASP.NET Core Identity). Applicants never get one. The prepared accounts
/// (<see cref="StaffAccountSeeder"/>) sign in with user name + password; a Google Sign-In account (T5) is
/// linked through AspNetUserLogins and has no password. Having an account grants nothing: rights come from
/// SYSTEM_ADMIN configuration and ClubUserPermission (T4).
/// </summary>
public sealed class StaffUser : IdentityUser<Guid>
{
    public string? DisplayName { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }
}

public sealed class StaffUserConfiguration : IEntityTypeConfiguration<StaffUser>
{
    public void Configure(EntityTypeBuilder<StaffUser> builder)
    {
        builder.Property(user => user.DisplayName).HasMaxLength(150);
        // One account per Gmail address (Identity only adds a non-unique index on NormalizedEmail).
        builder.HasIndex(user => user.NormalizedEmail).IsUnique().HasDatabaseName("UX_AspNetUsers_NormalizedEmail");
    }
}
