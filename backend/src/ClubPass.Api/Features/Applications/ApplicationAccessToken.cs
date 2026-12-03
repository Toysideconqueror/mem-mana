using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubPass.Api.Features.Applications;

/// <summary>
/// The applicant's only way in: a random token sent by email as /status#t=&lt;token&gt;. Only its
/// SHA-256 hash is stored, so a database leak does not reveal working links. Student ID or
/// application id are never accepted instead.
/// </summary>
public sealed class ApplicationAccessToken
{
    public Guid Id { get; set; }
    public Guid ApplicationId { get; set; }
    public Application Application { get; set; } = null!;
    public required byte[] TokenHash { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }

    /// <summary>New 32-byte random token (base64url, 43 chars) and the hash to store.</summary>
    public static (string Token, byte[] Hash) Generate()
    {
        var token = Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        return (token, Hash(token));
    }

    public static byte[] Hash(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}

public sealed class ApplicationAccessTokenConfiguration : IEntityTypeConfiguration<ApplicationAccessToken>
{
    public void Configure(EntityTypeBuilder<ApplicationAccessToken> builder)
    {
        builder.ToTable("ApplicationAccessTokens");
        builder.HasKey(token => token.Id);
        builder.Property(token => token.TokenHash).HasMaxLength(32);
        builder.HasIndex(token => token.TokenHash).IsUnique();
        builder.HasIndex(token => token.ApplicationId);
        builder.HasOne(token => token.Application)
            .WithMany()
            .HasForeignKey(token => token.ApplicationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
