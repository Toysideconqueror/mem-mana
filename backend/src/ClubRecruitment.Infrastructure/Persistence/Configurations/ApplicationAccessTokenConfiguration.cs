using System.Security.Cryptography;
using System.Text;
using ClubRecruitment.Domain.Entities.Applications;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubRecruitment.Infrastructure.Persistence.Configurations;

public sealed class ApplicationAccessTokenConfiguration : IEntityTypeConfiguration<ApplicationAccessToken>
{
    public void Configure(EntityTypeBuilder<ApplicationAccessToken> builder)
    {
        builder.ToTable("ApplicationAccessTokens");
        builder.HasKey(token => token.Id);
        builder.Property(token => token.TokenHash).HasMaxLength(32);
        builder.HasIndex(token => token.TokenHash).IsUnique();
        builder.HasIndex(token => token.ApplicationId);
        builder.HasOne(token => token.Application)
            .WithMany()
            .HasForeignKey(token => token.ApplicationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
