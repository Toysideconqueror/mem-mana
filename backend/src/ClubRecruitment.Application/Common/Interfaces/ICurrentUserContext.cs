namespace ClubRecruitment.Application.Common.Interfaces;

public interface ICurrentUserContext
{
    Guid? UserId { get; }
}
