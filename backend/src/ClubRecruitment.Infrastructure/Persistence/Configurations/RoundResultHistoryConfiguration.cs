using ClubRecruitment.Domain.Entities.Screening;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubRecruitment.Infrastructure.Persistence.Configurations;

public sealed class RoundResultHistoryConfiguration : IEntityTypeConfiguration<RoundResultHistory>
{
    public void Configure(EntityTypeBuilder<RoundResultHistory> builder)
    {
        builder.ToTable("RoundResultHistories", table =>
        {
            table.HasCheckConstraint("CK_RoundResultHistories_Reason", "btrim(\"Reason\") <> ''");
            table.HasCheckConstraint("CK_RoundResultHistories_Changed", "\"OldDecision\" <> \"NewDecision\"");
        });
        builder.HasKey(history => history.Id);
        builder.Property(history => history.Reason).HasMaxLength(1000);
        builder.Property(history => history.ChangedBy).HasMaxLength(320);
        builder.HasIndex(history => new { history.RoundResultId, history.ChangedAt });
        builder.HasOne(history => history.RoundResult)
            .WithMany()
            .HasForeignKey(history => history.RoundResultId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
