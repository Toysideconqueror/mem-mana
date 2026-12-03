# ClubPass — AI Agent & Engineering Rules (Single Source of Truth)

> **MANDATORY:** Every AI coding assistant (Antigravity, Claude Code, Cursor, GitHub Copilot, Codex) and every team member working in this repository MUST read and follow this file BEFORE planning or editing any file.

## 1. Project Context & Architecture

- **Product:** ClubPass — 2-Round Club Recruitment Interview Platform (`PostgreSQL 16` + `.NET 10` API + `Next.js 15` TypeScript Frontend).
- **Canonical 3-Member SRS Plan:** [docs/requirements/ke-hoach-nhom-chot.md](docs/requirements/ke-hoach-nhom-chot.md)
- **Backend Architecture (`backend/src/ClubRecruitment.*`, solution `backend/ClubRecruitment.sln`) — Clean Architecture, 4 projects:**
  - `ClubRecruitment.Domain/Entities/<Feature>/` — entities + enums only (no EF Core, no ASP.NET Core).
  - `ClubRecruitment.Application/` — use cases: `Services/<Feature>Service.cs`, `DTOs/<Feature>/Requests.cs` + `Responses.cs`, `Common/` (`ApiException`, `AppTime`, email normalization) and `Common/Interfaces/` (`IAppDbContext`, `ICurrentUser`, `IDatabaseErrors`, `IEmailSender`/`IEmailTransport`, `IJwtTokenService`, `IGoogleTokenVerifier`, `IEmailContentProtector`). Provider-neutral: no Npgsql, no ASP.NET Core.
  - `ClubRecruitment.Infrastructure/` — `Persistence/` (`AppDbContext : IAppDbContext`, `Configurations/<Entity>Configuration.cs`, `Migrations/`, `DatabaseErrors`, demo seeder), `Auth/` (JWT), `Google/`, `Email/` (Resend/logging transports, content protector).
  - `ClubRecruitment.API/` — `Controllers/`, `Middleware/` (error format), `Auth/HttpCurrentUser`, `Program.cs` (`AddApplication()` + `AddInfrastructure()`).
  - Dependency rule: `API → Application ← Infrastructure`, everything `→ Domain`. Flow: `Controller → Service → IAppDbContext (AppDbContext) → PostgreSQL`.
  - **Do NOT** add Handler/Result/Validator wrappers, empty files, or placeholder interfaces; add an interface only when Application needs something Infrastructure implements.
  - `AppDbContext` uses `ApplyConfigurationsFromAssembly` to prevent merge conflicts when adding tables.
  - **Never return EF Core entities directly from API endpoints** — always map to DTOs in `Responses.cs`.
- **4 Staff Roles (`UPPER_SNAKE_CASE` in JSON):** `SYSTEM_ADMIN`, `CLUB_MANAGER`, `RECRUITER`, `INTERVIEWER`.
  - Applicants do not have staff accounts; they interact via `/api/public/*` and access-token lookup (`X-Access-Token`).
- **2 Recruitment Rounds (`RoundType`):** `SCREENING` (Round 1) and `INTERVIEW` (Round 2), sharing the `RoundResult` table.
- **Frontend (`frontend/`):** Next.js 15 App Router + TypeScript + `pnpm`. Generate API types directly from `/openapi/v1.json` via `openapi-typescript` at M3.

## 2. 3-Member Lane Ownership & Anti-Blocking Protocol

**Stay strictly within your assigned SRS tasks on every branch.** Coordinate via schema-first PRs when another teammate needs a foreign-key table.

| Member | Lane | SRS Tasks |
|---|---|---|
| **Hưng** | BE Core (Critical Path + Deploy) | P0 (`T0, T1, T2`, schema `T6`) · `T3, T5` · `T8, T9` · `T14, T15` · update `T8` `INTERVIEWER` filter after `T13` · `T16, T17, T18` · Deploy Render + Neon |
| **Duy** | BE Support (Permissions, Slots, Screening, Email, Stats) | `T4` · `T12` · `T10, T11` · `T13` · `T19` (`EmailDelivery` + retry) · API `T6, T7` · `T21` · `.http` test suite *(Dynamic load-balancing: take `T18` if finished early)* |
| **Thiên Ý** | Coordinator, Google/Email Infra, PR Review & Swagger QA → Full Frontend | Stage A: `AGENTS.md`/`CLAUDE.md` + 5-section PR template · Google OAuth Client ID + Test Users · Resend HTTP email + env config · Swagger QA/Review on every PR · M3 `openapi-typescript` → Stage B: Full Next.js 15 Frontend |

