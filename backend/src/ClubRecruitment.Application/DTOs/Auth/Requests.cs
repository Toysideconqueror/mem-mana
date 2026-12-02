namespace ClubRecruitment.Application.DTOs.Auth;

public sealed record RegisterRequest(
    string Email,
    string Password,
    string FullName,
    string? StudentCode,
    string? Phone);

public sealed record LoginRequest(
    string Email,
    string Password);
