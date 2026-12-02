using ClubRecruitment.Domain.Entities.Applications;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Evaluations;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Entities.Interviews;
using ClubRecruitment.Domain.Entities.Recruitment;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace ClubRecruitment.Application.Common.Interfaces;

public interface IAppDbContext
{
    DbSet<User> Users { get; }
    DbSet<Club> Clubs { get; }
    DbSet<Campaign> Campaigns { get; }
    DbSet<Domain.Entities.Applications.Application> Applications { get; }
    DbSet<InterviewSlot> InterviewSlots { get; }
    DbSet<InterviewerAssignment> InterviewerAssignments { get; }
    DbSet<Booking> Bookings { get; }
    DbSet<Evaluation> Evaluations { get; }
    DatabaseFacade Database { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
