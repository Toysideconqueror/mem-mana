using ClubRecruitment.Domain.Entities.Staff;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubRecruitment.Infrastructure.Persistence.Configurations;

public sealed class StaffUserConfiguration : IEntityTypeConfiguration<StaffUser>
{
    public void Configure(EntityTypeBuilder<StaffUser> builder)
    {
        builder.Property(user => user.DisplayName).HasMaxLength(150);
        // One account per Gmail address (Identity only adds a non-unique index on NormalizedEmail).
        builder.HasIndex(user => user.NormalizedEmail).IsUnique().HasDatabaseName("UX_AspNetUsers_NormalizedEmail");
    }
}
