using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ClubRecruitment.Application.Common;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Clubs;
using ClubRecruitment.Domain.Entities.Clubs;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.Application.Services;

public sealed partial class ClubService(
    IAppDbContext db, ClubAccessService access, IDatabaseErrors databaseErrors, TimeProvider timeProvider)
{
    public const string ClubNotFound = "CLUB_NOT_FOUND";
    public const string ClubSlugTaken = "CLUB_SLUG_TAKEN";
    private const string SlugIndex = "IX_Clubs_Slug";
    private const int MaxSlugLength = 80;

    public Task<List<PublicClubResponse>> ListPublicAsync(CancellationToken cancellationToken) =>
        db.Clubs.AsNoTracking()
            .Where(club => club.IsActive)
            .OrderBy(club => club.Name)
            .Select(club => new PublicClubResponse(club.Id, club.Slug, club.Name, club.Description, club.LogoUrl))
            .ToListAsync(cancellationToken);

    public async Task<PublicClubResponse> GetPublicAsync(string slug, CancellationToken cancellationToken)
    {
        var normalized = slug.Trim().ToLowerInvariant();
        return await db.Clubs.AsNoTracking()
                   .Where(club => club.IsActive && club.Slug == normalized)
                   .Select(club => new PublicClubResponse(club.Id, club.Slug, club.Name, club.Description, club.LogoUrl))
                   .FirstOrDefaultAsync(cancellationToken)
               ?? throw ApiException.NotFound(ClubNotFound, "Không tìm thấy câu lạc bộ.");
    }

    /// <summary>SYSTEM_ADMIN only. 409 CLUB_SLUG_TAKEN when another club already uses the slug.</summary>
    public async Task<PublicClubResponse> CreateAsync(CreateClubRequest request, CancellationToken cancellationToken)
    {
        access.RequireSystemAdmin();

        var errors = new Dictionary<string, string[]>();
        var name = request.Name?.Trim();
        if (string.IsNullOrEmpty(name))
        {
            errors["name"] = ["Tên câu lạc bộ là bắt buộc."];
        }
        else if (name.Length > 150)
        {
            errors["name"] = ["Tên câu lạc bộ tối đa 150 ký tự."];
        }

        var slug = string.IsNullOrWhiteSpace(request.Slug) ? Slugify(name ?? string.Empty) : request.Slug.Trim().ToLowerInvariant();
        if (!errors.ContainsKey("name") && (slug.Length is 0 or > MaxSlugLength || !SlugPattern().IsMatch(slug)))
        {
            errors["slug"] = [$"Slug chỉ gồm chữ thường không dấu, số và dấu gạch ngang (tối đa {MaxSlugLength} ký tự)."];
        }

        var description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        if (description is { Length: > 2000 })
        {
            errors["description"] = ["Mô tả tối đa 2000 ký tự."];
        }

        var logoUrl = string.IsNullOrWhiteSpace(request.LogoUrl) ? null : request.LogoUrl.Trim();
        if (logoUrl is not null && (logoUrl.Length > 500 ||
                                    !Uri.TryCreate(logoUrl, UriKind.Absolute, out var uri) ||
                                    (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)))
        {
            errors["logoUrl"] = ["Logo phải là đường dẫn http(s) hợp lệ, tối đa 500 ký tự."];
        }

        if (errors.Count > 0)
        {
            throw ApiException.BadRequest(ErrorCodes.ValidationError, "Dữ liệu gửi lên không hợp lệ.", errors);
        }

        if (await db.Clubs.AnyAsync(club => club.Slug == slug, cancellationToken))
        {
            throw SlugTaken();
        }

        var club = new Club
        {
            Id = Guid.CreateVersion7(), Slug = slug, Name = name!, Description = description, LogoUrl = logoUrl,
            CreatedAt = timeProvider.GetUtcNow().UtcDateTime
        };
        db.Clubs.Add(club);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (databaseErrors.IsUniqueViolation(exception, SlugIndex))
        {
            throw SlugTaken();
        }

        return new PublicClubResponse(club.Id, club.Slug, club.Name, club.Description, club.LogoUrl);
    }

    /// <summary>"CLB Lập trình & Đổi mới" → "clb-lap-trinh-doi-moi" (Vietnamese marks removed, đ → d).</summary>
    public static string Slugify(string name)
    {
        var decomposed = name.Trim().ToLowerInvariant().Replace('đ', 'd').Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            builder.Append(character is >= 'a' and <= 'z' or >= '0' and <= '9' ? character : '-');
        }

        var slug = MultipleDashes().Replace(builder.ToString(), "-").Trim('-');
        return slug.Length <= MaxSlugLength ? slug : slug[..MaxSlugLength].TrimEnd('-');
    }

    private static ApiException SlugTaken() =>
        ApiException.Conflict(ClubSlugTaken, "Slug này đã được câu lạc bộ khác sử dụng.");

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex SlugPattern();

    [GeneratedRegex("-{2,}")]
    private static partial Regex MultipleDashes();
}
