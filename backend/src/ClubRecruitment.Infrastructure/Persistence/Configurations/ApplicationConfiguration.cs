using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ApplicationEntity = ClubRecruitment.Domain.Entities.Applications.Application;

namespace ClubRecruitment.Infrastructure.Persistence.Configurations;

public sealed class ApplicationConfiguration : IEntityTypeConfiguration<ApplicationEntity>
{
    public void Configure(EntityTypeBuilder<ApplicationEntity> builder)
    {
        builder.ToTable("Applications");
        builder.HasKey(application => application.Id);
        builder.Property(application => application.FullName).HasMaxLength(150);
        builder.Property(application => application.StudentId).HasMaxLength(20);
        builder.Property(application => application.Major).HasMaxLength(150);
        builder.Property(application => application.Semester).HasMaxLength(20);
        builder.Property(application => application.Email).HasMaxLength(320);
        builder.Property(application => application.PhoneNumber).HasMaxLength(20);
        builder.Property(application => application.FacebookUrl).HasMaxLength(500);
        builder.Property(application => application.ConsentVersion).HasMaxLength(50);
        builder.Property(application => application.ConsentText).HasMaxLength(500);

        // One application per student per campaign (DUPLICATE_STUDENT_ID), enforced by the database too.
        builder.HasIndex(application => new { application.CampaignId, application.StudentId }).IsUnique();
        builder.HasIndex(application => new { application.CampaignId, application.SubmittedAt });

        builder.HasOne(application => application.Campaign)
            .WithMany()
            .HasForeignKey(application => application.CampaignId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
