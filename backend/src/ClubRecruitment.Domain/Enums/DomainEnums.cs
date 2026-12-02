namespace ClubRecruitment.Domain.Enums;

public enum UserRole
{
    Admin = 0,
    ClubManager = 1,
    Interviewer = 2,
    Applicant = 3
}

public enum CampaignStatus
{
    Draft = 0,
    Open = 1,
    Closed = 2
}

public enum ApplicationStatus
{
    Submitted = 0,
    ApprovedForRound1 = 1,
    Round1Booked = 2,
    Round1Passed = 3,
    Round1Failed = 4,
    Round2Booked = 5,
    Accepted = 6,
    Rejected = 7
}

public enum BookingStatus
{
    Active = 0,
    Cancelled = 1
}

public enum EvaluationRecommendation
{
    Pass = 0,
    Fail = 1,
    Consider = 2
}
