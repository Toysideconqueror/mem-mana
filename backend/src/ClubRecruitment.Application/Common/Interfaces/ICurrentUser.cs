using ClubRecruitment.Application.Services;

namespace ClubRecruitment.Application.Common.Interfaces;

/// <summary>Who is calling, as proven by the staff JWT. Says nothing about rights (see ClubAccessService).</summary>
public interface ICurrentUser
{
    /// <summary>The email claim of the signed-in staff member, or null when not signed in.</summary>
    string? Email { get; }
}
