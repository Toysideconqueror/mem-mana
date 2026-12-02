# ClubPass — Architecture, 2-Round Interview Flow & 4-Member AI Governance Spec

**Date:** 2026-12-02
**Team Size:** 4 members (Member 1: Leader/Backbone + FE, Member 2 — Duy: BE Lane A, Member 3 — An: BE Lane B, Member 4 — Hưng: BE Lane C + Deploy/E2E)
**Target Timeline:** < 1 day (~8–10 hours)
**Deployment Target:** Vercel (Next.js `frontend/`) + Render Docker (.NET 10 `backend/`) + Neon/Supabase (PostgreSQL 16)

---

## 1. Goals, Non-Goals & Anti-Goals

### Goals
1. **Working 2-Round Interview System** deployed live with HTTPS and seeded demo accounts for all 4 roles.
2. **4 Distinct Actors & RBAC:**
   - `Admin`: Create/manage clubs, list users, assign roles (`Admin`, `ClubManager`, `Interviewer`, `Applicant`) and club membership.
   - `ClubManager`: Create recruitment campaigns (2 interview rounds), approve applications into Round 1, create interview slots per round, assign interviewers, finalize Round 1 pass/fail, and publish final results + funnel stats.
   - `Interviewer`: View only assigned interview slots and applicants, submit rubric scores and **private internal notes** per round.
   - `Applicant`: Browse open campaigns, submit applications, self-book/reschedule/cancel interview slots for Round 1 and (once Round 1 Passed) Round 2, track real-time status and final result.
3. **Core Real-World Business Guarantees:**
   - **Zero overbooking (Concurrency safety):** Two applicants booking the last remaining seat simultaneously -> strictly 1 succeeds (`201`), 1 gets `409 Conflict`.
   - **Zero schedule overlaps:** Interviewers cannot be assigned to overlapping slots; applicants cannot hold overlapping bookings.
   - **Strict round gating:** Applicant cannot book Round 2 until `Status == Round1Passed`.
   - **Strict note privacy:** `InternalNotes` and raw evaluation scores are visible ONLY to the assigned `Interviewer`, that club's `ClubManager`, and `Admin` — never to `Applicant` or unassigned `Interviewer` (`403 Forbidden`).
   - **Club tenant isolation:** A `ClubManager` of Club A cannot manage campaigns, slots, or results of Club B (`403 Forbidden`).
4. **Transparent AI Governance & Git Discipline:**
   - Single Source of Truth rules in `AGENTS.md`, bridged automatically to `CLAUDE.md`, `.cursor/rules/clubpass.mdc`, and `.github/copilot-instructions.md` so any member's AI follows identical rules immediately after `git clone`/`git pull`.
   - Mandatory AI usage logs committed to `docs/ai-logs/YYYY-MM-DD-<member>-<topic>.md` on every feature PR.
   - Mandatory PR workflow: branch -> PR -> CI green -> **at least 1 peer approval from any other teammate** -> merge to `main`.

### Non-Goals (< 1 Day Scope Cut)
- Dynamic drag-and-drop custom form builder (`ApplicationFormsController` remains stubbed; applications use structured fields: `FullName`, `StudentCode`, `Phone`, `Motivation`, `PortfolioUrl`).
- Multi-department sub-routing (`DepartmentsController` remains stubbed).
- Email delivery / forgot-password SMTP flow (`forgot-password` / `reset-password` pages display static info or stay deferred).
- Separate Round 0 document rubric scoring (`ScreeningController` remains stubbed; ClubManager approves submitted applications into Round 1 directly).

### Anti-Goals (What Makes This Project Fail)
- Merge conflicts caused by teammates editing shared files or inventing mismatched API contracts.
- Unlogged AI code generation or unreviewed direct pushes to `main`.
- Broken deployment (CORS failure, missing DB migration, or empty production database with no demo data).

---

## 2. Domain Model & 2-Round State Machine

