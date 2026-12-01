namespace ClubRecruitment.Domain.Enums;

public enum CampaignStatus
{
    DRAFT = 1,
    PUBLISHED = 2,
    CLOSED = 3,
    CANCELLED = 4
}

public enum CampaignRoundType
{
    SCREENING = 1,
    INTERVIEW = 2
}

public enum CampaignQuestionType
{
    SHORT_TEXT = 1,
    LONG_TEXT = 2,
    SINGLE_CHOICE = 3,
    MULTIPLE_CHOICE = 4
}
