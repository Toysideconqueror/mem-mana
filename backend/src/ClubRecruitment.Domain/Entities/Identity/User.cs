using ClubRecruitment.Domain.Common;
using ClubRecruitment.Domain.Entities.Applications;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Evaluations;
using ClubRecruitment.Domain.Entities.Interviews;
using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Domain.Entities.Identity;

public sealed class User : BaseEntity
{
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? StudentCode { get; set; }
    public string? Phone { get; set; }
    public UserRole Role { get; set; } = UserRole.Applicant;
    public Guid? ClubId { get; set; }

    public Club? Club { get; set; }
    public ICollection<Application> Applications { get; set; } = [];
    public ICollection<InterviewerAssignment> InterviewerAssignments { get; set; } = [];
    public ICollection<Evaluation> EvaluationsGiven { get; set; } = [];
}
