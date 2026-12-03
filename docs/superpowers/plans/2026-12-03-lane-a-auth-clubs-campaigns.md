# Lane A — Auth, Clubs, AccessControl & Campaigns Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Context:** Plan Task 3 (Member 2 — Duy). The 4 Lane A services/controllers are `NotImplementedException` stubs; the merged FE (`frontend/src/lib/api/client.ts`) already calls them. Design decisions (Draft visibility, strict status transitions, self-demote guard, slug rules) were approved in the design doc.

**Goal:** Implement the 14 Lane A endpoints with tenant/role rules, pinned by SQLite unit tests.

**Architecture:** Same pattern as merged Lane C: services query `IAppDbContext` directly, read caller from `ICurrentUserService`, throw `AppException` subclasses; thin controllers with `[Authorize(Roles=...)]`. Helpers are `private static` in the owning service.

**Tech Stack:** .NET 10, EF Core 10, xUnit 2.9, `Microsoft.EntityFrameworkCore.Sqlite` (already referenced by UnitTests).

**Spec:** `docs/superpowers/specs/2026-12-03-lane-a-auth-clubs-campaigns-design.md` (commit `7d02509`, branch `feat/duy-auth-clubs-campaigns`).

**Plan file location after approval:** copy to `docs/superpowers/plans/2026-12-03-lane-a-auth-clubs-campaigns.md` and commit with Task 1.

## Global Constraints

- Edit only Lane A paths: `API/Controllers/{Auth,Clubs,AccessControl,Campaigns}Controller.cs`, `Application/Services/{Auth,Club,AccessControl,Campaign}Service.cs`, `backend/tests/**/LaneA*Tests.cs`, plus `docs/ai-logs/2026-12-03-duy-auth-clubs-campaigns.md` and the plan doc.
- Do not change DTOs, interfaces, entities, `AppDbContext`, DI. Existing constructors of the 4 services stay as they are.
- Errors: `BadRequestException` / `UnauthorizedException` / `ForbiddenException` / `NotFoundException` / `ConflictException` (`Application/Common/Exceptions`), each taking a `string message`.
- Times: `DateTime.UtcNow` only.
- `ICurrentUserService.UserId` / `.Role` throw when anonymous → check `IsAuthenticated` first.
- Hashing: `IPasswordHasher` (`HashPassword`, `VerifyPassword(password, hash)`); tokens: `IJwtTokenGenerator.GenerateToken(User)`.
- No `--no-verify`, no push to `main`. Lines ≤ 110 chars.

## Review Focus

1. Expired/garbage Bearer token on `GET /api/campaigns` → must answer 200 as anonymous, not 401 (FE always sends a stored token). Pinned by `[AllowAnonymous]` + manual curl in Task 5.
2. Two concurrent registrations with the same email → unique index `DbUpdateException` must become 409, not 500. `AuthService` catches `DbUpdateException` on `SaveChangesAsync` → `ConflictException`. (Same for club Name/Slug in `ClubService`.)
3. Club name of only symbols (`"!!!"`) → slug empty → 400. Test in Task 2.
4. Editing a Closed campaign whose deadline already passed (typo fix) → would be blocked by "deadline > now". **Plan call:** on update, check `ApplicationDeadlineUtc > now` only when the value changed. Test in Task 4.
5. ClubManager whose `ClubId` is null (data drift) creating a campaign → 403, not a null-ref. Test in Task 4.

---

## Shared test fixture (built in Task 1, extended later)

File: `backend/tests/ClubRecruitment.UnitTests/LaneAAuthAndCampaignTests.cs`, `public sealed class LaneAAuthAndCampaignTests : IAsyncLifetime`, copied pattern from `LaneCEvaluationsAndResultsTests` (SQLite `DataSource=:memory:`, `EnsureCreatedAsync`, private `FakeCurrentUser` with `IsAuthenticated => UserId != Guid.Empty`).

Seed: `_clubA` ("Club A", `club-a`), `_clubB` ("Club B", `club-b`), `_inactiveClub` (`IsActive=false`); users `_admin`, `_managerA`(clubA), `_managerB`(clubB), `_interviewerA`(clubA), `_applicant` — passwords hashed with real `Pbkdf2PasswordHasher` ("Passw0rd!"); campaigns `_openA` (Open, clubA), `_draftA` (Draft, clubA), `_draftB` (Draft, clubB), `_closedB` (Closed, clubB), deadlines `UtcNow+7d`; one `Application` on `_openA`.

Helpers: `ActAs(User)`, `ActAsAnonymous()`, factories `AuthService()`, `ClubService()`, `AccessControlService()`, `CampaignService()` (Auth uses `new JwtTokenGenerator(new JwtOptions { Key = JwtOptions.DevelopmentFallbackKey })` and `new Pbkdf2PasswordHasher()`).

---

### Task 1: Auth (service + controller)

**Files:** Modify `Application/Services/AuthService.cs`, `API/Controllers/AuthController.cs`; Create test file + fixture above.

