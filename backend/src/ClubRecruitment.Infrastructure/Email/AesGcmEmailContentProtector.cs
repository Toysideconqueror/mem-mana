using System.Security.Cryptography;
using System.Text;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Infrastructure.Auth;

namespace ClubRecruitment.Infrastructure.Email;

/// <summary>
/// AES-256-GCM with a key derived (HKDF) from Jwt:Key, so no extra secret has to be configured. Format:
/// "v1:" + base64(nonce | tag | ciphertext). Changing Jwt:Key (or a restart in Development, where the key is
/// random) makes older stored bodies unreadable: their retry then answers EMAIL_CONTENT_UNAVAILABLE.
/// </summary>
public sealed class AesGcmEmailContentProtector(JwtOptions jwt) : IEmailContentProtector
{
    private const string Prefix = "v1:";
    private const int NonceSize = 12;
    private const int TagSize = 16;

    private readonly byte[] _key = HKDF.DeriveKey(HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(jwt.Key), 32,
        salt: [], info: "ClubPass.EmailDelivery.Body.v1"u8.ToArray());

    public string Protect(string plaintext)
    {
        var plain = Encoding.UTF8.GetBytes(plaintext);
        var output = new byte[NonceSize + TagSize + plain.Length];
        var nonce = output.AsSpan(0, NonceSize);
        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(_key, TagSize);
        aes.Encrypt(nonce, plain, output.AsSpan(NonceSize + TagSize), output.AsSpan(NonceSize, TagSize));
        return Prefix + Convert.ToBase64String(output);
    }

    public string? Unprotect(string protectedText)
    {
        if (!protectedText.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return null;
        }

        try
        {
            var input = Convert.FromBase64String(protectedText[Prefix.Length..]);
            if (input.Length < NonceSize + TagSize)
            {
                return null;
            }

            var plain = new byte[input.Length - NonceSize - TagSize];
            using var aes = new AesGcm(_key, TagSize);
            aes.Decrypt(input.AsSpan(0, NonceSize), input.AsSpan(NonceSize + TagSize), input.AsSpan(NonceSize, TagSize),
                plain);
            return Encoding.UTF8.GetString(plain);
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException)
        {
            return null;
        }
    }
}
