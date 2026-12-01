using System.ComponentModel.DataAnnotations;

namespace ClubRecruitment.Application.DTOs.Clubs;

public sealed record CreateClubRequest(
    [Required][MaxLength(100)] string Slug,
    [Required][MaxLength(200)] string Name,
    [MaxLength(500)] string? ShortDescription,
    [MaxLength(4000)] string? Description,
    [EmailAddress][MaxLength(256)] string? ContactEmail);

public sealed record UpdateClubRequest(
    [Required][MaxLength(200)] string Name,
    [MaxLength(500)] string? ShortDescription,
    [MaxLength(4000)] string? Description,
    [EmailAddress][MaxLength(256)] string? ContactEmail,
    bool IsActive = true);
