# ClubPass 2-Round Interview & 4-Actor Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Deliver and deploy a working 2-round club recruitment interview platform (4 roles: `Admin`, `ClubManager`, `Interviewer`, `Applicant`) in under 1 day with 4 parallel team members, enforceable AI governance/logging in Git, and mandatory 1-peer-approval PR review.

**Architecture:** Member 1 (Leader) lands a Phase 0 backbone to `main` first — locking in multi-tool AI rules (`AGENTS.md` + bridges), PR/AI-log gates, PostgreSQL EF Core domain/schema + seeded demo accounts, JWT RBAC, and frozen DTO/Service contracts. Immediately after Phase 0 merges, all 4 members branch off `main` into zero-conflict lanes: Member 1 owns `frontend/**`, while Members 2, 3, and 4 implement isolated backend controller/service slices plus cloud deployment (Vercel + Render Docker + Neon PostgreSQL) and E2E verification.

**Tech Stack:** .NET 10.0 (`10.0.403`), ASP.NET Core Web API, EF Core 10 + Npgsql (`PostgreSQL 16`), JWT Bearer (`HS256`), xUnit, Next.js 15.1, React 19, TypeScript 5.7, `pnpm 9.15`, Vitest 3, Playwright, Docker, Render, Vercel, Neon.

**Spec:** [2026-12-02-clubpass-architecture-spec.md](file:///d:/FPTU/terms/term.05/mana_mems/mem-mana/docs/superpowers/specs/2026-12-02-clubpass-architecture-spec.md)

---

## Global Constraints

- **Backend runtime:** `.NET 10.0` (`backend/global.json` `10.0.403`); all API errors throw `AppException` subclasses (`BadRequestException` 400, `UnauthorizedException` 401, `ForbiddenException` 403, `NotFoundException` 404, `ConflictException` 409) handled by `ExceptionHandlingMiddleware`.
- **Frontend runtime:** `Next.js 15.1+`, `React 19`, `TypeScript 5.7`, `pnpm 9.15`; API calls go through `frontend/src/lib/api/client.ts` reading `NEXT_PUBLIC_API_URL`.
- **Database:** `PostgreSQL 16` via Docker `compose.yaml` locally and Neon/Supabase in production; all timestamps stored in UTC (`*Utc`).
- **Actors (exact `UserRole` enum names):** `Admin`, `ClubManager`, `Interviewer`, `Applicant`.
- **Interview rounds:** `RoundNumber` is strictly `1` or `2` across `InterviewSlot`, `Booking`, and `Evaluation`.
- **Git & PR Governance:** No direct pushes to `main` after Phase 0. Every feature PR must pass CI, include an AI log entry in `docs/ai-logs/YYYY-MM-DD-<member>-<topic>.md`, request review, and receive **at least 1 approval from any other team member** before merge.
- **Git Safety:** `.githooks/pre-commit` and `.githooks/pre-push` must remain active (`git config core.hooksPath .githooks`); never commit `.env`, keys, or secrets.
- **Deferred stubs (do NOT touch during < 1 day sprint):** `DepartmentsController`, `ApplicationFormsController`, `ProfileController`, `ScreeningController` and their empty services remain intact so DI stays green without scope creep.

---

## Review Focus

Five implied failure modes pinned to explicit tests in their owning tasks:

1. **Last-seat race condition:** Two applicants simultaneously booking a slot with `Capacity = 1` must produce strictly one `201 Created` and one `409 Conflict` (`BookedCount` never exceeds `Capacity`) -> pinned in **Task 5**.
2. **Round 2 gate bypass:** An applicant with status `Submitted`, `ApprovedForRound1`, `Round1Booked`, or `Round1Failed` trying to book a `RoundNumber = 2` slot must receive `409 Conflict` -> pinned in **Task 5**.
3. **Internal note privacy leak:** An unassigned `Interviewer` requesting evaluations for a slot/application must receive `403 Forbidden`; an `Applicant` fetching their own application/results must never receive `InternalNotes` or raw rubric scores -> pinned in **Task 6**.
4. **Cross-club privilege escalation:** A `ClubManager` bound to Club A attempting to create/edit campaigns, approve applications, manage slots, or publish results for Club B must receive `403 Forbidden` -> pinned in **Task 3**, **Task 4**, and **Task 6**.
5. **Interviewer double-booking:** Assigning an `Interviewer` to a slot whose `[StartTimeUtc, EndTimeUtc)` overlaps any existing slot assigned to them (across any campaign/round) must fail with `409 Conflict` -> pinned in **Task 4**.

---

## Team Division, Branching & < 1 Day Execution Timeline

### 4-Member Lane Map (Zero File Overlap in Phase 1)

| Member | Primary Responsibility | Branch(es) | Exclusive Write Paths | Peer Review Rule |
|---|---|---|---|---|
| **Member 1 (Leader — You)** | Phase 0 Backbone (AI rules, DB, Auth Infra, Contracts) -> Phase 1 All Frontend UI (4 portals) | `chore/phase0-backbone`, `feat/m1-fe-core-applicant`, `feat/m1-fe-staff-admin` | Phase 0: root AI files, `.github/`, `.githooks/`, `Domain/`, `Infrastructure/`, `Application/DTOs/`, `Application/Interfaces/`. Phase 1: `frontend/**` | Request review -> >= 1 approval from Duy, An, or Hưng |
| **Member 2 — Duy (BE Lane A)** | Auth, Admin Clubs, User/Role Access Control, Campaigns (2 rounds) | `feat/duy-auth-clubs-campaigns` | `API/Controllers/{Auth,Clubs,AccessControl,Campaigns}Controller.cs`, `Application/Services/{Auth,Club,AccessControl,Campaign}Service.cs`, `backend/tests/**/LaneA*Tests.cs` | Request review -> >= 1 approval from M1, An, or Hưng |
| **Member 3 — An (BE Lane B)** | Applications, 2-Round Interview Slots, Interviewer Assignments, Concurrency-Safe Bookings | `feat/an-applications-slots`, `feat/an-conflict-free-booking` | `API/Controllers/{Applications,InterviewSlots,InterviewerAssignments,Bookings}Controller.cs`, `Application/Services/{Application,InterviewSlot,InterviewerAssignment,Booking}Service.cs`, `backend/tests/**/LaneB*Tests.cs` | Request review -> >= 1 approval from M1, Duy, or Hưng |
| **Member 4 — Hưng (BE Lane C + DevOps/QA)** | 2-Round Evaluations (Private Notes), Round 1 & Final Results + Funnel Report, Cloud Deploy (Render/Neon/Vercel), Playwright E2E | `feat/hung-evaluations-results`, `feat/hung-deploy-e2e` | `API/Controllers/{Evaluations,Results}Controller.cs`, `Application/Services/{Evaluation,Result}Service.cs`, `backend/tests/**/LaneC*Tests.cs`, `render.yaml`, `frontend/vercel.json`, `.github/workflows/ci.yml`, `tests/e2e/**` | Request review -> >= 1 approval from M1, Duy, or An |

### Target Schedule (< 1 Day / ~8.5 Hours)

```text
Hour 0.0 - 1.5  [M1] Phase 0: Task 1 (AI Governance + PR Gate) & Task 2 (Domain + EF Core + Seed + Contracts) -> merge to main
                [Duy, An, Hưng] Local env check (dotnet 10, docker compose up postgres, git config core.hooksPath .githooks) + read AGENTS.md
Hour 1.5 - 5.5  [ALL 4 IN PARALLEL after git pull origin main]
                - M1: Task 7 (FE Core + Public + Applicant) & Task 8 (FE ClubManager + Interviewer + Admin)
                - Duy (M2): Task 3 (Auth + Clubs + AccessControl + Campaigns + Tests) -> PR -> Peer Approve -> Merge
                - An (M3): Task 4 (Applications + Slots + Assignments) -> PR -> Merge; Task 5 (Conflict-Free Booking) -> PR -> Merge
                - Hưng (M4): Task 6 (Evaluations + Privacy + Results/Funnel) -> PR -> Merge
Hour 5.5 - 7.5  [Hưng] Task 9: Provision Neon DB + Render API + Vercel FE + Run Playwright E2E
                [M1] Final UI polish against live Render API (verify CORS, tokens, 4 roles)
                [Duy, An] Peer-review open PRs + fix any integration edge cases
Hour 7.5 - 8.5  [ALL 4] Live 4-actor 2-round dry-run rehearsal + verify docs/ai-logs/ completeness for grading
```

### Mandatory Git & PR Workflow (All 4 Members)
1. `git checkout main && git pull origin main`
2. `git checkout -b feat/<name>-<short-topic>` (e.g. `feat/duy-auth-clubs-campaigns`, `feat/an-conflict-free-booking`, `feat/hung-evaluations-results`, `feat/m1-fe-core-applicant`)
3. Work ONLY inside your assigned paths; if a shared DTO/Entity must change, ping M1 to open a small `chore/contract-*` PR first.
4. Before committing, create/update `docs/ai-logs/2026-12-02-<name>-<topic>.md` from `docs/ai-logs/TEMPLATE.md` documenting prompts, AI tool/model, generated files, verification commands run, and manual edits.
5. Push branch -> Open PR to `main` using `.github/pull_request_template.md` -> Request review from teammates -> Wait for CI green + **at least 1 peer approval** -> Squash & Merge.

---

## Phase 0 — Backbone (Owner: Member 1 / Leader — Must Land on `main` First)

### Task 1: AI Governance Rules, Multi-Tool Bridges, AI Log Enforcement & PR Gate

**Owner:** Member 1 (Leader) | **Branch:** `chore/phase0-backbone`

**Files:**
- Create: `AGENTS.md`
- Create: `CLAUDE.md`
- Create: `.github/copilot-instructions.md`
- Create: `.cursor/rules/clubpass.mdc`
- Create: `docs/ai-logs/TEMPLATE.md`
- Create: `docs/ai-logs/README.md`
- Create: `.github/pull_request_template.md`
- Modify: `.githooks/pre-commit:1-55`
- Modify: `.github/workflows/ci.yml:1-44`

**Interfaces:**
- Consumes: Existing `.githooks/pre-commit`, `.github/workflows/ci.yml`, `docs/superpowers/specs/2026-12-02-clubpass-architecture-spec.md`.
- Produces: Canonical AI rule file `AGENTS.md` auto-loaded by Antigravity/Codex, bridged by `CLAUDE.md` (Claude Code), `.cursor/rules/clubpass.mdc` (Cursor), and `.github/copilot-instructions.md` (GitHub Copilot); CI check `ai-log-check` failing any PR touching `backend/` or `frontend/` without a file under `docs/ai-logs/`.

- [ ] **Step 1: Author `AGENTS.md` as Single Source of Truth**

Include these exact mandatory sections in `AGENTS.md`:
1. Architecture summary (.NET 10 Clean Architecture + Next.js 15 + PostgreSQL 16, 4 roles `Admin|ClubManager|Interviewer|Applicant`, 2 interview rounds `1|2`).
2. Strict 4-Member Lane Ownership table (forbidding AI agents from editing files outside the current member's lane unless explicitly working on a `chore/contract-*` branch).
3. Mandatory TDD & Error rules (all errors via `AppException`, UTC timestamps only, `dotnet test` / `pnpm test` before commit).
4. Mandatory AI Logging Rule: before concluding any task or commit, the AI must create/append `docs/ai-logs/YYYY-MM-DD-<member>-<topic>.md` using `docs/ai-logs/TEMPLATE.md` (recording tool/model, goal/prompt summary, files changed, tests verified, and human edits).
5. PR Rule: never push to `main`; always open a PR with the template and wait for CI + >= 1 peer approval.

- [ ] **Step 2: Create thin multi-tool bridge files**

Create `CLAUDE.md`, `.github/copilot-instructions.md`, and `.cursor/rules/clubpass.mdc` (with `alwaysApply: true` frontmatter). Each file contains a short directive telling that AI tool to read and strictly obey `AGENTS.md` and `docs/superpowers/specs/2026-12-02-clubpass-architecture-spec.md` before planning or editing any file.

- [ ] **Step 3: Create AI log template & PR template**

- `docs/ai-logs/TEMPLATE.md` fields: `Date`, `Member (M1/M2/M3/M4)`, `Branch / PR`, `AI Tool & Model`, `Task ID`, `Prompt / Intent Summary`, `Key Architecture / Business Decisions`, `Files Created/Modified`, `Verification Commands & Results`, `Human Review / Manual Corrections`.
- `docs/ai-logs/README.md`: 10-line guide explaining naming (`YYYY-MM-DD-m<N>-<topic>.md`) and why logs are committed.
- `.github/pull_request_template.md`: checkboxes for Lane Ownership respected, Tests passing, AI Log committed (`docs/ai-logs/...`), Secrets/env clean, and Peer Reviewer assigned (>= 1 approval required).

- [ ] **Step 4: Add AI-log & Frontend CI checks**

- Update `.github/workflows/ci.yml`:
  - Keep `api` job (`dotnet restore`, `dotnet build`, `dotnet test`).
  - Uncomment and enable `web` job (`pnpm install --frozen-lockfile`, `pnpm lint`, `pnpm test`, `pnpm build`).
  - Add `ai-log-check` job on `pull_request`: inspect `git diff --name-only origin/${{ github.base_ref }}...HEAD`; if any file under `backend/` or `frontend/` changed, assert at least one file under `docs/ai-logs/` (excluding `TEMPLATE.md`/`README.md`) was added or modified; otherwise exit `1` with an actionable error message.
- Update `.githooks/pre-commit`: add a non-blocking warning (printed to stderr) if staged files touch `backend/` or `frontend/` without staging a `docs/ai-logs/*.md` file, reminding the member before push.

- [ ] **Step 5: Configure GitHub Branch Protection on `main` (Leader manual 1-minute step)**

On GitHub Repo Settings -> Branches -> Branch protection rule for `main`:
- Check **Require a pull request before merging**
- Set **Required number of approvals before merging = 1**
- Check **Dismiss stale pull request approvals when new commits are pushed**
- Check **Require status checks to pass before merging** (`Backend (.NET)`, `Frontend (Next.js)`, `ai-log-check`)
- Check **Do not allow bypassing the above settings** (or leave admin bypass only for Phase 0 initial merge, then lock).

- [ ] **Step 6: Verify hooks & commit**

Run: `git config core.hooksPath .githooks && git status --short`
Expected: All governance files present, hooks configured.
Commit on `chore/phase0-backbone`: `chore: add multi-tool AI governance rules, AI log templates, and PR CI gates`

---

### Task 2: Domain Entities, EF Core PostgreSQL DbContext, Seed Data, JWT Auth Infra & Frozen Contracts

**Owner:** Member 1 (Leader) | **Branch:** `chore/phase0-backbone`

**Files:**
- Modify: `backend/src/ClubRecruitment.Infrastructure/ClubRecruitment.Infrastructure.csproj` (add `Npgsql.EntityFrameworkCore.PostgreSQL`, `Microsoft.EntityFrameworkCore.Design`, `Microsoft.AspNetCore.Identity`)
- Modify: `backend/src/ClubRecruitment.API/ClubRecruitment.API.csproj` (add `Microsoft.AspNetCore.Authentication.JwtBearer`, `Microsoft.EntityFrameworkCore.Design`)
- Modify: `backend/src/ClubRecruitment.Application/ClubRecruitment.Application.csproj` (add `Microsoft.EntityFrameworkCore`)
- Create: `backend/src/ClubRecruitment.Domain/Enums/DomainEnums.cs`
- Create: `backend/src/ClubRecruitment.Domain/Entities/Identity/User.cs`
- Create: `backend/src/ClubRecruitment.Domain/Entities/Clubs/Club.cs`
- Create: `backend/src/ClubRecruitment.Domain/Entities/Recruitment/Campaign.cs`
- Create: `backend/src/ClubRecruitment.Domain/Entities/Applications/Application.cs`
- Create: `backend/src/ClubRecruitment.Domain/Entities/Interviews/InterviewSlot.cs`
- Create: `backend/src/ClubRecruitment.Domain/Entities/Interviews/InterviewerAssignment.cs`
- Create: `backend/src/ClubRecruitment.Domain/Entities/Interviews/Booking.cs`
- Create: `backend/src/ClubRecruitment.Domain/Entities/Evaluations/Evaluation.cs`
- Modify: `backend/src/ClubRecruitment.Application/Common/Interfaces/IAppDbContext.cs`
- Create: `backend/src/ClubRecruitment.Application/Common/Interfaces/ICurrentUserService.cs`
- Create: `backend/src/ClubRecruitment.Application/Common/Interfaces/IJwtTokenGenerator.cs`
- Modify: `backend/src/ClubRecruitment.Infrastructure/Persistence/AppDbContext.cs`
- Create: `backend/src/ClubRecruitment.Infrastructure/Persistence/DbSeeder.cs`
- Create: `backend/src/ClubRecruitment.Infrastructure/Persistence/Migrations/*` (InitialCreate)
- Create: `backend/src/ClubRecruitment.Infrastructure/Auth/JwtTokenGenerator.cs`
- Create: `backend/src/ClubRecruitment.API/Authorization/CurrentUserService.cs`
- Modify: `backend/src/ClubRecruitment.API/Configuration/DependencyInjection.cs`
- Modify: `backend/src/ClubRecruitment.API/Program.cs`
- Modify: `backend/src/ClubRecruitment.API/appsettings.json` & `appsettings.Development.json`
- Modify: Frozen DTO & Service Interface files for all 10 active modules under `backend/src/ClubRecruitment.Application/DTOs/**` and `Interfaces/Services/**`
- Test: `backend/tests/ClubRecruitment.UnitTests/BackboneContractTests.cs`

**Interfaces:**
- Consumes: `BaseEntity`, `AppException` subclasses, `compose.yaml` Postgres 16.
- Produces:
  - Enums in `ClubRecruitment.Domain.Enums`:
    - `UserRole { Admin, ClubManager, Interviewer, Applicant }`
    - `CampaignStatus { Draft, Open, Closed }`
    - `ApplicationStatus { Submitted, ApprovedForRound1, Round1Booked, Round1Passed, Round1Failed, Round2Booked, Accepted, Rejected }`
    - `BookingStatus { Active, Cancelled }`
    - `EvaluationRecommendation { Pass, Fail, Consider }`
  - `IAppDbContext` exposing `DbSet<User>`, `DbSet<Club>`, `DbSet<Campaign>`, `DbSet<Application>`, `DbSet<InterviewSlot>`, `DbSet<InterviewerAssignment>`, `DbSet<Booking>`, `DbSet<Evaluation>`, `DatabaseFacade Database`, `Task<int> SaveChangesAsync(CancellationToken)`.
  - `ICurrentUserService` exposing `Guid UserId`, `UserRole Role`, `Guid? ClubId`, `bool IsAuthenticated`.
  - `IJwtTokenGenerator` exposing `string GenerateToken(User user)`.
  - Frozen Service Interfaces consumed by Lanes A, B, C (exact signatures defined in Tasks 3–6 below).
  - Seeded demo credentials (all password `Password123!`):
    - `admin@clubpass.vn` (`Admin`)
    - `manager@clubpass.vn` (`ClubManager`, bound to seeded club `CLB Truyền thông`)
    - `interviewer@clubpass.vn` (`Interviewer`, bound to seeded club `CLB Truyền thông`)
    - `applicant@clubpass.vn` (`Applicant`)

- [ ] **Step 1: Add NuGet packages to `.csproj` files**

Add `Npgsql.EntityFrameworkCore.PostgreSQL` (10.x), `Microsoft.EntityFrameworkCore` (10.x), `Microsoft.EntityFrameworkCore.Design` (10.x), `Microsoft.AspNetCore.Authentication.JwtBearer` (10.x), and `Microsoft.Extensions.Identity.Core` (for `PasswordHasher<User>`) to the respective projects. Run `dotnet restore backend/ClubRecruitment.sln` and verify exit code 0.

- [ ] **Step 2: Write failing backbone unit tests in `backend/tests/ClubRecruitment.UnitTests/BackboneContractTests.cs`**

```csharp
[Fact]
public void ApplicationStatus_ContainsAllTwoRoundStates()
{
    var names = Enum.GetNames<ApplicationStatus>();
    Assert.Contains("ApprovedForRound1", names);
    Assert.Contains("Round1Booked", names);
    Assert.Contains("Round1Passed", names);
    Assert.Contains("Round1Failed", names);
    Assert.Contains("Round2Booked", names);
    Assert.Contains("Accepted", names);
    Assert.Contains("Rejected", names);
}

[Fact]
public void UserRole_ContainsExactlyFourActors()
{
    Assert.Equal(["Admin", "ClubManager", "Interviewer", "Applicant"], Enum.GetNames<UserRole>());
}
```

- [ ] **Step 3: Run test to verify failure**

Run: `dotnet test backend/ClubRecruitment.sln --filter BackboneContractTests`
Expected: FAIL (types `ApplicationStatus`, `UserRole` not yet defined).

- [ ] **Step 4: Implement Domain Enums & 8 Core Entities**

Create `DomainEnums.cs` and all 8 entity classes inheriting `BaseEntity` matching the Spec Section 2 properties, including:
- `InterviewSlot.RoundNumber` (`int`, constrained `1` or `2`), `Capacity` (`int`), `BookedCount` (`int`).
- `Booking.RoundNumber` (`int`), `Booking.Status` (`BookingStatus`).
- `Evaluation.RoundNumber` (`int`), `CommunicationScore`, `TechnicalScore`, `CultureFitScore`, `TotalScore`, `Recommendation`, `InternalNotes`.

- [ ] **Step 5: Implement `AppDbContext`, Fluent Configuration, Initial Migration & `DbSeeder`**

In `AppDbContext : DbContext, IAppDbContext`:
- Configure unique indexes: `User.Email`, `Club.Slug`, `Application(CampaignId, ApplicantId)`, `InterviewerAssignment(InterviewSlotId, InterviewerId)`, `Evaluation(ApplicationId, InterviewerId, RoundNumber)`, and partial unique index `Booking(ApplicationId, RoundNumber)` with filter `"Status" = 0` (`Active`).
- Configure `CHECK` constraints: `RoundNumber IN (1, 2)`, `BookedCount >= 0 AND BookedCount <= Capacity`, `EndTimeUtc > StartTimeUtc`.
- Create `DbSeeder.SeedAsync(AppDbContext db)` idempotently inserting 1 club (`CLB Truyền thông`), the 4 demo accounts (`Password123!`), 1 open 2-round campaign (`Tuyển thành viên Thu 2026`, `Round1Title = "Phỏng vấn Vòng 1 — Làm quen & Tư duy"`, `Round2Title = "Phỏng vấn Vòng 2 — Chuyên môn"`), and 2 sample slots (1 for Round 1, 1 for Round 2).
- Start local Postgres (`docker compose up -d postgres`) and generate EF migration: `dotnet ef migrations add InitialCreate --project backend/src/ClubRecruitment.Infrastructure --startup-project backend/src/ClubRecruitment.API`.

- [ ] **Step 6: Implement JWT Auth Infra, `ICurrentUserService`, CORS, Auto-Migrate Flag & Frozen DTOs/Interfaces**

- Implement `JwtTokenGenerator` (reads `Jwt:Key`, `Jwt:Issuer`, `Jwt:Audience`, `Jwt:ExpiryMinutes`; writes claims `sub` = `UserId`, `role` = `UserRole`, `club_id` = `ClubId`).
- Implement `CurrentUserService` reading `IHttpContextAccessor.HttpContext.User`.
- Update `Program.cs`: configure `AddDbContext<AppDbContext>(Npgsql)`, `AddAuthentication(JwtBearer)`, `AddAuthorization`, `AddCors` (reading `Cors:AllowedOrigins`), `UseAuthentication()`, `UseAuthorization()`, enhanced `/health` checking `db.Database.CanConnectAsync()`, and startup migration + seed when `Database:AutoMigrate == true`.
- Freeze all Request/Response DTOs and Service Interfaces across the 10 active modules (`Auth`, `Clubs`, `AccessControl`, `Campaigns`, `Applications`, `InterviewSlots`, `InterviewerAssignments`, `Bookings`, `Evaluations`, `Results`) with `throw new NotImplementedException()` in the 10 stub service methods so the solution compiles cleanly and Lanes A/B/C can implement without touching shared files.

- [ ] **Step 7: Verify build, unit tests, and live `/health`**

Run: `dotnet test backend/ClubRecruitment.sln`
Expected: PASS (all smoke + `BackboneContractTests` green).
Create AI log `docs/ai-logs/2026-12-02-m1-phase0-backbone.md`, commit, push, and merge `chore/phase0-backbone` to `main`. Announce in team chat: **"`main` is ready — all teammates `git pull origin main` and start Phase 1!"**

---

## Phase 1 — Parallel Implementation (All 4 Members Work Simultaneously)

### Task 3: Auth, Admin Clubs, User Role Assignment & 2-Round Campaigns (BE Lane A)

**Owner:** Member 2 — Duy | **Branch:** `feat/duy-auth-clubs-campaigns`

**Files:**
- Modify: `backend/src/ClubRecruitment.Application/Services/AuthService.cs`
- Modify: `backend/src/ClubRecruitment.Application/Services/ClubService.cs`
- Modify: `backend/src/ClubRecruitment.Application/Services/AccessControlService.cs`
- Modify: `backend/src/ClubRecruitment.Application/Services/CampaignService.cs`
- Modify: `backend/src/ClubRecruitment.API/Controllers/AuthController.cs`
- Modify: `backend/src/ClubRecruitment.API/Controllers/ClubsController.cs`
- Modify: `backend/src/ClubRecruitment.API/Controllers/AccessControlController.cs`
- Modify: `backend/src/ClubRecruitment.API/Controllers/CampaignsController.cs`
- Test: `backend/tests/ClubRecruitment.UnitTests/LaneAAuthAndCampaignTests.cs`

**Interfaces:**
- Consumes: `IAppDbContext`, `ICurrentUserService`, `IJwtTokenGenerator`, `PasswordHasher<User>`, frozen DTOs from Task 2.
- Produces (HTTP Endpoints):
  - `POST /api/auth/register` (`RegisterRequest` -> `AuthResponse { AccessToken, User }`, always creates `Applicant` role)
  - `POST /api/auth/login` (`LoginRequest` -> `AuthResponse`)
  - `GET /api/auth/me` (`[Authorize]` -> `UserSummaryDto`)
  - `GET /api/clubs` (public -> `List<ClubDto>`)
  - `POST /api/clubs` (`[Authorize(Roles="Admin")]` -> `201 ClubDto`)
  - `PUT /api/clubs/{clubId}` (`[Authorize(Roles="Admin")]` -> `ClubDto`)
  - `GET /api/access-control/users` (`[Authorize(Roles="Admin")]` -> `List<UserAdminDto>`)
  - `PUT /api/access-control/users/{userId}/role` (`[Authorize(Roles="Admin")]`, `{ Role, ClubId }` -> `UserAdminDto`; requires `ClubId` when `Role` is `ClubManager` or `Interviewer`)
  - `GET /api/campaigns` (public; optional `?clubId=&status=Open` -> `List<CampaignDto>`)
  - `GET /api/campaigns/{campaignId}` (public -> `CampaignDetailDto`)
  - `POST /api/campaigns` (`[Authorize(Roles="Admin,ClubManager")]` -> `201 CampaignDto`; `ClubManager` forced to their own `ClubId`)
  - `PUT /api/campaigns/{campaignId}` (`[Authorize(Roles="Admin,ClubManager")]` -> `CampaignDto`; cross-club `ClubManager` throws `ForbiddenException`)
  - `PATCH /api/campaigns/{campaignId}/status` (`[Authorize(Roles="Admin,ClubManager")]`, `{ Status }` -> `CampaignDto`)

- [ ] **Step 1: Write failing unit tests in `backend/tests/ClubRecruitment.UnitTests/LaneAAuthAndCampaignTests.cs`**

Include tests (using EF Core InMemory or SQLite/Test fixture):
- `Register_CreatesApplicantAndRejectsDuplicateEmail_WithConflictException`
- `Login_ValidPassword_ReturnsJwtAndUserRole`
- `AssignRole_ClubManagerWithoutClubId_ThrowsBadRequestException`
- `UpdateCampaign_ClubManagerFromDifferentClub_ThrowsForbiddenException` *(pins Review Focus #4)*

- [ ] **Step 2: Run tests to verify failure**

Run: `dotnet test backend/ClubRecruitment.sln --filter LaneAAuthAndCampaignTests`
Expected: FAIL with `NotImplementedException`.

- [ ] **Step 3: Implement `AuthService`, `ClubService`, `AccessControlService`, `CampaignService` and their 4 controllers**

- `AuthService`: lowercase/trim email, reject duplicate email with `ConflictException`, hash/verify with `PasswordHasher<User>`, reject wrong credentials with `UnauthorizedException`.
- `ClubService`: auto-generate URL-safe `Slug` if omitted, enforce unique slug (`ConflictException`).
- `AccessControlService`: validate `ClubId` exists when assigning `ClubManager` or `Interviewer`; clear `ClubId` when assigning `Admin` or `Applicant`.
- `CampaignService`: enforce `ClubManager` can only create/update/change status for campaigns where `campaign.ClubId == currentUser.ClubId`, otherwise throw `ForbiddenException`.

- [ ] **Step 4: Run tests to verify pass**

Run: `dotnet test backend/ClubRecruitment.sln --filter LaneAAuthAndCampaignTests`
Expected: PASS (4/4 green).

- [ ] **Step 5: Log AI usage, commit, open PR & obtain >= 1 peer approval**

Create `docs/ai-logs/2026-12-02-duy-auth-clubs-campaigns.md`, commit, push `feat/duy-auth-clubs-campaigns`, open PR to `main`, request review from M1/An/Hưng, merge once CI + 1 approval pass.

---

### Task 4: Applications, 2-Round Interview Slots & Overlap-Free Interviewer Assignments (BE Lane B — Part 1)

**Owner:** Member 3 — An | **Branch:** `feat/an-applications-slots`

**Files:**
- Modify: `backend/src/ClubRecruitment.Application/Services/ApplicationService.cs`
- Modify: `backend/src/ClubRecruitment.Application/Services/InterviewSlotService.cs`
- Modify: `backend/src/ClubRecruitment.Application/Services/InterviewerAssignmentService.cs`
- Modify: `backend/src/ClubRecruitment.API/Controllers/ApplicationsController.cs`
- Modify: `backend/src/ClubRecruitment.API/Controllers/InterviewSlotsController.cs`
- Modify: `backend/src/ClubRecruitment.API/Controllers/InterviewerAssignmentsController.cs`
- Test: `backend/tests/ClubRecruitment.UnitTests/LaneBApplicationsAndSlotsTests.cs`

**Interfaces:**
- Consumes: `IAppDbContext`, `ICurrentUserService`, Domain Entities & frozen DTOs from Task 2.
- Produces (HTTP Endpoints):
  - `POST /api/applications` (`[Authorize(Roles="Applicant")]`, `{ CampaignId, Motivation, PortfolioUrl }` -> `201 ApplicationDto`; requires campaign `Open` and `UtcNow <= ApplicationDeadlineUtc`; rejects duplicate apply with `409`)
  - `GET /api/applications/mine` (`[Authorize(Roles="Applicant")]` -> `List<ApplicationDto>`)
  - `GET /api/applications/{applicationId}` (`[Authorize]` -> `ApplicationDetailDto`; applicant sees only own; `ClubManager` sees only own club; **never includes `InternalNotes`**)
  - `GET /api/campaigns/{campaignId}/applications` (`[Authorize(Roles="Admin,ClubManager")]` -> `List<ApplicationDto>`)
  - `PATCH /api/applications/{applicationId}/round1-eligibility` (`[Authorize(Roles="Admin,ClubManager")]`, `{ Approve: bool }` -> transitions `Submitted -> ApprovedForRound1 | Rejected`)
  - `GET /api/campaigns/{campaignId}/interview-slots?roundNumber=1|2` (`[Authorize]` -> `List<InterviewSlotDto>` including `AvailableSeats = Capacity - BookedCount` and assigned interviewer names)
  - `POST /api/campaigns/{campaignId}/interview-slots` (`[Authorize(Roles="Admin,ClubManager")]`, `{ RoundNumber, StartTimeUtc, EndTimeUtc, Location, Capacity }` -> `201 InterviewSlotDto`)
  - `DELETE /api/interview-slots/{slotId}` (`[Authorize(Roles="Admin,ClubManager")]`; rejects with `409` if `BookedCount > 0`)
  - `POST /api/interview-slots/{slotId}/interviewers` (`[Authorize(Roles="Admin,ClubManager")]`, `{ InterviewerId }` -> `201 AssignmentDto`)
  - `DELETE /api/interview-slots/{slotId}/interviewers/{interviewerId}` (`[Authorize(Roles="Admin,ClubManager")]` -> `204`)
  - `GET /api/interviewer-assignments/mine` (`[Authorize(Roles="Interviewer")]` -> `List<AssignedSlotDto>` with booked applicants in each slot)

- [ ] **Step 1: Write failing unit tests in `backend/tests/ClubRecruitment.UnitTests/LaneBApplicationsAndSlotsTests.cs`**

Include tests:
- `Apply_DuplicateApplicationForSameCampaign_ThrowsConflictException`
- `CreateSlot_ClubManagerFromOtherClub_ThrowsForbiddenException` *(pins Review Focus #4)*
- `AssignInterviewer_OverlappingSlotTime_ThrowsConflictException` *(pins Review Focus #5: slot A `10:00-11:00`, slot B `10:30-11:30` -> `409 Conflict`; adjacent `11:00-12:00` succeeds)*
- `ApproveForRound1_TransitionsSubmittedToApprovedForRound1`

- [ ] **Step 2: Run tests to verify failure**

Run: `dotnet test backend/ClubRecruitment.sln --filter LaneBApplicationsAndSlotsTests`
Expected: FAIL with `NotImplementedException`.

- [ ] **Step 3: Implement `ApplicationService`, `InterviewSlotService`, `InterviewerAssignmentService` and controllers**

- Enforce strict club ownership (`clubId == currentUser.ClubId` for `ClubManager`, else `ForbiddenException`).
- Overlap predicate for interviewer assignment: `existing.StartTimeUtc < target.EndTimeUtc && target.StartTimeUtc < existing.EndTimeUtc` across all slots assigned to `InterviewerId`. Verify target user has `Role == UserRole.Interviewer` and belongs to the campaign's club.
- Validate `RoundNumber is 1 or 2`, `EndTimeUtc > StartTimeUtc`, `Capacity >= 1`.

- [ ] **Step 4: Run tests to verify pass**

Run: `dotnet test backend/ClubRecruitment.sln --filter LaneBApplicationsAndSlotsTests`
Expected: PASS (4/4 green).

- [ ] **Step 5: Log AI usage, commit, open PR & obtain >= 1 peer approval**

Create `docs/ai-logs/2026-12-02-an-applications-slots.md`, commit, push `feat/an-applications-slots`, open PR, request review, merge after >= 1 approval + CI green.

---

### Task 5: Conflict-Free 2-Round Slot Booking & Last-Seat Concurrency Guard (BE Lane B — Part 2)

**Owner:** Member 3 — An | **Branch:** `feat/an-conflict-free-booking`

**Files:**
- Modify: `backend/src/ClubRecruitment.Application/Services/BookingService.cs`
- Modify: `backend/src/ClubRecruitment.API/Controllers/BookingsController.cs`
- Test: `backend/tests/ClubRecruitment.IntegrationTests/LaneBBookingConcurrencyTests.cs`

**Interfaces:**
- Consumes: `IAppDbContext`, `ICurrentUserService`, `Application`, `InterviewSlot`, `Booking` entities & Task 4 slot/application flows.
- Produces (HTTP Endpoints):
  - `POST /api/bookings` (`[Authorize(Roles="Applicant")]`, `{ ApplicationId, InterviewSlotId }` -> `201 BookingDto`)
  - `PUT /api/bookings/{bookingId}/reschedule` (`[Authorize(Roles="Applicant")]`, `{ NewInterviewSlotId }` -> `200 BookingDto`)
  - `DELETE /api/bookings/{bookingId}` (`[Authorize(Roles="Applicant")]` -> `204`; decrements `BookedCount` and rolls back status `Round1Booked -> ApprovedForRound1` or `Round2Booked -> Round1Passed`)
  - `GET /api/bookings/mine` (`[Authorize(Roles="Applicant")]` -> `List<BookingDto>`)

- [ ] **Step 1: Write failing integration/concurrency tests in `backend/tests/ClubRecruitment.IntegrationTests/LaneBBookingConcurrencyTests.cs`**

Include tests (against local Postgres from `compose.yaml`):
- `BookSlot_Round2BeforeRound1Passed_ThrowsConflictException` *(pins Review Focus #2: statuses `Submitted`, `ApprovedForRound1`, `Round1Booked`, `Round1Failed` all rejected for Round 2 slot)*
- `BookSlot_ApplicantHasOverlappingActiveBooking_ThrowsConflictException`
- `BookSlot_TwoApplicantsConcurrentLastSeat_StrictlyOneSucceedsAndOneGetsConflict` *(pins Review Focus #1: `Capacity = 1`, fire `Task.WhenAll(bookA, bookB)` on two separate `DbContext` instances -> assert 1 success, 1 `ConflictException`, DB `BookedCount == 1` and active booking count == 1)*
- `RescheduleBooking_ReleasesOldSeatAndClaimsNewSeatAtomically`

- [ ] **Step 2: Run tests to verify failure**

Run: `dotnet test backend/ClubRecruitment.sln --filter LaneBBookingConcurrencyTests`
Expected: FAIL with `NotImplementedException`.

- [ ] **Step 3: Implement transactional row-locked `BookingService` and `BookingsController`**

Algorithm for `BookAsync` & `RescheduleAsync`:
1. Open PostgreSQL transaction (`BeginTransactionAsync`).
2. Lock target `InterviewSlot` row(s) in deterministic `Id` order (for reschedule, lock `min(oldId, newId)` then `max(oldId, newId)` to prevent deadlocks) using `FromSqlInterpolated($"SELECT * FROM \"InterviewSlots\" WHERE \"Id\" = {slotId} FOR UPDATE")`.
3. Verify `application.ApplicantId == currentUser.UserId` (else `ForbiddenException`).
4. Verify strict round gate:
   - If `slot.RoundNumber == 1`: `application.Status` must be `ApprovedForRound1` (for new booking) or `Round1Booked` (for reschedule).
   - If `slot.RoundNumber == 2`: `application.Status` must be `Round1Passed` (for new booking) or `Round2Booked` (for reschedule).
   - Otherwise throw `ConflictException`.
5. Verify no overlapping `Active` booking for this `ApplicantId` (`existing.StartTimeUtc < slot.EndTimeUtc && slot.StartTimeUtc < existing.EndTimeUtc`, excluding the booking being rescheduled).
6. Check `slot.BookedCount < slot.Capacity` (else throw `ConflictException("Ca phỏng vấn đã hết chỗ.")`).
7. Increment `slot.BookedCount += 1` (and decrement old slot on reschedule), insert/update `Booking`, update `application.Status` (`Round1Booked` or `Round2Booked`), `SaveChangesAsync`, commit transaction.

- [ ] **Step 4: Run integration & concurrency tests to verify pass**

Run: `dotnet test backend/ClubRecruitment.sln --filter LaneBBookingConcurrencyTests`
Expected: PASS (4/4 green, including concurrent last-seat test).

- [ ] **Step 5: Log AI usage, commit, open PR & obtain >= 1 peer approval**

Create `docs/ai-logs/2026-12-02-an-conflict-free-booking.md`, commit, push `feat/an-conflict-free-booking`, open PR, request review, merge after >= 1 approval + CI green.

---

### Task 6: 2-Round Evaluations, Private Notes Security & Results / Funnel Report (BE Lane C)

**Owner:** Member 4 — Hưng | **Branch:** `feat/hung-evaluations-results`

**Files:**
- Modify: `backend/src/ClubRecruitment.Application/Services/EvaluationService.cs`
- Modify: `backend/src/ClubRecruitment.Application/Services/ResultService.cs`
- Modify: `backend/src/ClubRecruitment.API/Controllers/EvaluationsController.cs`
- Modify: `backend/src/ClubRecruitment.API/Controllers/ResultsController.cs`
- Test: `backend/tests/ClubRecruitment.UnitTests/LaneCEvaluationsAndResultsTests.cs`

**Interfaces:**
- Consumes: `IAppDbContext`, `ICurrentUserService`, `Application`, `InterviewSlot`, `InterviewerAssignment`, `Booking`, `Evaluation`.
- Produces (HTTP Endpoints):
  - `POST /api/evaluations` (`[Authorize(Roles="Interviewer")]`, `{ ApplicationId, InterviewSlotId, CommunicationScore, TechnicalScore, CultureFitScore, Recommendation, InternalNotes }` -> `200 EvaluationPrivateDto`; upserts evaluation for `(ApplicationId, InterviewerId, slot.RoundNumber)` ONLY if current interviewer is assigned to `InterviewSlotId` AND application has an active booking in `InterviewSlotId`)
  - `GET /api/evaluations/application/{applicationId}?roundNumber=1|2` (`[Authorize(Roles="Admin,ClubManager,Interviewer")]` -> `List<EvaluationPrivateDto>`; **`Interviewer` NOT assigned to the slot for that application receives `403 Forbidden`**; `ClubManager` from another club receives `403 Forbidden`; `Applicant` receives `403 Forbidden` via role policy)
  - `GET /api/campaigns/{campaignId}/evaluations?roundNumber=1|2` (`[Authorize(Roles="Admin,ClubManager")]` -> `List<EvaluationSummaryRowDto>`)
  - `POST /api/results/round1/{applicationId}` (`[Authorize(Roles="Admin,ClubManager")]`, `{ Passed: bool }` -> transitions `Round1Booked -> Round1Passed | Round1Failed`)
  - `POST /api/results/final/{applicationId}` (`[Authorize(Roles="Admin,ClubManager")]`, `{ Accepted: bool }` -> transitions `Round2Booked -> Accepted | Rejected`)
  - `GET /api/results/campaign/{campaignId}/funnel` (`[Authorize(Roles="Admin,ClubManager")]` -> `CampaignFunnelDto { TotalSubmitted, ApprovedForRound1, Round1Booked, Round1Passed, Round2Booked, Accepted, Rejected }`)
  - `GET /api/results/application/{applicationId}/public` (`[Authorize(Roles="Applicant,Admin,ClubManager")]` -> `ApplicantResultDto { ApplicationId, Status, Round1Status, Round2Status, FinalDecision }` — **strictly excludes `InternalNotes` and raw rubric scores**)

- [ ] **Step 1: Write failing unit tests in `backend/tests/ClubRecruitment.UnitTests/LaneCEvaluationsAndResultsTests.cs`**

Include tests:
- `SubmitEvaluation_UnassignedInterviewer_ThrowsForbiddenException`
- `GetEvaluationsForApplication_UnassignedInterviewer_ThrowsForbiddenException` *(pins Review Focus #3)*
- `GetPublicResult_NeverExposesInternalNotesProperty` *(pins Review Focus #3)*
- `DecideRound1_ClubManagerOtherClub_ThrowsForbiddenException` *(pins Review Focus #4)*
- `DecideRound1AndFinal_ValidTransitions_UpdateStatusAndFunnelCountsAccurately`

- [ ] **Step 2: Run tests to verify failure**

Run: `dotnet test backend/ClubRecruitment.sln --filter LaneCEvaluationsAndResultsTests`
Expected: FAIL with `NotImplementedException`.

- [ ] **Step 3: Implement `EvaluationService`, `ResultService` and controllers**

- Validate scores `0 <= score <= 10`; compute `TotalScore = Math.Round((CommunicationScore + TechnicalScore + CultureFitScore) / 3m, 2)`.
- Enforce strict assignment check (`InterviewerAssignments.AnyAsync(a => a.InterviewSlotId == slotId && a.InterviewerId == currentUser.UserId)`).
- Enforce `Round1Booked -> Round1Passed | Round1Failed` and `Round2Booked -> Accepted | Rejected`; throw `ConflictException` on illegal transitions.

- [ ] **Step 4: Run tests to verify pass**

Run: `dotnet test backend/ClubRecruitment.sln --filter LaneCEvaluationsAndResultsTests`
Expected: PASS (5/5 green).

- [ ] **Step 5: Log AI usage, commit, open PR & obtain >= 1 peer approval**

Create `docs/ai-logs/2026-12-02-hung-evaluations-results.md`, commit, push `feat/hung-evaluations-results`, open PR, request review, merge after >= 1 approval + CI green.

---

### Task 7: Frontend Core Infrastructure, Auth, Public Views & Applicant Portal (FE — Part 1)

**Owner:** Member 1 (Leader — UI/FE) | **Branch:** `feat/m1-fe-core-applicant`

**Files:**
- Modify: `frontend/src/lib/api/client.ts`
- Create: `frontend/src/types/api.ts` (mirrors frozen backend DTOs from Task 2)
- Create: `frontend/src/providers/AuthProvider.tsx`
- Create: `frontend/src/components/layout/AppShell.tsx`
- Create: `frontend/src/components/ui/RoleGuard.tsx`
- Create: `frontend/src/components/ui/StatusBadge.tsx`
- Modify: `frontend/src/app/globals.css` & `frontend/src/app/layout.tsx`
- Modify: `frontend/src/app/(public)/page.tsx`
- Modify: `frontend/src/app/(public)/campaigns/page.tsx`
- Modify: `frontend/src/app/(public)/campaigns/[campaignId]/page.tsx`
- Modify: `frontend/src/app/(public)/campaigns/[campaignId]/apply/page.tsx`
- Modify: `frontend/src/app/(auth)/login/page.tsx`
- Modify: `frontend/src/app/(auth)/register/page.tsx`
- Modify: `frontend/src/app/(applicant)/my/applications/page.tsx`
- Modify: `frontend/src/app/(applicant)/my/applications/[applicationId]/page.tsx`
- Modify: `frontend/src/app/(applicant)/my/applications/[applicationId]/booking/page.tsx`
- Modify: `frontend/src/app/(applicant)/my/interviews/page.tsx`
- Test: `frontend/src/test/applicant-booking.test.tsx`

**Interfaces:**
- Consumes: Frozen HTTP API contracts from Tasks 2, 3, 4, 5, 6 (`NEXT_PUBLIC_API_URL`).
- Produces:
  - `apiFetch<T>(path, init)` automatically attaching `Authorization: Bearer <token>`, parsing RFC 7807 `ProblemDetails.detail` into typed `ApiError(status, message)`.
  - `useAuth()` hook exposing `{ user, token, isLoading, login, register, logout }` with demo quick-fill buttons on `/login` for the 4 seeded accounts (optional toggle for fast demoing).
  - Visual 2-round progress stepper (`Nộp đơn -> PV Vòng 1 -> Đạt Vòng 1 -> PV Vòng 2 -> Kết quả cuối`) on applicant views.
  - Slot picker UI on `/my/applications/[applicationId]/booking` displaying remaining seats, disabling full/locked rounds, supporting book, reschedule, and cancel, and rendering clear `409 Conflict` feedback when the last seat is taken or times overlap.

- [ ] **Step 1: Write failing Vitest component test in `frontend/src/test/applicant-booking.test.tsx`**

Test that:
- When `application.status === "ApprovedForRound1"`, Round 1 slots are selectable and Round 2 tab/section is locked.
- When `application.status === "Round1Passed"`, Round 2 slots unlock.
- When `POST /api/bookings` returns `409` with `detail: "Ca phỏng vấn đã hết chỗ."`, the UI displays that exact conflict banner without crashing.

- [ ] **Step 2: Run test to verify failure**

Run: `pnpm --dir frontend test`
Expected: FAIL (booking view not yet implemented).

- [ ] **Step 3: Implement API client, `AuthProvider`, ClubPass monochrome glass theme, Auth/Public pages & Applicant Portal**

Reuse ClubPass's black-and-white liquid glass visual language from root `styles.css` (dark/light toggle, crisp typography, clear status badges). Ensure `RoleGuard` redirects unauthenticated users to `/login` and unauthorized roles to their own home portal.

- [ ] **Step 4: Run frontend tests, lint & production build**

Run: `pnpm --dir frontend test && pnpm --dir frontend lint && pnpm --dir frontend build`
Expected: PASS with 0 errors.

- [ ] **Step 5: Log AI usage, commit, open PR & obtain >= 1 peer approval**

Create `docs/ai-logs/2026-12-02-m1-fe-core-applicant.md`, commit, push `feat/m1-fe-core-applicant`, open PR, request review from Duy/An/Hưng, merge after >= 1 approval + CI green.

---

### Task 8: Frontend ClubManager, Interviewer & Admin Portals (FE — Part 2)

**Owner:** Member 1 (Leader — UI/FE) | **Branch:** `feat/m1-fe-staff-admin`

**Files:**
- Modify: `frontend/src/app/admin/layout.tsx` (role-aware sidebar: Admin sees Clubs/Users/Roles; ClubManager sees Campaigns/Slots/Evaluations/Results; Interviewer sees My Assigned Interviews)
- Modify: `frontend/src/app/admin/page.tsx` (role-specific dashboard summary)
- Modify: `frontend/src/app/admin/clubs/page.tsx` & `create/page.tsx`
- Modify: `frontend/src/app/admin/users/page.tsx` & `roles/page.tsx` (role + club assignment table)
- Modify: `frontend/src/app/admin/campaigns/page.tsx` & `create/page.tsx`
- Modify: `frontend/src/app/admin/campaigns/[campaignId]/page.tsx`
- Modify: `frontend/src/app/admin/campaigns/[campaignId]/applications/page.tsx` (Approve/Reject into Round 1)
- Modify: `frontend/src/app/admin/campaigns/[campaignId]/interview-slots/page.tsx` (Round 1 / Round 2 tabs, create slot, assign interviewer with `409` overlap toast)
- Modify: `frontend/src/app/admin/campaigns/[campaignId]/evaluations/page.tsx` (Aggregated scores + private notes panel for ClubManager)
- Modify: `frontend/src/app/admin/campaigns/[campaignId]/results/page.tsx` (Round 1 Pass/Fail toggles, Final Accept/Reject toggles + Funnel chart)
- Modify: `frontend/src/app/admin/interviews/page.tsx` (Interviewer's assigned slots list)
- Modify: `frontend/src/app/admin/interviews/[slotId]/page.tsx` (Interviewer rubric scoring + private internal notes form per applicant)
- Test: `frontend/src/test/staff-admin-portals.test.tsx`

**Interfaces:**
- Consumes: `apiFetch`, `useAuth`, `RoleGuard` from Task 7; backend endpoints from Tasks 3, 4, 5, 6.
- Produces: Complete interactive UI for `Admin`, `ClubManager`, and `Interviewer` actors.

- [ ] **Step 1: Write failing Vitest test in `frontend/src/test/staff-admin-portals.test.tsx`**

Test that:
- Sidebar hides `/admin/clubs` and `/admin/users` for `Interviewer` and `ClubManager`, and shows them for `Admin`.
- Interviewer scoring form submits `communicationScore`, `technicalScore`, `cultureFitScore`, `recommendation`, `internalNotes` to `POST /api/evaluations` and displays lock badge `"Nhận xét nội bộ — ẩn với ứng viên"`.

- [ ] **Step 2: Run test to verify failure**

Run: `pnpm --dir frontend test`
Expected: FAIL.

- [ ] **Step 3: Implement Admin, ClubManager, and Interviewer portal pages**

Keep each page focused and clean: table + modal/drawer forms, explicit loading/empty/error states, clear Round 1 vs Round 2 tabs on slots/evaluations/results.

- [ ] **Step 4: Run frontend tests, lint & production build**

Run: `pnpm --dir frontend test && pnpm --dir frontend lint && pnpm --dir frontend build`
Expected: PASS with 0 errors.

- [ ] **Step 5: Log AI usage, commit, open PR & obtain >= 1 peer approval**

Create `docs/ai-logs/2026-12-02-m1-fe-staff-admin.md`, commit, push `feat/m1-fe-staff-admin`, open PR, request review, merge after >= 1 approval + CI green.

---

## Phase 2 — Cloud Deployment & End-to-End Verification

### Task 9: Production Deployment (Neon + Render Docker + Vercel) & 4-Actor Playwright E2E Suite

**Owner:** Member 4 — Hưng | **Branch:** `feat/hung-deploy-e2e`

**Files:**
- Create: `render.yaml` (Render Blueprint pointing to `backend/Dockerfile`, health check `/health`, env var placeholders for `ConnectionStrings__DefaultConnection`, `Jwt__Key`, `Cors__AllowedOrigins`, `Database__AutoMigrate=true`)
- Create: `frontend/vercel.json` (Next.js config for Root Directory = `frontend`)
- Modify: `docs/deployment/deploy-runbook.md` (Create: exact 15-minute deploy steps + env var checklist + cold-start ping tip before presentation)
- Create: `tests/e2e/tests/two-round-flow.spec.ts`
- Modify: `tests/e2e/playwright.config.ts` (read `E2E_BASE_URL`, default `http://localhost:3000`)

**Interfaces:**
- Consumes: Merged `main` containing Tasks 1–8.
- Produces: Live deployed URLs (Vercel FE + Render `.NET 10` API + Neon PostgreSQL) and automated Playwright E2E verification covering all 4 actors across both interview rounds.

- [ ] **Step 1: Write Playwright E2E spec in `tests/e2e/tests/two-round-flow.spec.ts`**

End-to-end assertions across all 4 actors:
1. `Admin` logs in, views clubs/users, confirms `ClubManager` & `Interviewer` roles.
2. `ClubManager` creates a 2-round campaign, creates 1 Round 1 slot and 1 Round 2 slot, assigns `Interviewer`.
3. `Applicant` registers/logs in, applies to campaign -> `ClubManager` approves for Round 1 -> `Applicant` books Round 1 slot.
4. `Interviewer` logs in, opens assigned Round 1 slot, submits score + private note `"Secret R1 note"`.
5. `Applicant` refreshes their application page -> asserts `"Secret R1 note"` is NOT present anywhere in page DOM or API response.
6. `ClubManager` marks Round 1 Passed -> `Applicant` books Round 2 slot -> `Interviewer` submits Round 2 score -> `ClubManager` marks Final Accepted -> `Applicant` sees `"Trúng tuyển"` and `ClubManager` funnel report reflects `Accepted >= 1`.

- [ ] **Step 2: Run E2E against local stack (`compose.yaml` Postgres + API + Next.js)**

Run: `pnpm --dir tests/e2e exec playwright test two-round-flow.spec.ts`
Expected: PASS (full 4-actor 2-round flow green).

- [ ] **Step 3: Provision & deploy to Neon + Render + Vercel**

1. **Neon (PostgreSQL 16):** Create project `clubpass-prod`, copy pooled/direct connection string (SSL `Require`).
2. **Render (Web Service — Docker):** Connect repo, set Root Directory `backend` (uses `backend/Dockerfile`), set env vars: `ConnectionStrings__DefaultConnection`, `Jwt__Key` (>= 32 chars random), `Jwt__Issuer=ClubPass`, `Jwt__Audience=ClubPass`, `Cors__AllowedOrigins=https://<your-vercel-app>.vercel.app`, `Database__AutoMigrate=true`, `ASPNETCORE_URLS=http://+:8080`. Verify `GET https://<render-url>/health` returns `200 {"status":"ok"}`.
3. **Vercel (Next.js):** Import repo, set **Root Directory = `frontend`**, set `NEXT_PUBLIC_API_URL=https://<render-url>`. Deploy and verify HTTPS UI connects cleanly with zero CORS errors.

- [ ] **Step 4: Run E2E smoke test against live deployed URL**

Run: `E2E_BASE_URL=https://<your-vercel-app>.vercel.app pnpm --dir tests/e2e exec playwright test two-round-flow.spec.ts`
Expected: PASS against production deployment.

- [ ] **Step 5: Log AI usage, commit, open PR & obtain >= 1 peer approval**

Create `docs/ai-logs/2026-12-02-hung-deploy-e2e.md`, commit `render.yaml`, `frontend/vercel.json`, `docs/deployment/deploy-runbook.md`, and `tests/e2e/tests/two-round-flow.spec.ts`, push `feat/hung-deploy-e2e`, open PR, obtain >= 1 approval, merge to `main`.

---

## Final Pre-Submission Checklist (All 4 Members)

- [ ] Live Vercel + Render + Neon URLs verified and warm-pinged 5 minutes before demo.
- [ ] All 4 demo accounts (`admin@clubpass.vn`, `manager@clubpass.vn`, `interviewer@clubpass.vn`, `applicant@clubpass.vn`) verified on production.
- [ ] Every merged PR in GitHub shows >= 1 peer approval and green CI (`Backend (.NET)`, `Frontend (Next.js)`, `ai-log-check`).
- [ ] `docs/ai-logs/` contains structured AI logs from all 4 team members (`m1`, `duy`, `an`, `hung`).
