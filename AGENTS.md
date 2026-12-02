# ClubPass — AI Agent & Engineering Rules (Single Source of Truth)

> **MANDATORY:** Every AI coding assistant (Antigravity, Claude Code, Cursor, GitHub Copilot, Codex) and every team member working in this repository MUST read and follow this file BEFORE planning or editing any file.

## 1. Project Context & Architecture

- **Product:** ClubPass — 2-Round Club Recruitment Interview Platform (`PostgreSQL 16` + `.NET 10` Clean Architecture API + `Next.js 15` TypeScript Frontend).
- **Canonical Spec:** `docs/superpowers/specs/2026-12-02-clubpass-architecture-spec.md`
- **Canonical Plan:** `docs/superpowers/plans/2026-12-02-clubpass-4member-2round-deploy.md`
- **4 Roles (`UserRole` enum — exact spelling):** `Admin`, `ClubManager`, `Interviewer`, `Applicant`.
- **2 Interview Rounds:** `RoundNumber` is strictly `1` or `2` across `InterviewSlot`, `Booking`, and `Evaluation`.
- **Application Lifecycle:**
  `Submitted` -> `ApprovedForRound1` -> `Round1Booked` -> `Round1Passed` / `Round1Failed` -> `Round2Booked` -> `Accepted` / `Rejected` (or `Submitted` -> `Rejected`).

## 2. Strict 4-Member Lane Ownership (Zero-Conflict Boundary)

**NEVER edit files outside your assigned lane on a feature branch.** If a shared Entity, `AppDbContext`, or frozen DTO/Interface needs a change, stop and ask Member 1 (Leader) to land a `chore/contract-*` PR first.

| Member | Lane | Branch Pattern | Exclusive Paths |
|---|---|---|---|
| **Member 1 (Leader)** | Phase 0 Backbone + All Frontend UI | `chore/phase0-backbone`, `feat/m1-*` | Phase 0: root AI files, `.github/`, `.githooks/`, `Domain/`, `Infrastructure/`, `Application/DTOs/`, `Application/Interfaces/`. Phase 1: `frontend/**` |
| **Member 2 — Duy** | BE Lane A (Auth, Clubs, AccessControl, Campaigns) | `feat/duy-*` | `backend/src/ClubRecruitment.API/Controllers/{Auth,Clubs,AccessControl,Campaigns}Controller.cs`, `backend/src/ClubRecruitment.Application/Services/{Auth,Club,AccessControl,Campaign}Service.cs`, `backend/tests/**/LaneA*Tests.cs` |
| **Member 3 — An** | BE Lane B (Applications, Slots, Assignments, Bookings) | `feat/an-*` | `backend/src/ClubRecruitment.API/Controllers/{Applications,InterviewSlots,InterviewerAssignments,Bookings}Controller.cs`, `backend/src/ClubRecruitment.Application/Services/{Application,InterviewSlot,InterviewerAssignment,Booking}Service.cs`, `backend/tests/**/LaneB*Tests.cs` |
| **Member 4 — Hưng** | BE Lane C (Evaluations, Results) + Deploy + E2E | `feat/hung-*` | `backend/src/ClubRecruitment.API/Controllers/{Evaluations,Results}Controller.cs`, `backend/src/ClubRecruitment.Application/Services/{Evaluation,Result}Service.cs`, `backend/tests/**/LaneC*Tests.cs`, `render.yaml`, `frontend/vercel.json`, `.github/workflows/ci.yml`, `tests/e2e/**` |

**Deferred Stubs (DO NOT implement in this sprint):** `DepartmentsController`, `ApplicationFormsController`, `ProfileController`, `ScreeningController` and their services stay stubbed so DI stays green without scope creep.

## 3. Non-Negotiable Engineering & Security Rules

1. **Errors:** Always throw `AppException` subclasses (`BadRequestException` 400, `UnauthorizedException` 401, `ForbiddenException` 403, `NotFoundException` 404, `ConflictException` 409). Never return raw stack traces.
2. **Timezones:** Store and compare all dates/times in UTC (`DateTime` with `Utc` kind, property suffix `*Utc`).
3. **Tenant & Role Isolation:** Every `ClubManager` write/read on campaigns, applications, slots, evaluations, and results MUST verify `entity.ClubId == currentUser.ClubId`, otherwise throw `ForbiddenException`.
4. **Concurrency Safety (Lane B):** `BookingService` MUST lock target `InterviewSlot` rows inside a PostgreSQL transaction (`FOR UPDATE`) before checking `BookedCount < Capacity` to prevent last-seat overbooking.
5. **Private Notes Security (Lane C):** `Evaluation.InternalNotes` and raw rubric scores MUST NEVER appear in any `Applicant`-accessible DTO or endpoint. Unassigned `Interviewer`s requesting evaluations MUST receive `403 Forbidden`.
6. **TDD First:** Write failing unit/integration tests before implementing production logic. Run `dotnet test backend/ClubRecruitment.sln` (backend) or `pnpm --dir frontend test && pnpm --dir frontend lint && pnpm --dir frontend build` (frontend) before committing.
7. **Git Safety:** Immediately after `git clone`, run `git config core.hooksPath .githooks`. Never commit `.env`, API keys, secrets, or `bin/`/`obj/`/`node_modules/`. Never use `--no-verify`.

## 4. Mandatory AI Usage Logging Protocol

Every AI-assisted task that modifies `backend/`, `frontend/`, `tests/`, or deployment config MUST include a log entry committed in `docs/ai-logs/`:

- **Filename:** `docs/ai-logs/YYYY-MM-DD-<member>-<short-topic>.md` (e.g. `docs/ai-logs/2026-12-02-duy-auth-clubs-campaigns.md`, `docs/ai-logs/2026-12-02-an-conflict-free-booking.md`, `docs/ai-logs/2026-12-02-hung-evaluations-results.md`, `docs/ai-logs/2026-12-02-m1-fe-core-applicant.md`).
- **Format:** Copy `docs/ai-logs/TEMPLATE.md` and fill out every section honestly (AI tool & model, prompt/goal summary, decisions, files changed, verification commands & outputs, manual human review edits).
- **Enforcement:** GitHub Actions `ai-log-check` FAILS any PR touching `backend/` or `frontend/` without an added/updated file in `docs/ai-logs/`.

## 5. Mandatory Pull Request & Peer Review Workflow

1. Never commit or push directly to `main` after Phase 0.
2. Branch off latest `main`: `git checkout main && git pull origin main && git checkout -b feat/<member>-<topic>`.
3. Commit small, tested increments plus your `docs/ai-logs/` file.
4. Open a Pull Request to `main` using `.github/pull_request_template.md`.
5. Request review from teammates. **A PR MUST pass all CI checks and receive at least 1 approval from any other team member before merging.**