### Core Entities (`ClubRecruitment.Domain`)
1. `User` (`Id`, `Email` [unique], `PasswordHash`, `FullName`, `StudentCode?`, `Phone?`, `Role` enum, `ClubId?` FK -> `Club`)
2. `Club` (`Id`, `Name` [unique], `Slug` [unique], `Description`, `IsActive`)
3. `Campaign` (`Id`, `ClubId` FK, `Title`, `Description`, `Status` enum `Draft|Open|Closed`, `ApplicationDeadlineUtc`, `Round1Title`, `Round2Title`)
4. `Application` (`Id`, `CampaignId` FK, `ApplicantId` FK -> `User`, `Motivation`, `PortfolioUrl?`, `Status` enum, unique `(CampaignId, ApplicantId)`)
5. `InterviewSlot` (`Id`, `CampaignId` FK, `RoundNumber` int `1|2`, `StartTimeUtc`, `EndTimeUtc`, `Location`, `Capacity` int >= 1, `BookedCount` int >= 0)
6. `InterviewerAssignment` (`Id`, `InterviewSlotId` FK, `InterviewerId` FK -> `User`, unique `(InterviewSlotId, InterviewerId)`)
7. `Booking` (`Id`, `ApplicationId` FK, `InterviewSlotId` FK, `RoundNumber` int `1|2`, `Status` enum `Active|Cancelled`, unique partial index `(ApplicationId, RoundNumber) WHERE Status = Active`)
8. `Evaluation` (`Id`, `ApplicationId` FK, `InterviewSlotId` FK, `InterviewerId` FK, `RoundNumber` int `1|2`, `CommunicationScore` 0..10, `TechnicalScore` 0..10, `CultureFitScore` 0..10, `TotalScore` decimal, `Recommendation` enum `Pass|Fail|Consider`, `InternalNotes` string, unique `(ApplicationId, InterviewerId, RoundNumber)`)

### Application Status State Machine
```text
Submitted
  ├──(ClubManager reject)──> Rejected
  └──(ClubManager approve)─> ApprovedForRound1
                               └──(Applicant books R1 slot)──> Round1Booked
                                                                 ├──(ClubManager R1 Fail)──> Round1Failed
                                                                 └──(ClubManager R1 Pass)──> Round1Passed
                                                                                               └──(Applicant books R2 slot)──> Round2Booked
                                                                                                                                 ├──(ClubManager Final Reject)──> Rejected
                                                                                                                                 └──(ClubManager Final Accept)──> Accepted
```
*(Rescheduling replaces the active `Booking` for the same round without changing status; cancelling returns `Round1Booked -> ApprovedForRound1` or `Round2Booked -> Round1Passed`.)*

---

## 3. Team Lane Boundaries (Zero-Conflict Split)

| Member | Role | Branch Pattern | Exclusive Paths | Primary Reviewer Pool |
|---|---|---|---|---|
| **M1 (Leader)** | Phase 0 Backbone + All Frontend UI | `chore/backbone` -> `feat/m1-*` | Phase 0: `AGENTS.md`, AI bridges, `Domain/`, `AppDbContext`, `DTOs/`, `Interfaces/`. Phase 1: `frontend/**` | Any of Duy, An, Hưng |
| **M2 — Duy** | BE Lane A (Auth, Admin, Clubs, Campaigns) | `feat/duy-*` | `Controllers/{Auth,Clubs,AccessControl,Campaigns}Controller.cs`, `Services/{Auth,Club,AccessControl,Campaign}Service.cs`, matching tests | Any of M1, An, Hưng |
| **M3 — An** | BE Lane B (Applications, Slots, Assignments, Bookings) | `feat/an-*` | `Controllers/{Applications,InterviewSlots,InterviewerAssignments,Bookings}Controller.cs`, `Services/{Application,InterviewSlot,InterviewerAssignment,Booking}Service.cs`, matching tests | Any of M1, Duy, Hưng |
| **M4 — Hưng** | BE Lane C (Evaluations, Results) + Cloud Deploy + E2E | `feat/hung-*` | `Controllers/{Evaluations,Results}Controller.cs`, `Services/{Evaluation,Result}Service.cs`, `render.yaml`, `frontend/vercel.json`, `.github/workflows/ci.yml`, `tests/e2e/**`, matching tests | Any of M1, Duy, An |

---

## 4. Global Technical Constraints
- **Backend:** `.NET 10.0` (`global.json` `10.0.403`), ASP.NET Core Web API, EF Core 10 + `Npgsql.EntityFrameworkCore.PostgreSQL`, JWT Bearer (`HS256`), `BCrypt.Net-Next` (or ASP.NET `PasswordHasher<User>`), xUnit.
- **Frontend:** `Next.js 15.1+`, `React 19`, `TypeScript 5.7`, `pnpm 9.15`, `Vitest 3`.
- **Database:** PostgreSQL 16 (local Docker `compose.yaml`, production Neon/Supabase).
- **Error Contract:** All API errors throw `AppException` subclasses (`BadRequestException` 400, `UnauthorizedException` 401, `ForbiddenException` 403, `NotFoundException` 404, `ConflictException` 409) rendered as RFC 7807 `application/problem+json` by `ExceptionHandlingMiddleware`.
- **Security & Git:** `.githooks/pre-commit` + `.githooks/pre-push` active; zero secrets committed; every feature PR includes an AI log in `docs/ai-logs/` and requires >= 1 peer approval before merge.
