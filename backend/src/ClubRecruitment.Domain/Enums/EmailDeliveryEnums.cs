namespace ClubRecruitment.Domain.Enums;

public enum EmailTemplateType
{
    APPLICATION_CONFIRMATION = 1,
    ROUND1_RESULT = 2,
    INTERVIEW_INVITATION = 3,
    BOOKING_CONFIRMATION = 4,
    BOOKING_RESCHEDULED = 5,
    FINAL_RESULT = 6
}

public enum EmailDeliveryStatus
{
    PENDING = 1,
    SENT = 2,
    FAILED = 3
}