- **Mandatory Scope (`T0–T19, T21`):** 100% required.
- **Conditional Scope (`T20` — Google Calendar & Meet):** Manual Meet link entry in `T12` is the default. Only build `T20` after `T14–T15` and `T19` are done and real Google Workspace credentials are available; otherwise keep sample placeholders in `appsettings.Example.json` only and document the reason in the final handoff report.
- **Schema-First, API-Second:** For tables needed by the other BE dev (`ClubUserPermission`, `InterviewSlot`, `Application`, `InterviewInvitation`, `InterviewAssignment`), open and merge a small `-schema` PR (Entity + `IEntityTypeConfiguration` + Migration only) first, then implement Service/Controller in a follow-up PR.
- **30-Minute SLA Takeover:** If a milestone PR (`P0` H2.0, `T4` H3.5, `T12 schema` H5.0, `T8 schema` H5.5, `T11 schema` H6.5, `T13` H9.0) is >30 minutes overdue, the designated backup teammate continues directly from the in-progress branch while the original owner moves to the next task. Thiên Ý tracks these deadlines.
- **Dev Login Bypass (Local Only):** `POST /api/dev/login { email }` is registered **only** when `app.Environment.IsDevelopment()` so Duy can test `ClubAccessService`-protected APIs before `T5` merges.

## 3. Non-Negotiable Engineering, Database & Security Rules

1. **Standard Error JSON:** Every error returns `{ "code": "ERROR_CODE", "message": "...", "details": ... }` via `ApiException` / `ErrorHandlingMiddleware` with stable codes (`CAMPAIGN_CLOSED`, `DUPLICATE_STUDENT_ID`, `CONSENT_REQUIRED`, `SLOT_FULL`, `INTERVIEWER_TIME_CONFLICT`, `PERMISSION_REVOKED`, `EVALUATION_FORBIDDEN`, `SYSTEM_ADMIN_REQUIRED`, etc.). Never expose raw stack traces.
2. **UTC Timezones:** Store and compare all timestamps in UTC (`timestamp with time zone` in PostgreSQL). Convert to configured timezone (`App:TimeZone = Asia/Ho_Chi_Minh`) only at UI/email rendering layers.
3. **Database Code-First & Data Preservation:**
   - **One migration per task**, containing ONLY that task's tables/columns. Never put seed data inside migrations (use `DemoDataSeeder` gated by `Seed:DemoData`).
   - **No auto-migrate in Production:** Never auto-run `MigrateAsync()` on Render. Review the generated migration carefully, then run `dotnet ef database update` manually against Neon.
   - **No hard deletes (`Remove()`)** on business tables (`Application`, `RoundResult`, `InterviewSlot`, `InterviewAssignment`, `InterviewBooking`, `InterviewEvaluation`, `EvaluationDetail`). Cancel slots/assignments via status update (`CANCELLED`).
   - **Never hand-edit `AppDbContextModelSnapshot.cs`:** If it conflicts, delete your local migration, rebase onto `main`, and re-run `dotnet ef migrations add`.
   - **Never delete or modify a migration already applied to Neon;** always create a forward migration.
4. **Google Sign-In & Instant Permission Revocation (`T3, T4, T5`):**
   - Frontend uses Google Identity Services with scopes `openid email profile` only and posts `{ idToken }` to `POST /api/auth/google`.
   - Backend verifies the token signature via `Google.Apis.Auth` (audience `Google:ClientId` / env `Google__ClientId`), normalizes email, checks active DB permissions (`ClubUserPermission` `ACTIVE` or `Auth:SystemAdminEmails`), and issues a short-lived JWT carrying caller identity only.
   - Every staff request MUST re-query live DB permissions via `ClubAccessService` — never trust `email`, `role`, or `clubId` from FE payloads or static JWT claims. Revoking a permission takes effect on the very next request.
5. **Applicant Form & Access Token Security (`T8, T9`):**
   - **Exact 7 fields + mandatory checkbox:** `FullName`, `StudentId`, `Major`, `Semester`, `Email`, `PhoneNumber`, `FacebookUrl`. Do NOT add DOB, gender, avatar, password, faculty, or class.
   - **Consent audit:** Persist `ConsentVersion`, `ConsentText` (`"I understand and accept the challenges and requirements of the [Club Name] recruitment process."`), and `ConsentedAt` (UTC).
   - **Hashed access token:** Generate 32 random bytes (`RandomNumberGenerator`) encoded as base64url; store **SHA-256 hash + `ExpiresAt` only** in `ApplicationAccessToken`. Deliver via URL fragment `/status#t=<token>`, send back via header `X-Access-Token`. Never log the raw token and never allow public lookup by `StudentId` or application ID.
