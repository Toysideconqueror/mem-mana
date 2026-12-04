using ClubPass.Api.Common;
using ClubPass.Api.Features.StaffPermissions;
using ClubPass.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ClubPass.Api.Features.Staff;

/// <summary>
/// The five prepared staff accounts (sign-in with user name + password instead of Google). Not in any
/// migration: created on startup only when Seed:StaffAccounts is true, with the password from
/// Seed:StaffPassword (environment only, never committed).
/// <list type="bullet">
/// <item>Accounts are created once; their club roles are granted once on "CLB Truyền thông" (a role a manager
/// later revoked is not granted again on restart).</item>
/// <item>Changing Seed:StaffPassword and restarting sets the new password on all five accounts.</item>
/// <item>"admin" is SYSTEM_ADMIN while seeding is on (<see cref="ClubAccessService"/>), so Auth:SystemAdminEmails
/// does not have to list it.</item>
/// </list>
/// </summary>
public static class StaffAccountSeeder
{
    public const string EnabledKey = "Seed:StaffAccounts";
    public const string PasswordKey = "Seed:StaffPassword";
    public const int MinPasswordLength = 8;
    public const string AdminEmail = "admin@clubpass.local";
    private const string GrantedBy = "system-seed@clubpass.local";

    public sealed record Account(string UserName, string Email, string DisplayName, StaffRole? Role);

    public static readonly IReadOnlyList<Account> Accounts =
    [
        new("admin", AdminEmail, "Quản trị hệ thống", null),
        new("quanly", "quanly@clubpass.local", "Quản lý CLB", StaffRole.ClubManager),
        new("bantuyen", "bantuyen@clubpass.local", "Ban tuyển", StaffRole.Recruiter),
        new("phongvan1", "phongvan1@clubpass.local", "Người phỏng vấn 1", StaffRole.Interviewer),
        new("phongvan2", "phongvan2@clubpass.local", "Người phỏng vấn 2", StaffRole.Interviewer)
    ];

    public static bool IsEnabled(IConfiguration configuration) => configuration.GetValue<bool>(EnabledKey);

    public static async Task SeedAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        var configuration = services.GetRequiredService<IConfiguration>();
        var password = configuration[PasswordKey];
        if (string.IsNullOrWhiteSpace(password) || password.Length < MinPasswordLength)
        {
            throw new InvalidOperationException(
                $"{EnabledKey} is true but {PasswordKey} is missing or shorter than {MinPasswordLength} characters (env Seed__StaffPassword).");
        }

        var db = services.GetRequiredService<AppDbContext>();
        var users = services.GetRequiredService<UserManager<StaffUser>>();
        var timeProvider = services.GetRequiredService<TimeProvider>();
        var now = timeProvider.GetUtcNow().UtcDateTime;

        await DemoDataSeeder.SeedClubsAsync(db, timeProvider, cancellationToken);
        var clubId = await db.Clubs.Where(club => club.Slug == DemoDataSeeder.MediaClubSlug)
            .Select(club => club.Id).SingleAsync(cancellationToken);

        foreach (var account in Accounts)
        {
            await EnsureAccountAsync(users, account, password, now);
            if (account.Role is { } role &&
                !await db.ClubUserPermissions.AnyAsync(p => p.ClubId == clubId && p.Email == account.Email && p.Role == role, cancellationToken))
            {
                db.ClubUserPermissions.Add(new ClubUserPermission
                {
                    Id = Guid.CreateVersion7(),
                    ClubId = clubId,
                    Email = account.Email,
                    Role = role,
                    Status = PermissionStatus.Active,
                    GrantedBy = GrantedBy,
                    GrantedAt = now
                });
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task EnsureAccountAsync(UserManager<StaffUser> users, Account account, string password, DateTime now)
    {
        var user = await users.FindByNameAsync(account.UserName);
        if (user is null)
        {
            user = new StaffUser
            {
                Id = Guid.CreateVersion7(),
                UserName = account.UserName,
                Email = EmailAddress.Normalize(account.Email),
                EmailConfirmed = true,
                DisplayName = account.DisplayName,
                CreatedAt = now,
                LockoutEnabled = true
            };
            Ensure(await users.CreateAsync(user, password), account.UserName);
            return;
        }

        if (!user.LockoutEnabled)
        {
            Ensure(await users.SetLockoutEnabledAsync(user, true), account.UserName);
        }

        if (!await users.HasPasswordAsync(user))
        {
            Ensure(await users.AddPasswordAsync(user, password), account.UserName);
        }
        else if (!await users.CheckPasswordAsync(user, password))
        {
            Ensure(await users.RemovePasswordAsync(user), account.UserName);
            Ensure(await users.AddPasswordAsync(user, password), account.UserName);
        }
    }

    private static void Ensure(IdentityResult result, string userName)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"Could not prepare staff account '{userName}': {string.Join("; ", result.Errors.Select(e => e.Description))}");
        }
    }
}