**Interfaces:** Produces `POST /api/auth/register` (anonymous, 200 `AuthResponse`), `POST /api/auth/login` (anonymous, 200 `AuthResponse`), `GET /api/auth/me` (`[Authorize]`, `UserSummaryDto`). Private static `string NormalizeEmail(string)` = `Trim().ToLowerInvariant()`.

- [ ] **Step 1: Write failing tests**
  - `Register_CreatesApplicantAndRejectsDuplicateEmail_WithConflictException`: register `" New@Test.VN "` → `User.Role == Applicant`, `User.Email == "new@test.vn"`, `ClubId == null`, `AccessToken` non-empty, DB has 1 such user; second register with `"new@test.vn"` → `ConflictException`.
  - `Register_InvalidInput_ThrowsBadRequest` (`[Theory]`): password `"short"`, email `"no-at-sign"`, FullName `"  "`.
  - `Login_ValidPassword_ReturnsJwtAndUserRole`: `_managerA` with email in upper case → `User.Role == ClubManager`, `User.ClubName == "Club A"`, token has 3 dot-separated parts.
  - `Login_WrongPasswordOrUnknownEmail_ThrowsSameUnauthorized`: both throw `UnauthorizedException` with equal `Message`.
  - `GetMe_ReturnsCurrentUser_AndThrowsUnauthorizedWhenUserMissing`.
- [ ] **Step 2:** `dotnet test backend/ClubRecruitment.sln --filter LaneAAuthAndCampaignTests` → FAIL (`NotImplementedException`).
- [ ] **Step 3: Implement `AuthService`** — validation per spec (email contains single `@` with text both sides, `Password.Length >= 8`, non-empty `FullName`); trims optional `StudentCode`/`Phone`; `DbUpdateException` on save → `ConflictException`. Login message exactly `"Invalid email or password."`. `GetMeAsync` loads user `Include(Club)`.
- [ ] **Step 4: Implement `AuthController`** — `[Route("api/auth")]`; `register`/`login` `[AllowAnonymous]`; `me` `[Authorize]`.
- [ ] **Step 5:** run filter → PASS; `dotnet build backend/ClubRecruitment.sln` 0 errors.
- [ ] **Step 6: Commit** `feat(lane-a): auth register/login/me` (include plan doc copy).

### Task 2: Clubs (service + controller)

**Files:** Modify `Application/Services/ClubService.cs`, `API/Controllers/ClubsController.cs`; tests appended.

**Interfaces:** `GET /api/clubs` and `GET /api/clubs/{clubId:guid}` `[AllowAnonymous]`; `POST` (201, `CreatedAtAction` → GetById) and `PUT {clubId:guid}` `[Authorize(Roles="Admin")]`. Private static `string ToSlug(string)`.

- [ ] **Step 1: Failing tests**
  - `CreateClub_WithoutSlug_GeneratesAsciiSlugFromVietnameseName`: `"CLB Âm Nhạc Đỉnh"` → `"clb-am-nhac-dinh"`; `"  Hội -- IT!! "` → `"hoi-it"`.
  - `CreateClub_SymbolOnlyName_ThrowsBadRequest`: `"!!!"`.
  - `CreateClub_DuplicateNameOrSlug_ThrowsConflict` (`[Theory]`: name `"Club A"`; slug `"Club-A"` normalizes to `club-a`).
  - `UpdateClub_NullSlug_KeepsExistingSlug_AndSelfNameNotConflict`.
  - `GetClub_Unknown_ThrowsNotFound`.
- [ ] **Step 2:** run → FAIL.
- [ ] **Step 3: Implement** — `ToSlug`: `Normalize(FormD)`, drop `NonSpacingMark`, map `đ/Đ→d`, lowercase, non `[a-z0-9]` runs → `-`, trim `-`; empty → `BadRequestException`. List ordered by `Name`. Duplicate check excludes self on update; also catch `DbUpdateException` → 409.
- [ ] **Step 4: Controller.**  **Step 5:** run → PASS.  **Step 6: Commit** `feat(lane-a): clubs CRUD with slug`.

### Task 3: AccessControl (service + controller)

**Files:** Modify `Application/Services/AccessControlService.cs`, `API/Controllers/AccessControlController.cs`; tests appended.

**Interfaces:** Class-level `[Authorize(Roles="Admin")]`, `[Route("api/access-control")]`; `GET users`, `PUT users/{userId:guid}/role` body `AssignUserRoleRequest`.

- [ ] **Step 1: Failing tests**
  - `AssignRole_ClubManagerWithoutClubId_ThrowsBadRequestException`.
  - `AssignRole_InterviewerToUnknownClub_ThrowsNotFound`.
  - `AssignRole_ToApplicantOrAdmin_ClearsClubId` (`[Theory]`, start from `_managerA`).
  - `AssignRole_AdminDemotesSelf_ThrowsBadRequest`; Admin assigning `Admin` to self is allowed.
  - `AssignRole_UnknownUser_ThrowsNotFound`.
  - `ListUsers_ReturnsClubName`.
