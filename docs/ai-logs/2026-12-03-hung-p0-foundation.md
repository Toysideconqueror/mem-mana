# AI Usage Log

- **Date:** 2026-12-03
- **Member:** Hưng
- **Branch / PR:** `chore/p0-foundation` / PR pending
- **Task Reference:** New 3-person assignment, P0 foundation: T0 (repo survey), T1 (foundation), T2 (Clubs), T6 schema (RecruitmentCampaign, CampaignRound). SRS: `New Text Document.md` (team copy).
- **AI Tool & Model:** Claude Code — Claude Opus 5.5

## 1. Prompt / Intent Summary
"This is the new assignment, carry it out; ask if any business rule is unclear." Decisions confirmed with the user before coding: rewrite the backend as one project `backend/src/ClubPass.Api` as the plan says (tag `v1-demo` on the old `main` first); start P0 now while Thiên Ý rewrites AGENTS.md/CLAUDE.md separately; choose the HTTP email provider later (P0 only logs).

## 2. Key Architecture & Business Decisions
- **T0 survey:** the old backend (4 projects `ClubRecruitment.*`, password login, ~160 tests) does not match the new SRS (Google Sign-In, applicants without accounts, access tokens, EmailDelivery...). It is replaced; `v1-demo` keeps it. The old frontend stays until phase B and will not work against the new API.
- **One project, feature folders:** `Common/`, `Infrastructure/`, `Features/<Name>/` (entity + `IEntityTypeConfiguration` next to it, `Requests.cs`/`Responses.cs`). `AppDbContext` uses `ApplyConfigurationsFromAssembly` so two people adding tables do not edit the same lines.
- **Errors:** every error is `{ code, message, details }`: `ApiException` for business codes, model validation → `VALIDATION_ERROR` (details = field → messages), empty 401/403/404/405 and unhandled errors (`INTERNAL_ERROR`) use the same body. The 500 log never includes the URL/headers (they can carry applicant tokens later).
- **Time:** stored as `timestamp with time zone` (UTC). JSON input must carry an offset ("Z"/"+07:00") and is converted to UTC; output always ends in "Z". `AppTime` formats for display in `App:TimeZone` (Asia/Ho_Chi_Minh) for emails.
- **Enums:** API and database both use UPPER_SNAKE text (`SCREENING`, `PUBLISHED`), via one JSON policy and one EF converter applied to every enum property.
- **Auth foundation:** short-lived JWT (60 min) carrying only email/name; `ClubAccessService` reads rights on every request (SYSTEM_ADMIN from `Auth:SystemAdminEmails`; club roles from ClubUserPermission in T4), so revocation applies on the next request. `POST /api/dev/login` exists only in Development (controller removed from the app elsewhere; test proves 404 in Production). `Jwt:Key` is never committed: required outside Development, random per run in Development.
- **Email:** `IEmailSender` + `LoggingEmailSender` (logs recipient/subject only, never the body, because bodies will contain access links). T19 adds EmailDelivery and the HTTP provider.
- **Database:** two separate migrations as required: `AddClubs` (Clubs + 2 seeded clubs) and `AddRecruitmentCampaigns` (RecruitmentCampaigns with check `OpenAt < CloseAt`, CampaignRounds unique per campaign + round type, 1 published campaign open until 2027-03-31 with SCREENING and INTERVIEW). Read both: only those tables. Seeds use `HasData` (fixed ids, part of the migration).
- **No auto-migrate in production:** `Database:AutoMigrate` is honored only in Development; `render.yaml` no longer sets it. Runbook step 1b: review, `dotnet ef migrations script`, `dotnet ef database update` against Neon by hand. `dotnet-ef` pinned in `backend/dotnet-tools.json`.
- **CI:** builds `ClubPass.sln`, fails if the model changed without a migration (`has-pending-model-changes`), runs the tests against PostgreSQL 16. The `E2E (Playwright)` job is paused (`if: false`) because its spec targets the old API; re-enable at M4.
- **Swagger:** OpenAPI at `/openapi/v1.json` (for openapi-typescript) + Swagger UI at `/swagger` with a Bearer scheme; on in Development, in other environments only with `Swagger__Enabled=true` (set in `render.yaml`).

## 3. Files Created / Modified
- Removed: `backend/ClubRecruitment.sln`, `backend/src/ClubRecruitment.*`, `backend/tests/ClubRecruitment.*`
- `backend/ClubPass.sln`, `backend/dotnet-tools.json`, `backend/.dockerignore`, `backend/Dockerfile`, `backend/.env.example`, `backend/README.md`
- `backend/src/ClubPass.Api/` — `Program.cs`, `appsettings*.json`, `Properties/launchSettings.json`
  - `Common/` — `ApiException.cs`, `ApiError.cs`, `ErrorHandlingMiddleware.cs`, `UtcDateTimeJsonConverter.cs`, `AppTime.cs`, `EmailAddress.cs`, `ClubAccessService.cs`
  - `Infrastructure/Persistence/` — `AppDbContext.cs`, `AppDbContextFactory.cs`, `Migrations/` (`AddClubs`, `AddRecruitmentCampaigns`)
  - `Infrastructure/Auth/JwtTokenService.cs`, `Infrastructure/Email/EmailSender.cs`
  - `Features/Clubs/` — `Club.cs`, `ClubService.cs`, `ClubsController.cs`, `Responses.cs`
  - `Features/Campaigns/RecruitmentCampaign.cs` (schema only; API is T6)
  - `Features/Dev/` — `DevController.cs`, `DevOnlyControllers.cs`, `Requests.cs`, `Responses.cs`
- `backend/tests/ClubPass.Api.Tests/` — `ApiFactory.cs`, `FoundationTests.cs`, `UtcDateTimeJsonConverterTests.cs`
- `.github/workflows/ci.yml`, `render.yaml`, `docs/deployment/deploy-runbook.md`

## 4. Verification Commands & Observed Results
```bash
dotnet build backend/ClubPass.sln -c Release                      # Build succeeded, 0 warnings
dotnet ef migrations has-pending-model-changes --project src/ClubPass.Api   # No changes since the last migration
CLUBPASS_TEST_POSTGRES="Host=localhost;Port=5433;..." dotnet test backend/ClubPass.sln -c Release   # 18 passed
dotnet run (Development, port 5000)   # /health ok, /api/public/clubs → 2 clubs, /swagger 200, /api/dev/login → JWT
docker build backend + run with ASPNETCORE_ENVIRONMENT=Production   # /health ok, /api/dev/login 404, /swagger 404
```
Not done here: deploy to Render + Neon (needs the team's accounts); the runbook has the steps.

## 5. Human Review & Manual Corrections
- Pending review (Duy or Thiên Ý, per the new plan).
