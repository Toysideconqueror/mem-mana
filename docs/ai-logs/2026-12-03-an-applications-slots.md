# AI Usage Log

- **Date:** 2026-12-03
- **Member:** An (M3) lane — implemented by Hưng (M4) at the team's request
- **Branch / PR:** `feat/an-applications-slots` / PR not opened yet
- **Task Reference:** Task 4 in `docs/superpowers/plans/2026-12-02-clubpass-4member-2round-deploy.md`
- **AI Tool & Model:** Claude Code — Claude Opus 5.5

## 1. Prompt / Intent Summary
Task 4 (BE Lane B part 1) was still stubbed on `main`, blocking the frontend (PR #5) and Task 9 E2E. Hưng was asked to complete An's tasks. Implemented applications, 2-round interview slots and overlap-free interviewer assignments, test-first, touching only Lane B paths.

## 2. Key Architecture & Business Decisions
- **Apply:** only `Applicant`; campaign must be `Open` and `UtcNow <= ApplicationDeadlineUtc` (else `409`); duplicate apply `409` (also catches a concurrent duplicate via the unique `(CampaignId, ApplicantId)` index); motivation required ≤ 4000 chars, portfolio must be an absolute http(s) URL ≤ 1000 chars (`400`).
- **Read application:** Admin; ClubManager of the campaign's club; applicant only their own; Interviewer only if assigned to a slot where the application has an **active** booking. `ApplicationDto` carries no evaluation data, so `InternalNotes` cannot leak.
- **Round 1 eligibility:** only from `Submitted` (`409` otherwise) → `ApprovedForRound1` or `Rejected`.
- **Slots:** Admin / same-club ClubManager create and delete. Validates round 1|2, `End > Start`, capacity 1..500, location 1..300 chars; times normalized to UTC. Listing: Admin, same-club ClubManager/Interviewer, or an Applicant who applied to that campaign.
- **Delete slot:** `409` if it has bookings **or evaluations** — the FK cascades would otherwise silently delete evaluations of that slot.
- **Assignments:** target must be an `Interviewer` of the campaign's club (`400`); duplicate `409`; overlap uses half-open intervals `existing.Start < target.End && target.Start < existing.End`, so 10:00–11:00 and 11:00–12:00 are allowed.
- **Interviewer "mine":** only active bookings; `HasMyEvaluation` per (application, slot round). Built from 3 flat queries assembled in memory (SQLite in unit tests has no `APPLY`).
- No changes to frozen DTOs / interfaces / entities / `AppDbContext`.

## 3. Files Created / Modified
- `backend/src/ClubRecruitment.Application/Services/ApplicationService.cs` — implemented
- `backend/src/ClubRecruitment.Application/Services/InterviewSlotService.cs` — implemented
- `backend/src/ClubRecruitment.Application/Services/InterviewerAssignmentService.cs` — implemented
- `backend/src/ClubRecruitment.API/Controllers/ApplicationsController.cs` — 5 endpoints
- `backend/src/ClubRecruitment.API/Controllers/InterviewSlotsController.cs` — 3 endpoints
- `backend/src/ClubRecruitment.API/Controllers/InterviewerAssignmentsController.cs` — 3 endpoints
- `backend/tests/ClubRecruitment.UnitTests/LaneBApplicationsAndSlotsTests.cs` — 4 required tests + guards (SQLite in-memory)
- `docs/ai-logs/2026-12-03-an-applications-slots.md` — this log

## 4. Verification Commands & Observed Results
```bash
# TDD red against the NotImplemented stubs
dotnet test backend/ClubRecruitment.sln --filter LaneBApplicationsAndSlotsTests
# Failed! - Failed: 37, Passed: 0, Total: 37

# Green after implementation
dotnet test backend/ClubRecruitment.sln --filter LaneBApplicationsAndSlotsTests
# Passed! - Failed: 0, Passed: 37, Total: 37

dotnet build backend/ClubRecruitment.sln
# Build succeeded. 0 Warning(s), 0 Error(s)

dotnet test backend/ClubRecruitment.sln
# UnitTests: Passed 67/67, IntegrationTests: Passed 1/1
```

## 5. Human Review & Manual Corrections
- Pending review by An / the team.
