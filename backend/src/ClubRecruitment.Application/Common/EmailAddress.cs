
namespace ClubRecruitment.Application.Common;

public static class EmailAddress
{
    /// <summary>Single form used for storing and comparing Gmail addresses.</summary>
    public static string Normalize(string email) => email.Trim().ToLowerInvariant();
}
