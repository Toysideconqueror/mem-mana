using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Entities.Interviews;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubRecruitment.Infrastructure.Persistence.Configurations.Interviews;

public sealed class InterviewAssignmentConfiguration : IEntityTypeConfiguration<InterviewAssignment>
{
    public void Configure(EntityTypeBuilder<InterviewAssignment> builder)
    {
        builder.ToTable("interview_assignments");

        builder.HasKey(x => x.Id);

        builder.HasOne(x => x.Slot)
            .WithMany()
            .HasForeignKey(x => x.SlotId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Interviewer)
            .WithMany()
            .HasForeignKey(x => x.InterviewerUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Application)
            .WithMany()
            .HasForeignKey(x => x.ApplicationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.AssignedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.InterviewerUserId, x.IsActive });
        builder.HasIndex(x => new { x.SlotId, x.InterviewerUserId, x.ApplicationId });
    }
}
