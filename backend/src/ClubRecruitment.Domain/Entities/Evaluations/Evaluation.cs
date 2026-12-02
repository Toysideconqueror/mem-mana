using ClubRecruitment.Domain.Common;
using ClubRecruitment.Domain.Entities.Applications;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Entities.Interviews;
using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Domain.Entities.Evaluations;

public sealed class Evaluation : BaseEntity
{
    public Guid ApplicationId { get; set; }
    public Guid InterviewSlotId { get; set; }
    public Guid InterviewerId { get; set; }
    public int RoundNumber { get; set; } // Strictly 1 or 2
    public decimal CommunicationScore { get; set; }
    public decimal TechnicalScore { get; set; }
    public decimal CultureFitScore { get; set; }
    public decimal TotalScore { get; set; }
    public EvaluationRecommendation Recommendation { get; set; } = EvaluationRecommendation.Consider;
    public string InternalNotes { get; set; } = string.Empty;

    public Application Application { get; set; } = null!;
    public InterviewSlot InterviewSlot { get; set; } = null!;
    public User Interviewer { get; set; } = null!;
}