6. **Concurrency & Booking Safety (`T14, T15`):**
   - Lock target `InterviewSlot` rows inside a PostgreSQL transaction (`FOR UPDATE`) before checking capacity so concurrent requests for the last seat produce exactly 1 success and `409 SLOT_FULL` for the rest.
   - Slot change (`T15`) validates the new slot first, swaps atomically in a transaction (errors preserve the original booking), enforces `idempotencyKey`, and records `BookingHistory`.
7. **Evaluation Privacy & Post-Publish Audit (`T16, T17, T18`):**
   - **Applicants** must NEVER see evaluation scores, criteria breakdowns, or internal notes on any endpoint.
   - **INTERVIEWER** can only view/edit their own evaluations in assigned slots (`403` on other interviewers' evaluations) and (after `T13`) only see applications belonging to their assigned slots in `T8`.
   - **CLUB_MANAGER** can view all evaluations in their managed club only.
   - **RECRUITER** can only view evaluations/summaries within campaigns granted in `EvaluationViewPermission` (reused consistently across `T17`, `T18`, and exports).
   - **Post-publish Round 2 edits (`T18`):** Only `CLUB_MANAGER`, with a non-empty `reason`, automatically logged to `RoundResultHistory`.
8. **HTTP Email Delivery (`T19`):**
   - Render free blocks SMTP; use HTTP API (**Resend** — finalized by team, `Email:Provider = Resend`) from a shared club sender address.
   - Track all 5 `EmailType`s in `EmailDelivery` with unique `IdempotencyKey` (safe retries, no duplicates). Email failures save `FAILED` + error message and MUST NEVER rollback applications, results, or bookings.
9. **TDD, Secrets & Git Safety:**
   - Run `git config core.hooksPath .githooks` after cloning. Never commit secrets, `.env`, API keys, or `bin/`/`obj/`/`node_modules/`. Never use `--no-verify`.
   - Verify before committing:
     - Backend: `dotnet build backend/ClubRecruitment.sln --configuration Release`, `dotnet ef migrations has-pending-model-changes --project backend/src/ClubRecruitment.Infrastructure --startup-project backend/src/ClubRecruitment.API --no-build --configuration Release`, and `dotnet test backend/ClubRecruitment.sln` (with PostgreSQL 16).
     - Frontend: `pnpm --dir frontend lint && pnpm --dir frontend test && pnpm --dir frontend build`.

## 4. Git Branching, PR Workflow & Swagger QA Gate

1. Never push directly to `main`.
2. Branch naming:
   - Foundation: `chore/p0-foundation`
   - Backend: `feat/<hung|duy>-t<NN>-<chu-de>` (append `-schema` for schema-first PRs, e.g. `feat/hung-t08-schema`)
   - Frontend: `feat/y-fe-<man-hinh>`
   - Governance/Infra/QA: `chore/y-<chu-de>`
3. Every PR MUST fill out all **5 mandatory SRS sections** in `.github/pull_request_template.md`.
4. **API contract sync:** Any route, status code, or field change must update Section 5 of `docs/requirements/ke-hoach-nhom-chot.md` in the same PR and notify Thiên Ý immediately.
5. **Merge rules:** Squash merge into `main` only after CI is green (`Backend (.NET)`, `Frontend (Next.js)`, `ai-log-check`) and **≥ 1 peer approval**. Merge migration PRs strictly one at a time and notify the team immediately to rebase.
6. **Mandatory Swagger QA Gate:** Security/concurrency-critical PRs (**`T4, T5, T8, T9, T14–T18`**) MUST be tested live on Swagger by Thiên Ý before merging.

## 5. Mandatory AI Usage Logging Protocol

Every AI-assisted PR touching `backend/`, `frontend/`, `tests/`, `render.yaml`, `compose.yaml`, or `.github/workflows/` MUST include a log file in `docs/ai-logs/`:

- **Filename:** `docs/ai-logs/YYYY-MM-DD-<ten>-t<NN>-<chu-de>.md` (or `YYYY-MM-DD-y-<chu-de>.md` for non-task coordinator PRs).
- **Template:** Copy `docs/ai-logs/TEMPLATE.md` and record exact prompts/goals, decisions, changed files, verification commands/outputs, and manual human edits.
- **CI Enforcement:** GitHub Actions `ai-log-check` fails any qualifying PR missing an added/modified file under `docs/ai-logs/`.
