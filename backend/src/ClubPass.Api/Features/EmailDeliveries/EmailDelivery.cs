using ClubPass.Api.Features.Applications;
using ClubPass.Api.Features.Clubs;
using ClubPass.Api.Infrastructure.Email;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore;

namespace ClubPass.Api.Features.EmailDeliveries;

public enum EmailDeliveryStatus
{
    /// <summary>Claimed by one sender, the provider call is in progress.</summary>
    Sending,
    Sent,
    Failed
}

/// <summary>
/// T19: one row per business email (unique IdempotencyKey), so a repeat or a retry never sends it twice.
/// The body is stored encrypted: it can hold an applicant's private status link.
/// </summary>
public sealed class EmailDelivery
{
    public Guid Id { get; set; }
    public EmailType Type { get; set; }
    public required string IdempotencyKey { get; set; }
    public required string ToEmail { get; set; }
    public required string Subject { get; set; }
    public required string ProtectedBody { get; set; }
    public EmailDeliveryStatus Status { get; set; } = EmailDeliveryStatus.Sending;
    public int AttemptCount { get; set; } = 1;
    public string? LastError { get; set; }
    public Guid? ApplicationId { get; set; }
    public Application? Application { get; set; }
    public Guid? ClubId { get; set; }
    public Club? Club { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? SentAt { get; set; }
}


public sealed class EmailDeliveryConfiguration : IEntityTypeConfiguration<EmailDelivery>
{
    public void Configure(EntityTypeBuilder<EmailDelivery> builder)
    {
        builder.ToTable("EmailDeliveries", table =>
        {
            table.HasCheckConstraint("CK_EmailDeliveries_AttemptCount", "\"AttemptCount\" >= 1");
            table.HasCheckConstraint("CK_EmailDeliveries_SentAt", "(\"Status\" = 'SENT') = (\"SentAt\" IS NOT NULL)");
        });
        builder.HasKey(delivery => delivery.Id);
        builder.Property(delivery => delivery.IdempotencyKey).HasMaxLength(200);
        builder.Property(delivery => delivery.ToEmail).HasMaxLength(320);
        builder.Property(delivery => delivery.Subject).HasMaxLength(300);
        builder.Property(delivery => delivery.LastError).HasMaxLength(1000);
        // Same business event → same key: the second send (or a parallel one) finds the row and sends nothing.
        builder.HasIndex(delivery => delivery.IdempotencyKey).IsUnique()
            .HasDatabaseName("UX_EmailDeliveries_IdempotencyKey");
        builder.HasIndex(delivery => new { delivery.ClubId, delivery.CreatedAt });
        builder.HasOne(delivery => delivery.Application)
            .WithMany()
            .HasForeignKey(delivery => delivery.ApplicationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(delivery => delivery.Club)
            .WithMany()
            .HasForeignKey(delivery => delivery.ClubId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
