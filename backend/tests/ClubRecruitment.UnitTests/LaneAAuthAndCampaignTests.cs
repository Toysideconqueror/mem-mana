using System.IdentityModel.Tokens.Jwt;
using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.AccessControl;
using ClubRecruitment.Application.DTOs.Auth;
using ClubRecruitment.Application.DTOs.Campaigns;
using ClubRecruitment.Application.DTOs.Clubs;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Entities.Recruitment;
using ClubRecruitment.Domain.Enums;
using ClubRecruitment.Infrastructure.Auth;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using ApplicationEntity = ClubRecruitment.Domain.Entities.Applications.Application;

namespace ClubRecruitment.UnitTests;

public sealed class LaneAAuthAndCampaignTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;
    private AppDbContext _db = null!;
    private readonly FakeCurrentUser _currentUser = new();
    private Club _clubA = null!;
    private Club _clubB = null!;
    private Club _inactiveClub = null!;
    private User _admin = null!;
    private User _managerA = null!;
    private User _managerB = null!;
    private User _interviewerA = null!;
    private User _applicant = null!;
    private Campaign _openA = null!;
    private Campaign _draftA = null!;
    private Campaign _draftB = null!;
    private Campaign _closedB = null!;

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        await _connection.OpenAsync();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
        await _db.Database.EnsureCreatedAsync();

        _clubA = new Club { Id = Guid.NewGuid(), Name = "Club A", Slug = "club-a" };
        _clubB = new Club { Id = Guid.NewGuid(), Name = "Club B", Slug = "club-b" };
        _inactiveClub = new Club
        {
            Id = Guid.NewGuid(), Name = "Inactive Club", Slug = "inactive-club", IsActive = false
        };
        _admin = NewUser("admin@test.vn", UserRole.Admin, null);
        _managerA = NewUser("manager-a@test.vn", UserRole.ClubManager, _clubA.Id);
        _managerB = NewUser("manager-b@test.vn", UserRole.ClubManager, _clubB.Id);
        _interviewerA = NewUser("interviewer-a@test.vn", UserRole.Interviewer, _clubA.Id);
        _applicant = NewUser("applicant@test.vn", UserRole.Applicant, null);
        _openA = NewCampaign(_clubA, "Open A", CampaignStatus.Open);
        _draftA = NewCampaign(_clubA, "Draft A", CampaignStatus.Draft);
        _draftB = NewCampaign(_clubB, "Draft B", CampaignStatus.Draft);
        _closedB = NewCampaign(_clubB, "Closed B", CampaignStatus.Closed);

        _db.Clubs.AddRange(_clubA, _clubB, _inactiveClub);
        _db.Users.AddRange(_admin, _managerA, _managerB, _interviewerA, _applicant);
        _db.Campaigns.AddRange(_openA, _draftA, _draftB, _closedB);
        _db.Applications.Add(new ApplicationEntity
        {
            Id = Guid.NewGuid(), CampaignId = _openA.Id, ApplicantId = _applicant.Id,
            Motivation = "Join Club A", Status = ApplicationStatus.Submitted
        });
        await _db.SaveChangesAsync();
        ActAsAnonymous();
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task Register_CreatesApplicantAndRejectsDuplicateEmail_WithConflictException()
    {
        var request = new RegisterRequest(" New@Test.VN ", "Passw0rd!", " New User ", " S123 ", " 0123 ");
        var response = await AuthService().RegisterAsync(request);

        Assert.Equal("new@test.vn", response.User.Email);
        Assert.Equal("New User", response.User.FullName);
        Assert.Equal("S123", response.User.StudentCode);
        Assert.Equal("0123", response.User.Phone);
        Assert.Equal(UserRole.Applicant, response.User.Role);
        Assert.Null(response.User.ClubId);
        Assert.Null(response.User.ClubName);
        Assert.False(string.IsNullOrWhiteSpace(response.AccessToken));
        var stored = await _db.Users.AsNoTracking().SingleAsync(u => u.Email == "new@test.vn");
        Assert.Equal(response.User.Id, stored.Id);
        Assert.Equal(UserRole.Applicant, stored.Role);
        Assert.Null(stored.ClubId);
        Assert.NotEqual(request.Password, stored.PasswordHash);
        Assert.True(new Pbkdf2PasswordHasher().VerifyPassword(request.Password, stored.PasswordHash));
        await Assert.ThrowsAsync<ConflictException>(() => AuthService().RegisterAsync(
            request with { Email = "new@test.vn" }));
        Assert.Equal(1, await _db.Users.CountAsync(u => u.Email == "new@test.vn"));
    }

    [Theory]
    [InlineData("valid@test.vn", "short", "User")]
    [InlineData("no-at-sign", "Passw0rd!", "User")]
    [InlineData("a@@test.vn", "Passw0rd!", "User")]
    [InlineData("@test.vn", "Passw0rd!", "User")]
    [InlineData("user@", "Passw0rd!", "User")]
    [InlineData("valid@test.vn", "Passw0rd!", "  ")]
    [InlineData(null, "Passw0rd!", "User")]
    [InlineData("valid@test.vn", null, "User")]
    [InlineData("valid@test.vn", "Passw0rd!", null)]
    public async Task Register_InvalidInput_ThrowsBadRequest(string? email, string? password, string? name)
    {
        await Assert.ThrowsAsync<BadRequestException>(() => AuthService().RegisterAsync(
            new RegisterRequest(email!, password!, name!, null, null)));
        Assert.Equal(5, await _db.Users.CountAsync());
    }

    [Fact]
    public async Task Register_EmailInsertedAfterDuplicateCheck_ThrowsConflictException()
    {
        // Insert a competing registration between the service's pre-check and its INSERT.
        var interceptor = new CompetingRegistrationInterceptor(async () =>
        {
            _db.Users.Add(NewUser("race@test.vn", UserRole.Applicant, null));
            await _db.SaveChangesAsync();
        });
        await using var competingDb = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection).AddInterceptors(interceptor).Options);
        var service = new AuthService(competingDb, _currentUser,
            new JwtTokenGenerator(new JwtOptions { Key = JwtOptions.DevelopmentFallbackKey }),
            new Pbkdf2PasswordHasher());

        await Assert.ThrowsAsync<ConflictException>(() => service.RegisterAsync(
            new RegisterRequest("race@test.vn", "Passw0rd!", "Race", null, null)));
        Assert.Equal(1, await _db.Users.CountAsync(u => u.Email == "race@test.vn"));
    }

    [Fact]
    public async Task Login_ValidPassword_ReturnsJwtAndUserRole()
    {
        var response = await AuthService().LoginAsync(
            new LoginRequest($" {_managerA.Email.ToUpperInvariant()} ", "Passw0rd!"));

        Assert.Equal(_managerA.Id, response.User.Id);
        Assert.Equal(UserRole.ClubManager, response.User.Role);
        Assert.Equal(_clubA.Id, response.User.ClubId);
        Assert.Equal("Club A", response.User.ClubName);
        Assert.Equal(3, response.AccessToken.Split('.').Length);
        var token = new JwtSecurityTokenHandler().ReadJwtToken(response.AccessToken);
        Assert.Equal(_managerA.Id.ToString(), token.Subject);
        Assert.Contains(token.Claims, c => c.Type == "role" && c.Value == "ClubManager");
    }

    [Fact]
    public async Task Login_WrongPasswordOrUnknownEmail_ThrowsSameUnauthorized()
    {
        var wrongPassword = await Assert.ThrowsAsync<UnauthorizedException>(() => AuthService().LoginAsync(
            new LoginRequest(_managerA.Email, "wrong-password")));
        var unknownEmail = await Assert.ThrowsAsync<UnauthorizedException>(() => AuthService().LoginAsync(
            new LoginRequest("unknown@test.vn", "Passw0rd!")));

        Assert.Equal("Invalid email or password.", wrongPassword.Message);
        Assert.Equal(wrongPassword.Message, unknownEmail.Message);
    }

    [Fact]
    public async Task Login_NullPassword_ThrowsUnauthorized()
    {
        await Assert.ThrowsAsync<UnauthorizedException>(() => AuthService().LoginAsync(
            new LoginRequest(_managerA.Email, null!)));
    }

    [Fact]
    public async Task GetMe_ReturnsCurrentUser_AndThrowsUnauthorizedWhenUserMissing()
    {
        ActAs(_managerA);
        var response = await AuthService().GetMeAsync();
        Assert.Equal(_managerA.Id, response.Id);
        Assert.Equal("Club A", response.ClubName);
        Assert.Equal(UserRole.ClubManager, response.Role);

        ActAs(NewUser("missing@test.vn", UserRole.Applicant, null));
        await Assert.ThrowsAsync<UnauthorizedException>(() => AuthService().GetMeAsync());
    }

    [Fact]
    public async Task GetMe_Anonymous_ThrowsUnauthorized()
    {
        await Assert.ThrowsAsync<UnauthorizedException>(() => AuthService().GetMeAsync());
    }

    // ---- Clubs (Task 2) ----

    [Theory]
    [InlineData("CLB Âm Nhạc Đỉnh", "clb-am-nhac-dinh")]
    [InlineData("  Hội -- IT!! ", "hoi-it")]
    public async Task CreateClub_WithoutSlug_GeneratesAsciiSlugFromVietnameseName(string name, string slug)
    {
        ActAs(_admin);
        var club = await ClubService().CreateAsync(new CreateClubRequest(name, null, "Desc"));

        Assert.Equal(slug, club.Slug);
        Assert.Equal(name.Trim(), club.Name);
        Assert.True(club.IsActive);
        Assert.True(await _db.Clubs.AnyAsync(c => c.Id == club.Id && c.Slug == slug));
    }

    [Theory]
    [InlineData("!!!", null)]
    [InlineData("Valid Name", "***")]
    [InlineData("   ", null)]
    public async Task CreateClub_EmptyNameOrSlug_ThrowsBadRequest(string name, string? slug)
    {
        ActAs(_admin);
        await Assert.ThrowsAsync<BadRequestException>(() =>
            ClubService().CreateAsync(new CreateClubRequest(name, slug, "Desc")));
    }

    [Theory]
    [InlineData("Club A", "brand-new")]
    [InlineData("Brand New", "Club-A")]
    public async Task CreateClub_DuplicateNameOrSlug_ThrowsConflict(string name, string slug)
    {
        ActAs(_admin);
        await Assert.ThrowsAsync<ConflictException>(() =>
            ClubService().CreateAsync(new CreateClubRequest(name, slug, "Desc")));
        Assert.Equal(3, await _db.Clubs.CountAsync());
    }

    [Fact]
    public async Task UpdateClub_NullSlug_KeepsExistingSlug_AndSelfNameNotConflict()
    {
        ActAs(_admin);
        var updated = await ClubService().UpdateAsync(
            _clubA.Id, new UpdateClubRequest("Club A", null, "New desc", false));

        Assert.Equal("club-a", updated.Slug);
        Assert.Equal("New desc", updated.Description);
        Assert.False(updated.IsActive);

        await Assert.ThrowsAsync<ConflictException>(() => ClubService().UpdateAsync(
            _clubA.Id, new UpdateClubRequest("Club A", "club-b", "x", true)));
    }

    [Fact]
    public async Task GetClub_Unknown_ThrowsNotFound()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => ClubService().GetByIdAsync(Guid.NewGuid()));
        await Assert.ThrowsAsync<NotFoundException>(() => ClubService().UpdateAsync(
            Guid.NewGuid(), new UpdateClubRequest("X", null, "x", true)));
    }

    [Fact]
    public async Task ListClubs_Anonymous_ReturnsAllOrderedByName()
    {
        var clubs = await ClubService().ListAsync();

        Assert.Equal(new[] { "Club A", "Club B", "Inactive Club" }, clubs.Select(c => c.Name));
        Assert.Equal("club-a", (await ClubService().GetByIdAsync(_clubA.Id)).Slug);
    }

    // ---- AccessControl (Task 3) ----

    [Theory]
    [InlineData(UserRole.ClubManager)]
    [InlineData(UserRole.Interviewer)]
    public async Task AssignRole_ClubManagerWithoutClubId_ThrowsBadRequestException(UserRole role)
    {
        ActAs(_admin);
        await Assert.ThrowsAsync<BadRequestException>(() => AccessControlService().AssignRoleAsync(
            _applicant.Id, new AssignUserRoleRequest(role, null)));
        var stored = await _db.Users.AsNoTracking().SingleAsync(u => u.Id == _applicant.Id);
        Assert.Equal(UserRole.Applicant, stored.Role);
    }

    [Fact]
    public async Task AssignRole_InterviewerToUnknownClub_ThrowsNotFound()
    {
        ActAs(_admin);
        await Assert.ThrowsAsync<NotFoundException>(() => AccessControlService().AssignRoleAsync(
            _applicant.Id, new AssignUserRoleRequest(UserRole.Interviewer, Guid.NewGuid())));
    }

    [Fact]
    public async Task AssignRole_ApplicantToInterviewer_SetsRoleAndClub()
    {
        ActAs(_admin);
        var result = await AccessControlService().AssignRoleAsync(
            _applicant.Id, new AssignUserRoleRequest(UserRole.Interviewer, _clubB.Id));

        Assert.Equal(UserRole.Interviewer, result.Role);
        Assert.Equal(_clubB.Id, result.ClubId);
        Assert.Equal("Club B", result.ClubName);
    }

    [Theory]
    [InlineData(UserRole.Applicant)]
    [InlineData(UserRole.Admin)]
    public async Task AssignRole_ToApplicantOrAdmin_ClearsClubId(UserRole role)
    {
        ActAs(_admin);
        var result = await AccessControlService().AssignRoleAsync(
            _managerA.Id, new AssignUserRoleRequest(role, _clubA.Id));

        Assert.Equal(role, result.Role);
        Assert.Null(result.ClubId);
        Assert.Null(result.ClubName);
        Assert.Null((await _db.Users.AsNoTracking().SingleAsync(u => u.Id == _managerA.Id)).ClubId);
    }

    [Fact]
    public async Task AssignRole_AdminDemotesSelf_ThrowsBadRequest()
    {
        ActAs(_admin);
        await Assert.ThrowsAsync<BadRequestException>(() => AccessControlService().AssignRoleAsync(
            _admin.Id, new AssignUserRoleRequest(UserRole.ClubManager, _clubA.Id)));

        var same = await AccessControlService().AssignRoleAsync(
            _admin.Id, new AssignUserRoleRequest(UserRole.Admin, null));
        Assert.Equal(UserRole.Admin, same.Role);
    }

    [Fact]
    public async Task AssignRole_UnknownUser_ThrowsNotFound()
    {
        ActAs(_admin);
        await Assert.ThrowsAsync<NotFoundException>(() => AccessControlService().AssignRoleAsync(
            Guid.NewGuid(), new AssignUserRoleRequest(UserRole.Applicant, null)));
    }

    [Fact]
    public async Task ListUsers_ReturnsClubName()
    {
        ActAs(_admin);
        var users = await AccessControlService().ListUsersAsync();

        Assert.Equal(5, users.Count);
        Assert.Equal("Club A", users.Single(u => u.Id == _managerA.Id).ClubName);
        Assert.Null(users.Single(u => u.Id == _applicant.Id).ClubName);
    }

    // ---- Campaigns (Task 4) ----

    [Fact]
    public async Task UpdateCampaign_ClubManagerFromDifferentClub_ThrowsForbiddenException()
    {
        ActAs(_managerB);
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            CampaignService().UpdateAsync(_openA.Id, UpdateRequest("Hijack")));
        await Assert.ThrowsAsync<ForbiddenException>(() => CampaignService().UpdateStatusAsync(
            _openA.Id, new UpdateCampaignStatusRequest(CampaignStatus.Closed)));
        var openA = await _db.Campaigns.AsNoTracking().SingleAsync(c => c.Id == _openA.Id);
        Assert.Equal("Open A", openA.Title);
    }

    [Fact]
    public async Task ListCampaigns_Anonymous_HidesDrafts()
    {
        var ids = (await CampaignService().ListAsync()).Select(c => c.Id).ToHashSet();
        Assert.Equal(new HashSet<Guid> { _openA.Id, _closedB.Id }, ids);
        Assert.Empty(await CampaignService().ListAsync(status: CampaignStatus.Draft));

        ActAs(_interviewerA);
        Assert.DoesNotContain(await CampaignService().ListAsync(), c => c.Status == CampaignStatus.Draft);
    }

    [Fact]
    public async Task ListCampaigns_ClubManager_SeesOwnDraftOnly()
    {
        ActAs(_managerA);
        var campaigns = await CampaignService().ListAsync();

        Assert.Contains(campaigns, c => c.Id == _draftA.Id);
        Assert.DoesNotContain(campaigns, c => c.Id == _draftB.Id);
        var openA = campaigns.Single(c => c.Id == _openA.Id);
        Assert.Equal(1, openA.ApplicationCount);
        Assert.Equal("Club A", openA.ClubName);
        Assert.Equal(new[] { _openA.Id }, (await CampaignService().ListAsync(
            clubId: _clubA.Id, status: CampaignStatus.Open)).Select(c => c.Id));
    }

    [Fact]
    public async Task ListCampaigns_Admin_SeesAll()
    {
        ActAs(_admin);
        Assert.Equal(4, (await CampaignService().ListAsync()).Count);
        Assert.Equal(_draftB.Id, (await CampaignService().GetByIdAsync(_draftB.Id)).Id);
    }

    [Fact]
    public async Task GetCampaign_DraftAsAnonymous_ThrowsNotFound()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => CampaignService().GetByIdAsync(_draftA.Id));
        Assert.Equal(_openA.Id, (await CampaignService().GetByIdAsync(_openA.Id)).Id);

        ActAs(_managerB);
        await Assert.ThrowsAsync<NotFoundException>(() => CampaignService().GetByIdAsync(_draftA.Id));
    }

    [Fact]
    public async Task CreateCampaign_ClubManager_ForcesOwnClubId()
    {
        ActAs(_managerA);
        var created = await CampaignService().CreateAsync(CreateRequest(_clubB.Id));

        Assert.Equal(_clubA.Id, created.ClubId);
        Assert.Equal(CampaignStatus.Draft, created.Status);
        Assert.Equal("Club A", created.ClubName);
        Assert.Equal(0, created.ApplicationCount);
    }

    [Fact]
    public async Task CreateCampaign_Admin_MissingClubId_BadRequest()
    {
        ActAs(_admin);
        await Assert.ThrowsAsync<BadRequestException>(() =>
            CampaignService().CreateAsync(CreateRequest(null)));
        await Assert.ThrowsAsync<NotFoundException>(() =>
            CampaignService().CreateAsync(CreateRequest(Guid.NewGuid())));
    }

    [Fact]
    public async Task CreateCampaign_InactiveClub_BadRequest()
    {
        ActAs(_admin);
        await Assert.ThrowsAsync<BadRequestException>(() =>
            CampaignService().CreateAsync(CreateRequest(_inactiveClub.Id)));
    }

    [Fact]
    public async Task CreateCampaign_PastDeadlineOrBlankTitle_BadRequest()
    {
        ActAs(_admin);
        await Assert.ThrowsAsync<BadRequestException>(() => CampaignService().CreateAsync(
            CreateRequest(_clubA.Id) with { ApplicationDeadlineUtc = DateTime.UtcNow.AddMinutes(-1) }));
        await Assert.ThrowsAsync<BadRequestException>(() => CampaignService().CreateAsync(
            CreateRequest(_clubA.Id) with { Round2Title = " " }));
    }

    [Fact]
    public async Task CreateCampaign_ClubManagerWithoutClub_ThrowsForbidden()
    {
        var orphan = NewUser("orphan@test.vn", UserRole.ClubManager, null);
        ActAs(orphan);
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            CampaignService().CreateAsync(CreateRequest(_clubA.Id)));
    }

    [Fact]
    public async Task UpdateCampaign_PastDeadlineUnchanged_Succeeds()
    {
        var past = DateTime.UtcNow.AddDays(-3);
        await _db.Campaigns.Where(c => c.Id == _closedB.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.ApplicationDeadlineUtc, past));
        ActAs(_admin);
        var stored = await _db.Campaigns.AsNoTracking().SingleAsync(c => c.Id == _closedB.Id);

        var updated = await CampaignService().UpdateAsync(
            _closedB.Id,
            UpdateRequest("Typo fixed") with { ApplicationDeadlineUtc = stored.ApplicationDeadlineUtc });
        Assert.Equal("Typo fixed", updated.Title);

        await Assert.ThrowsAsync<BadRequestException>(() => CampaignService().UpdateAsync(
            _closedB.Id, UpdateRequest("x") with { ApplicationDeadlineUtc = past.AddDays(1) }));
    }

    [Fact]
    public async Task UpdateStatus_ValidPath_DraftOpenClosedOpen()
    {
        ActAs(_managerA);
        foreach (var status in new[] { CampaignStatus.Open, CampaignStatus.Closed, CampaignStatus.Open })
        {
            var result = await CampaignService().UpdateStatusAsync(
                _draftA.Id, new UpdateCampaignStatusRequest(status));
            Assert.Equal(status, result.Status);
        }

        var same = await CampaignService().UpdateStatusAsync(
            _draftA.Id, new UpdateCampaignStatusRequest(CampaignStatus.Open));
        Assert.Equal(CampaignStatus.Open, same.Status);
    }

    [Theory]
    [InlineData(CampaignStatus.Open, CampaignStatus.Draft)]
    [InlineData(CampaignStatus.Closed, CampaignStatus.Draft)]
    [InlineData(CampaignStatus.Draft, CampaignStatus.Closed)]
    public async Task UpdateStatus_OpenToDraft_ThrowsBadRequest(CampaignStatus from, CampaignStatus to)
    {
        var campaign = new[] { _openA, _closedB, _draftA }.Single(c => c.Status == from);
        ActAs(_admin);
        await Assert.ThrowsAsync<BadRequestException>(() => CampaignService().UpdateStatusAsync(
            campaign.Id, new UpdateCampaignStatusRequest(to)));
    }

    [Fact]
    public async Task UpdateStatus_ReopenAfterDeadline_ThrowsBadRequest()
    {
        var past = DateTime.UtcNow.AddDays(-1);
        await _db.Campaigns.Where(c => c.Id == _closedB.Id || c.Id == _draftB.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.ApplicationDeadlineUtc, past));
        ActAs(_managerB);

        await Assert.ThrowsAsync<BadRequestException>(() => CampaignService().UpdateStatusAsync(
            _closedB.Id, new UpdateCampaignStatusRequest(CampaignStatus.Open)));
        await Assert.ThrowsAsync<BadRequestException>(() => CampaignService().UpdateStatusAsync(
            _draftB.Id, new UpdateCampaignStatusRequest(CampaignStatus.Open)));
    }

    [Fact]
    public async Task UpdateCampaign_Unknown_ThrowsNotFound()
    {
        ActAs(_admin);
        await Assert.ThrowsAsync<NotFoundException>(() =>
            CampaignService().UpdateAsync(Guid.NewGuid(), UpdateRequest("x")));
    }

    // ---- Final review fixes ----

    [Fact]
    public async Task UpdateCampaign_PastDeadlineResentAtMinutePrecision_Succeeds()
    {
        // FE round-trips the deadline through <input type="datetime-local">, dropping seconds.
        var past = new DateTime(2025, 1, 15, 9, 30, 42, 123, DateTimeKind.Utc);
        await _db.Campaigns.Where(c => c.Id == _closedB.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.ApplicationDeadlineUtc, past));
        ActAs(_admin);

        var resent = UpdateRequest("Typo fixed") with
        {
            ApplicationDeadlineUtc = new DateTime(2025, 1, 15, 9, 30, 0)
        };
        var updated = await CampaignService().UpdateAsync(_closedB.Id, resent);

        Assert.Equal("Typo fixed", updated.Title);
    }

    [Fact]
    public async Task Register_FieldLongerThanColumn_ThrowsBadRequest()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => AuthService().RegisterAsync(
            new RegisterRequest("long@test.vn", "Passw0rd!", "Long", null, new string('9', 33))));
        await Assert.ThrowsAsync<BadRequestException>(() => AuthService().RegisterAsync(
            new RegisterRequest("long@test.vn", "Passw0rd!", new string('n', 201), null, null)));
    }

    [Fact]
    public async Task CreateClub_FieldLongerThanColumn_ThrowsBadRequest()
    {
        ActAs(_admin);
        await Assert.ThrowsAsync<BadRequestException>(() => ClubService().CreateAsync(
            new CreateClubRequest("Long Club", null, new string('d', 2001))));
        await Assert.ThrowsAsync<BadRequestException>(() => ClubService().CreateAsync(
            new CreateClubRequest(new string('n', 201), null, "d")));
    }

    [Fact]
    public async Task CreateOrUpdateCampaign_FieldLongerThanColumn_ThrowsBadRequest()
    {
        ActAs(_admin);
        await Assert.ThrowsAsync<BadRequestException>(() => CampaignService().CreateAsync(
            CreateRequest(_clubA.Id) with { Title = new string('t', 251) }));
        await Assert.ThrowsAsync<BadRequestException>(() => CampaignService().UpdateAsync(
            _openA.Id, UpdateRequest("ok") with { Description = new string('d', 4001) }));
        await Assert.ThrowsAsync<BadRequestException>(() => CampaignService().UpdateAsync(
            _openA.Id, UpdateRequest("ok") with { Round1Title = new string('r', 201) }));
    }

    private static CreateCampaignRequest CreateRequest(Guid? clubId) => new(
        clubId, "New campaign", "Desc", DateTime.UtcNow.AddDays(10), "Round 1", "Round 2");

    private static UpdateCampaignRequest UpdateRequest(string title) => new(
        title, "Desc", DateTime.UtcNow.AddDays(10), "Round 1", "Round 2");

    private AuthService AuthService() => new(_db, _currentUser,
        new JwtTokenGenerator(new JwtOptions { Key = JwtOptions.DevelopmentFallbackKey }),
        new Pbkdf2PasswordHasher());

    private ClubService ClubService() => new(_db, _currentUser);
    private AccessControlService AccessControlService() => new(_db, _currentUser);
    private CampaignService CampaignService() => new(_db, _currentUser);

    private void ActAs(User user)
    {
        _currentUser.UserId = user.Id;
        _currentUser.Role = user.Role;
        _currentUser.ClubId = user.ClubId;
        _db.ChangeTracker.Clear();
    }

    private void ActAsAnonymous()
    {
        _currentUser.UserId = Guid.Empty;
        _currentUser.Role = UserRole.Applicant;
        _currentUser.ClubId = null;
        _db.ChangeTracker.Clear();
    }

    private static User NewUser(string email, UserRole role, Guid? clubId) => new()
    {
        Id = Guid.NewGuid(), Email = email, FullName = email.Split('@')[0],
        PasswordHash = new Pbkdf2PasswordHasher().HashPassword("Passw0rd!"),
        Role = role, ClubId = clubId
    };

    private static Campaign NewCampaign(Club club, string title, CampaignStatus status) => new()
    {
        Id = Guid.NewGuid(), ClubId = club.Id, Title = title, Status = status,
        ApplicationDeadlineUtc = DateTime.UtcNow.AddDays(7)
    };

    private sealed class FakeCurrentUser : ICurrentUserService
    {
        public Guid UserId { get; set; }
        public UserRole Role { get; set; }
        public Guid? ClubId { get; set; }
        public bool IsAuthenticated => UserId != Guid.Empty;
    }

    private sealed class CompetingRegistrationInterceptor(Func<Task> insertUser) : SaveChangesInterceptor
    {
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            await insertUser();
            return result;
        }
    }
}
