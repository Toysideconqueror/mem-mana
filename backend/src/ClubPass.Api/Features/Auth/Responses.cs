using ClubPass.Api.Features.Staff;

namespace ClubPass.Api.Features.Auth;

/// <summary>Short-lived staff JWT plus who signed in (same shape as GET /api/me).</summary>
public sealed record SignInResponse(string AccessToken, DateTime ExpiresAt, MeResponse Me);
