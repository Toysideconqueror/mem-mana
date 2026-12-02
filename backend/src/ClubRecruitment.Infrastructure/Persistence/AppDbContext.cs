using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Domain.Common;
using ClubRecruitment.Domain.Entities.Applications;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Evaluations;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Entities.Interviews;
using ClubRecruitment.Domain.Entities.Recruitment;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options), IAppDbContext
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Club> Clubs => Set<Club>();
    public DbSet<Campaign> Campaigns => Set<Campaign>();
    public DbSet<Domain.Entities.Applications.Application> Applications => Set<Domain.Entities.Applications.Application>();
    public DbSet<InterviewSlot> InterviewSlots => Set<InterviewSlot>();
    public DbSet<InterviewerAssignment> InterviewerAssignments => Set<InterviewerAssignment>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<Evaluation> Evaluations => Set<Evaluation>();

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                if (entry.Entity.Id == Guid.Empty)
                {
                    entry.Entity.Id = Guid.NewGuid();
                }

                if (entry.Entity.CreatedAtUtc == default)
                {
                    entry.Entity.CreatedAtUtc = now;
                }
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAtUtc = now;
            }
        }

        return base.SaveChangesAsync(cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Email).IsRequired().HasMaxLength(256);
            entity.Property(x => x.PasswordHash).IsRequired().HasMaxLength(512);
            entity.Property(x => x.FullName).IsRequired().HasMaxLength(200);
            entity.Property(x => x.StudentCode).HasMaxLength(64);
            entity.Property(x => x.Phone).HasMaxLength(32);
            entity.HasIndex(x => x.Email).IsUnique();
            entity.HasOne(x => x.Club)
                .WithMany(c => c.Members)
                .HasForeignKey(x => x.ClubId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Club>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).IsRequired().HasMaxLength(200);
            entity.Property(x => x.Slug).IsRequired().HasMaxLength(200);
            entity.Property(x => x.Description).HasMaxLength(2000);
            entity.HasIndex(x => x.Name).IsUnique();
            entity.HasIndex(x => x.Slug).IsUnique();
        });

        modelBuilder.Entity<Campaign>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Title).IsRequired().HasMaxLength(250);
            entity.Property(x => x.Description).HasMaxLength(4000);
            entity.Property(x => x.Round1Title).IsRequired().HasMaxLength(200);
            entity.Property(x => x.Round2Title).IsRequired().HasMaxLength(200);
            entity.HasOne(x => x.Club)
                .WithMany(c => c.Campaigns)
                .HasForeignKey(x => x.ClubId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Domain.Entities.Applications.Application>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Motivation).IsRequired().HasMaxLength(4000);
            entity.Property(x => x.PortfolioUrl).HasMaxLength(1000);
            entity.HasIndex(x => new { x.CampaignId, x.ApplicantId }).IsUnique();
            entity.HasOne(x => x.Campaign)
                .WithMany(c => c.Applications)
                .HasForeignKey(x => x.CampaignId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.Applicant)
                .WithMany(u => u.Applications)
                .HasForeignKey(x => x.ApplicantId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<InterviewSlot>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Location).IsRequired().HasMaxLength(300);
            entity.ToTable(t =>
            {
                t.HasCheckConstraint("CK_InterviewSlots_RoundNumber", "\"RoundNumber\" IN (1, 2)");
                t.HasCheckConstraint("CK_InterviewSlots_Capacity", "\"Capacity\" >= 1");
                t.HasCheckConstraint("CK_InterviewSlots_BookedCount", "\"BookedCount\" >= 0 AND \"BookedCount\" <= \"Capacity\"");
                t.HasCheckConstraint("CK_InterviewSlots_TimeRange", "\"EndTimeUtc\" > \"StartTimeUtc\"");
            });
            entity.HasOne(x => x.Campaign)
                .WithMany(c => c.InterviewSlots)
                .HasForeignKey(x => x.CampaignId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<InterviewerAssignment>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.InterviewSlotId, x.InterviewerId }).IsUnique();
            entity.HasOne(x => x.InterviewSlot)
                .WithMany(s => s.InterviewerAssignments)
                .HasForeignKey(x => x.InterviewSlotId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.Interviewer)
                .WithMany(u => u.InterviewerAssignments)
                .HasForeignKey(x => x.InterviewerId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Booking>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.ToTable(t => t.HasCheckConstraint("CK_Bookings_RoundNumber", "\"RoundNumber\" IN (1, 2)"));
            entity.HasIndex(x => new { x.ApplicationId, x.RoundNumber })
                .IsUnique()
                .HasFilter("\"Status\" = 0");
            entity.HasOne(x => x.Application)
                .WithMany(a => a.Bookings)
                .HasForeignKey(x => x.ApplicationId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.InterviewSlot)
                .WithMany(s => s.Bookings)
                .HasForeignKey(x => x.InterviewSlotId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Evaluation>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.CommunicationScore).HasPrecision(4, 2);
            entity.Property(x => x.TechnicalScore).HasPrecision(4, 2);
            entity.Property(x => x.CultureFitScore).HasPrecision(4, 2);
            entity.Property(x => x.TotalScore).HasPrecision(4, 2);
            entity.Property(x => x.InternalNotes).HasMaxLength(4000);
            entity.ToTable(t => t.HasCheckConstraint("CK_Evaluations_RoundNumber", "\"RoundNumber\" IN (1, 2)"));
            entity.HasIndex(x => new { x.ApplicationId, x.InterviewerId, x.RoundNumber }).IsUnique();
            entity.HasOne(x => x.Application)
                .WithMany(a => a.Evaluations)
                .HasForeignKey(x => x.ApplicationId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.InterviewSlot)
                .WithMany(s => s.Evaluations)
                .HasForeignKey(x => x.InterviewSlotId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.Interviewer)
                .WithMany(u => u.EvaluationsGiven)
                .HasForeignKey(x => x.InterviewerId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
