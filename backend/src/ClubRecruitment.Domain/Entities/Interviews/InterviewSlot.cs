using ClubRecruitment.Domain.Common;
using ClubRecruitment.Domain.Entities.Evaluations;
using ClubRecruitment.Domain.Entities.Recruitment;

namespace ClubRecruitment.Domain.Entities.Interviews;

public sealed class InterviewSlot : BaseEntity
{
    public Guid CampaignId { get; set; }
    public int RoundNumber { get; set; } // Strictly 1 or 2
    public DateTime StartTimeUtc { get; set; }
    public DateTime EndTimeUtc { get; set; }
    public string Location { get; set; } = string.Empty;
    public int Capacity { get; set; } = 1;
    public int BookedCount { get; set; }

    public Campaign Campaign { get; set; } = null!;
    public ICollection<InterviewerAssignment> InterviewerAssignments { get; set; } = [];
    public ICollection<Booking> Bookings { get; set; } = [];
    public ICollection<Evaluation> Evaluations { get; set; } = [];
}
