using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ApplicantEntity = ClubRecruitment.Domain.Entities.Applications.Application;

namespace ClubRecruitment.Infrastructure.Persistence.Configurations.Applications;

public sealed class ApplicationConfiguration : IEntityTypeConfiguration<ApplicantEntity>
{
    public void Configure(EntityTypeBuilder<ApplicantEntity> builder)
    {
        builder.ToTable("applications");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.FullName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.StudentCode).HasMaxLength(50).IsRequired();
        builder.Property(x => x.NormalizedStudentCode).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Major).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Semester).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Email).HasMaxLength(256).IsRequired();
        builder.Property(x => x.NormalizedEmail).HasMaxLength(256).IsRequired();
        builder.Property(x => x.PhoneNumber).HasMaxLength(30).IsRequired();
        builder.Property(x => x.FacebookUrl).HasMaxLength(500).IsRequired();

        builder.Property(x => x.AcceptedTermsText).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.TermsVersion).HasMaxLength(32).IsRequired();

        builder.HasOne(x => x.Campaign)
            .WithMany()
            .HasForeignKey(x => x.CampaignId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.CampaignId, x.NormalizedStudentCode })
            .IsUnique();

        builder.HasIndex(x => new { x.CampaignId, x.SubmittedAtUtc });
    }
}
