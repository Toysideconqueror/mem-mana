# Lane A — Auth, Clubs, AccessControl & Campaigns: Design

- **Owner:** Member 2 — Duy | **Branch:** `feat/duy-auth-clubs-campaigns`
- **Implements:** Plan Task 3 (`docs/superpowers/plans/2026-12-02-clubpass-4member-2round-deploy.md`)
- **Status:** Approved decisions from design discussion, 2026-12-03

## Intent

Replace the `NotImplementedException` stubs of the 4 Lane A services and controllers so the merged
frontend (M1) and Lanes B/C can register, log in, browse clubs/campaigns, and let Admin/ClubManager
manage clubs, roles and campaigns. Frozen DTOs and interfaces stay unchanged.

## Goals / Non-goals / Anti-goals

- **Goals:** all Task 3 endpoints plus `GET /api/clubs/{clubId}` (the FE calls it; `IClubService.GetByIdAsync`
  already exists); tenant isolation for ClubManager; TDD with SQLite in-memory unit tests.
- **Non-goals:** refresh tokens, password reset, email verification, deleting clubs/users/campaigns,
  deferred stubs (Departments, ApplicationForms, Profile, Screening).
- **Anti-goals:** Draft campaigns visible to the public; any edit outside Lane A paths; leaking whether an
  email exists on login; raw DB exceptions (unique index violations) reaching the client.

## Constraints

- Lane A paths only (see `AGENTS.md` §2). Helpers stay `private static` inside the owning service.
- Errors via `AppException` subclasses only. All times UTC (`DateTime.UtcNow`).
- Password hashing uses the backbone's `IPasswordHasher` (Pbkdf2, registered in DI) — not
  `PasswordHasher<User>` as the plan text says.
- `GetByIdAsync` for campaigns returns `CampaignDto` (frozen interface); the plan's `CampaignDetailDto` does not exist.
- `ICurrentUserService.UserId` / `Role` **throw `UnauthorizedException` when anonymous**: always check
  `IsAuthenticated` first on public endpoints.

## Approaches

1. **Chosen — follow the merged Lane C pattern:** services query `IAppDbContext` directly and enforce
   role/club rules from `ICurrentUserService`; thin controllers with `[Authorize(Roles=...)]`;
   unit tests on SQLite in-memory with a `FakeCurrentUser` (as in `LaneCEvaluationsAndResultsTests`).
2. *Port services from `feat/backend-club-recruitment`:* rejected — different interfaces
   (`ICurrentUserContext`, shared utilities); adapting costs more than rewriting. Logic used as reference only.
3. *Shared helpers in `Application/Common`:* rejected — outside the lane (needs an M1 contract PR) and no other consumer.
4. *PostgreSQL integration tests:* rejected for this lane — no row locking/concurrency concerns; SQLite is enough.

## Behaviour

### Auth (`/api/auth`)
- `POST register` (anonymous): trim + lowercase email; validate email shape, `Password.Length >= 8`,
  non-empty `FullName` → else 400. Duplicate email → 409. Always `Role = Applicant`, `ClubId = null`.
  Returns `AuthResponse` with JWT from `IJwtTokenGenerator`.
- `POST login` (anonymous): normalize email; unknown email **or** wrong password → same 401
  `"Invalid email or password."`.
- `GET me` (`[Authorize]`): load user from DB (with club name); missing user → 401.

### Clubs (`/api/clubs`)
- `GET` and `GET {clubId}` public. List ordered by `Name`. Unknown id → 404.
- `POST` / `PUT {clubId}` Admin only. `POST` returns 201.
- Slug: if provided, normalize it; if omitted on create, generate from `Name`. Normalization: strip Vietnamese
  diacritics (incl. `đ→d`), lowercase, non-alphanumerics → `-`, collapse repeats, trim `-`.
  Example: `"CLB Âm Nhạc"` → `clb-am-nhac`. Empty result → 400.
- On `PUT`, `Slug == null` keeps the existing slug *(builder call made in design)*.
- Duplicate `Name` or `Slug` (both unique-indexed) → 409, checked before `SaveChanges` (excluding self on update).

### AccessControl (`/api/access-control`, Admin only)
- `GET users`: all users with club name, ordered by `CreatedAtUtc`.
- `PUT users/{userId}/role`: unknown user → 404.
  - `ClubManager` / `Interviewer`: `ClubId` required (missing → 400), club must exist (→ 404).
  - `Admin` / `Applicant`: `ClubId` cleared to `null`.
  - Admin changing **their own** role to anything other than `Admin` → 400 (prevents locking out all admins).

### Campaigns (`/api/campaigns`)
- **Visibility (`GET` list and `GET {id}`, `[AllowAnonymous]`, token honoured if sent):**
  | Caller | Sees |
  |---|---|
  | Anonymous, Applicant, Interviewer | `Open` + `Closed` of all clubs |
  | ClubManager | `Open` + `Closed` of all clubs, plus `Draft` of own club |
  | Admin | everything |
  Hidden Draft on `GET {id}` → **404** (not 403, to avoid revealing existence). `?clubId=` and `?status=`
  filter within what the caller can see (e.g. anonymous `?status=Draft` → empty list).
  `ApplicationCount` = number of applications of the campaign. List ordered by `CreatedAtUtc` desc.
- **Create** (Admin, ClubManager) → 201: ClubManager's `ClubId` is forced to their own (request value ignored);
  Admin must send `ClubId` (missing → 400; unknown → 404). Club must be active (→ 400).
  Non-empty `Title`, `Round1Title`, `Round2Title`; `ApplicationDeadlineUtc > now` → else 400. New status `Draft`.
- **Update** (Admin, ClubManager): same field validation as create; ClubManager on another club's campaign → 403.
- **Status** (Admin, ClubManager, same 403 rule) — strict transitions:
  - `Draft → Open` (deadline must be in the future), `Open → Closed`, `Closed → Open` (only if deadline not passed).
  - Anything else (incl. `→ Draft` from Open/Closed) → 400. Same status → no-op, returns current DTO *(design call)*.
- Unknown campaign id on write → 404.

## Tests (`backend/tests/ClubRecruitment.UnitTests/LaneAAuthAndCampaignTests.cs`)

Required by plan:
`Register_CreatesApplicantAndRejectsDuplicateEmail_WithConflictException`,
`Login_ValidPassword_ReturnsJwtAndUserRole`, `AssignRole_ClubManagerWithoutClubId_ThrowsBadRequestException`,
`UpdateCampaign_ClubManagerFromDifferentClub_ThrowsForbiddenException`.

Added to pin decisions: login wrong password/unknown email → 401; email normalization on register/login;
club slug generated from Vietnamese name; duplicate slug/name → 409; assign Admin/Applicant clears `ClubId`;
admin self-demote → 400; anonymous list hides Draft; ClubManager sees own-club Draft only;
anonymous `GET {id}` of Draft → 404; ClubManager create forces own `ClubId`; status transition rules
(valid path + `Open → Draft` rejected + reopen after deadline rejected).

## Left to the builder

Exact validation messages, private helper structure, controller action names, and query shape
(projection vs. include), as long as behaviour above holds and `dotnet test backend/ClubRecruitment.sln` is green.
