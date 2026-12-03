namespace ClubRecruitment.Application.Common.Interfaces;

/// <summary>Encrypts stored email bodies: they can hold an applicant's private status link.</summary>
public interface IEmailContentProtector
{
    string Protect(string plaintext);

    /// <summary>Null when the content cannot be read back (tampered, or encrypted with another key).</summary>
    string? Unprotect(string protectedText);
}
