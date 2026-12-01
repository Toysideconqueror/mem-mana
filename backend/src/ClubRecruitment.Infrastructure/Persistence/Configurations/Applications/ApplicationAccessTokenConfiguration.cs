using ClubRecruitment.Domain.Entities.Applications;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubRecruitment.Infrastructure.Persistence.Configurations.Applications;

public sealed class ApplicationAccessTokenConfiguration : IEntityTypeConfiguration<ApplicationAccessToken>
{
    public void Configure(EntityTypeBuilder<ApplicationAccessToken> builder)
    {
        builder.ToTable("application_access_tokens");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.TokenHash)
            .HasMaxLength(64)
            .IsRequired();

        builder.HasIndex(x => x.TokenHash)
            .IsUnique();

        builder.HasOne(x => x.Application)
            .WithMany()
            .HasForeignKey(x => x.ApplicationId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.ApplicationId, x.ExpiresAtUtc });
    }
}
