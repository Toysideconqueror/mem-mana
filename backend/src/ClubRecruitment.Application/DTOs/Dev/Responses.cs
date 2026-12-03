
namespace ClubRecruitment.Application.DTOs.Dev;

public sealed record DevLoginResponse(string AccessToken, DateTime ExpiresAt, string Email, bool IsSystemAdmin);
