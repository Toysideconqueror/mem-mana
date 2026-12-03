using System.Globalization;
using System.Text;
using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Clubs;
using ClubRecruitment.Application.Interfaces.Services;
using ClubRecruitment.Domain.Entities.Clubs;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.Application.Services;

public sealed class ClubService(
    IAppDbContext dbContext,
    ICurrentUserService currentUser) : IClubService
{
    private readonly IAppDbContext _dbContext = dbContext;
    private readonly ICurrentUserService _currentUser = currentUser;

    public async Task<IReadOnlyList<ClubDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        var clubs = await _dbContext.Clubs.AsNoTracking()
            .OrderBy(c => c.Name)
            .ToListAsync(cancellationToken);
        return clubs.Select(ToDto).ToList();
    }

    public async Task<ClubDto> GetByIdAsync(Guid clubId, CancellationToken cancellationToken = default) =>
        ToDto(await _dbContext.Clubs.AsNoTracking()
                .SingleOrDefaultAsync(c => c.Id == clubId, cancellationToken)
            ?? throw new NotFoundException("Club not found."));

    public async Task<ClubDto> CreateAsync(
        CreateClubRequest request, CancellationToken cancellationToken = default)
    {
        var name = RequireName(request.Name);
        var slug = ToSlug(request.Slug ?? name);
        await EnsureUniqueAsync(name, slug, null, cancellationToken);

        var club = new Club
        {
            Id = Guid.NewGuid(),
            Name = name,
            Slug = slug,
            Description = Description(request.Description),
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };
        _dbContext.Clubs.Add(club);
        await SaveAsync(cancellationToken);
        return ToDto(club);
    }

    public async Task<ClubDto> UpdateAsync(
        Guid clubId, UpdateClubRequest request, CancellationToken cancellationToken = default)
    {
        var club = await _dbContext.Clubs.SingleOrDefaultAsync(c => c.Id == clubId, cancellationToken)
            ?? throw new NotFoundException("Club not found.");
        var name = RequireName(request.Name);
        var slug = request.Slug is null ? club.Slug : ToSlug(request.Slug);
        await EnsureUniqueAsync(name, slug, clubId, cancellationToken);

        club.Name = name;
        club.Slug = slug;
        club.Description = Description(request.Description);
        club.IsActive = request.IsActive;
        await SaveAsync(cancellationToken);
        return ToDto(club);
    }

    private async Task EnsureUniqueAsync(string name, string slug, Guid? selfId, CancellationToken ct)
    {
        EnsureMaxLength(name, 200, "Name");
        EnsureMaxLength(slug, 200, "Slug");

        if (await _dbContext.Clubs.AnyAsync(
                c => c.Id != selfId && (c.Name == name || c.Slug == slug), ct))
        {
            throw new ConflictException("A club with the same name or slug already exists.");
        }
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Unique indexes on Name/Slug also guard requests racing past the pre-check.
            throw new ConflictException("A club with the same name or slug already exists.");
        }
    }

    private static string RequireName(string? name) =>
        string.IsNullOrWhiteSpace(name)
            ? throw new BadRequestException("Club name is required.")
            : name.Trim();

    private static string Description(string? value)
    {
        var description = value?.Trim() ?? string.Empty;
        EnsureMaxLength(description, 2000, "Description");
        return description;
    }

    private static void EnsureMaxLength(string? value, int max, string field)
    {
        if (value is not null && value.Length > max)
        {
            throw new BadRequestException($"{field} must be at most {max} characters.");
        }
    }

    private static string ToSlug(string value)
    {
        var decomposed = value.Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD);
        var slug = new StringBuilder(decomposed.Length);
        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            var lower = char.ToLowerInvariant(ch);
            if (lower is >= 'a' and <= 'z' or >= '0' and <= '9')
            {
                slug.Append(lower);
            }
            else if (slug.Length > 0 && slug[^1] != '-')
            {
                slug.Append('-');
            }
        }

        var result = slug.ToString().TrimEnd('-');
        return result.Length == 0 ? throw new BadRequestException("Club slug cannot be empty.") : result;
    }

    private static ClubDto ToDto(Club club) =>
        new(club.Id, club.Name, club.Slug, club.Description, club.IsActive, club.CreatedAtUtc);
}
