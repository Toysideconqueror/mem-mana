namespace ClubPass.Api.Features.Dev;

public sealed record DevLoginResponse(string AccessToken, DateTime ExpiresAt, string Email, bool IsSystemAdmin);
