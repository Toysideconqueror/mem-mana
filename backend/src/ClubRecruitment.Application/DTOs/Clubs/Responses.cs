namespace ClubRecruitment.Application.DTOs.Clubs;

public sealed record ClubDto(
    Guid Id,
    string Name,
    string Slug,
    string Description,
    bool IsActive,
    DateTime CreatedAtUtc);
