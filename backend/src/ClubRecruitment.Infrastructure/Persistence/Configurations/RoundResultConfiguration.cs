using ClubRecruitment.Domain.Entities.Applications;
using ClubRecruitment.Domain.Entities.Campaigns;
using ClubRecruitment.Domain.Entities.Screening;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubRecruitment.Infrastructure.Persistence.Configurations;

public sealed class RoundResultConfiguration : IEntityTypeConfiguration<RoundResult>
{
    public void Configure(EntityTypeBuilder<RoundResult> builder)
    {
        builder.ToTable("RoundResults", table =>
        {
            // Published means: who and when are known, and the decision is final (not PENDING).
            table.HasCheckConstraint("CK_RoundResults_Publication",
                "(NOT \"IsPublished\" AND \"PublishedAt\" IS NULL AND \"PublishedBy\" IS NULL) OR " +
                "(\"IsPublished\" AND \"PublishedAt\" IS NOT NULL AND \"PublishedBy\" IS NOT NULL " +
                "AND \"Decision\" <> 'PENDING')");
            table.HasCheckConstraint("CK_RoundResults_Decided",
                "(\"DecidedAt\" IS NULL) = (\"DecidedBy\" IS NULL)");
        });
        builder.HasKey(result => result.Id);
        builder.Property(result => result.Note).HasMaxLength(2000);
        builder.Property(result => result.DecidedBy).HasMaxLength(320);
        builder.Property(result => result.PublishedBy).HasMaxLength(320);
        // One result per application and round: parallel saves update the same row instead of adding one.
        builder.HasIndex(result => new { result.ApplicationId, result.RoundType }).IsUnique();
        builder.HasOne(result => result.Application)
            .WithMany()
            .HasForeignKey(result => result.ApplicationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