- [ ] **Step 2:** FAIL. **Step 3: Implement** (order by `CreatedAtUtc`; set `UpdatedAtUtc` only if `AppDbContext` doesn't). **Step 4: Controller.** **Step 5:** PASS. **Step 6: Commit** `feat(lane-a): admin role assignment`.

### Task 4: Campaigns (service + controller)

**Files:** Modify `Application/Services/CampaignService.cs`, `API/Controllers/CampaignsController.cs`; tests appended.

**Interfaces:** `[Route("api/campaigns")]`; `GET` `[AllowAnonymous]` with `[FromQuery] Guid? clubId, [FromQuery] CampaignStatus? status`; `GET {campaignId:guid}` `[AllowAnonymous]`; `POST` (201), `PUT {campaignId:guid}`, `PATCH {campaignId:guid}/status` all `[Authorize(Roles="Admin,ClubManager")]`. Private helpers: `IQueryable<Campaign> VisibleTo(IQueryable<Campaign>)`, `static bool IsAllowedTransition(CampaignStatus from, CampaignStatus to)`, `Campaign` load + `EnsureCanManage(Campaign)`.

Visibility: anonymous / Applicant / Interviewer → `Status != Draft`; ClubManager → `Status != Draft || ClubId == currentUser.ClubId`; Admin → all. Hidden on GetById → `NotFoundException`. `ApplicationCount` via `Applications.Count()` in projection. List ordered `CreatedAtUtc` desc.

Transitions: `Draft→Open` and `Closed→Open` require `ApplicationDeadlineUtc > now`; `Open→Closed`; same status → return current DTO; everything else → `BadRequestException`.

- [ ] **Step 1: Failing tests**
  - `UpdateCampaign_ClubManagerFromDifferentClub_ThrowsForbiddenException` (`_managerB` updates `_openA`).
  - `ListCampaigns_Anonymous_HidesDrafts` → ids = {`_openA`, `_closedB`}; with `status: Draft` → empty.
  - `ListCampaigns_ClubManager_SeesOwnDraftOnly` → contains `_draftA`, not `_draftB`; `_openA.ApplicationCount == 1`.
  - `ListCampaigns_Admin_SeesAll` → 4.
  - `GetCampaign_DraftAsAnonymous_ThrowsNotFound`.
  - `CreateCampaign_ClubManager_ForcesOwnClubId` (request `ClubId = _clubB.Id` → result `ClubId == _clubA.Id`, `Status == Draft`).
  - `CreateCampaign_Admin_MissingClubId_BadRequest`; `_InactiveClub_BadRequest`; `_PastDeadline_BadRequest`.
  - `CreateCampaign_ClubManagerWithoutClub_ThrowsForbidden` (Review Focus 5).
  - `UpdateCampaign_PastDeadlineUnchanged_Succeeds` (Review Focus 4; set `_closedB` deadline to past, Admin edits title).
  - `UpdateStatus_ValidPath_DraftOpenClosedOpen` on `_draftA`.
  - `UpdateStatus_OpenToDraft_ThrowsBadRequest`; `UpdateStatus_ReopenAfterDeadline_ThrowsBadRequest`.
- [ ] **Step 2:** FAIL. **Step 3: Implement service.** **Step 4: Controller.** **Step 5:** full `dotnet test backend/ClubRecruitment.sln` → all green (Lane C + backbone tests still pass). **Step 6: Commit** `feat(lane-a): campaigns with visibility and strict status transitions`.

### Task 5: Verify end-to-end, AI log, PR

**Files:** Create `docs/ai-logs/2026-12-03-duy-auth-clubs-campaigns.md` from `docs/ai-logs/TEMPLATE.md`.

- [ ] **Step 1:** `dotnet build backend/ClubRecruitment.sln -c Release` → 0 warnings/errors; `dotnet test backend/ClubRecruitment.sln` → all pass.
- [ ] **Step 2: Smoke on local API** (Postgres via `compose.yaml`, seeded admin from `DbSeeder`): `curl` register → login → `GET /api/auth/me`; `GET /api/campaigns` with header `Authorization: Bearer garbage` → 200 (Review Focus 1); Admin `POST /api/clubs` → 201.
- [ ] **Step 3:** Fill AI log (tools/models, decisions, files, verification outputs, human review). Commit `docs(ai-log): lane A auth/clubs/campaigns`.
- [ ] **Step 4:** Ask Duy before `git push -u origin feat/duy-auth-clubs-campaigns` and `gh pr create` with `.github/pull_request_template.md`; request review from M1/An/Hưng.

## Execution & delegation

- Codex (`codex exec --sandbox workspace-write`, no package installs, `--no-restore`): Tasks 1→4 **sequentially** (shared test file), one run per task with that task's section + Global Constraints as prompt.
- agy: draft AI log skeleton from the template + design doc in parallel (file-write only); Claude fills verification outputs.
- Claude: review each Codex diff (lane paths only, security rules), run `dotnet test` after every task, do Task 5 smoke + PR text.
