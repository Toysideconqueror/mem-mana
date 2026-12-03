namespace ClubRecruitment.Application.Common.Interfaces;

/// <summary>
/// The email provider call itself (HTTP API in production, a log in development). Only the T19 delivery
/// tracker calls it; features send through <see cref="IEmailSender"/>. Throws when the provider refuses.
/// </summary>
public interface IEmailTransport
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}

/// <summary>Encrypts stored email bodies: they can hold an applicant's private status link.</summary>
public interface IEmailContentProtector
{
    string Protect(string plaintext);

    /// <summary>Null when the content cannot be read back (tampered, or encrypted with another key).</summary>
    string? Unprotect(string protectedText);
}
