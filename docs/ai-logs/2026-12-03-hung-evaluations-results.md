# AI Usage Log

- **Date:** 2026-12-03
- **Member:** Hưng (M4)
- **Branch / PR:** `feat/hung-evaluations-results` / PR #4
- **Task Reference:** Task 6 in `docs/superpowers/plans/2026-12-02-clubpass-4member-2round-deploy.md`
- **AI Tool & Model:** Claude Code — Claude Opus 5.5

## 1. Prompt / Intent Summary
Check Hưng's assignment in the plan and implement it if ready. Task 6 (BE Lane C) was ready after Phase 0 merged (PR #3). Task 9 (deploy + E2E) depends on Tasks 1–8 and was not started.
Implemented 2-round evaluations with private-notes security, round 1 / final decisions, and the campaign funnel report, test-first.

## 2. Key Architecture & Business Decisions
- **Submit evaluation:** only `Interviewer`; must be assigned to `InterviewSlotId` AND the application must hold an `Active` booking in that slot, else `403`. Upsert key `(ApplicationId, InterviewerId, slot.RoundNumber)`. Scores validated `0..10` (`400`); `TotalScore = Math.Round((C + T + F) / 3m, 2)`.
- **List by application:** Admin; ClubManager of the campaign's club; Interviewer only if assigned to a slot in which the application has a booking (for the requested round, if given). Everyone else `403`.
- **List by campaign:** Admin / same-club ClubManager. Average score computed in memory (decimal aggregates are not portable to SQLite used by unit tests).
- **Results:** `Round1Booked -> Round1Passed|Round1Failed`, `Round2Booked -> Accepted|Rejected`; any other source status `409`. ClubManager of another club `403`.
- **Funnel is cumulative:** each stage counts applications that reached it or went further. `Rejected` counts toward Round 1/2 stages only if the application has a round-2 booking (final rejection); otherwise it was rejected at screening. `Round1Failed`, `Accepted`, `Rejected` are terminal counts.
- **Applicant public result:** built only from application status (never reads `Evaluations`). Outcome labels: `Pending | Passed | Failed | NotReached`, final `Pending | Accepted | Rejected` — frontend localizes them (e.g. "Trúng tuyển"). Applicant may only read their own application.
- No changes to frozen DTOs / interfaces / entities (Lane C files only).

## 3. Files Created / Modified
- `backend/src/ClubRecruitment.Application/Services/EvaluationService.cs` — implemented
- `backend/src/ClubRecruitment.Application/Services/ResultService.cs` — implemented
- `backend/src/ClubRecruitment.API/Controllers/EvaluationsController.cs` — 3 endpoints incl. `GET /api/campaigns/{campaignId}/evaluations`
- `backend/src/ClubRecruitment.API/Controllers/ResultsController.cs` — 4 endpoints
- `backend/tests/ClubRecruitment.UnitTests/LaneCEvaluationsAndResultsTests.cs` — 5 required tests + extra guards (SQLite in-memory)
- `docs/ai-logs/2026-12-03-hung-evaluations-results.md` — this log

## 4. Verification Commands & Observed Results
```bash
# TDD red: tests run against the original NotImplemented stubs
dotnet test backend/ClubRecruitment.sln --filter LaneCEvaluationsAndResultsTests
# Failed! - Failed: 15, Passed: 0, Total: 15

# Green after implementation
dotnet test backend/ClubRecruitment.sln --filter LaneCEvaluationsAndResultsTests
# Passed! - Failed: 0, Passed: 15, Total: 15

dotnet build backend/ClubRecruitment.sln
# Build succeeded. 0 Warning(s), 0 Error(s)

dotnet test backend/ClubRecruitment.sln
# UnitTests: Passed 26/26, IntegrationTests: Passed 1/1
```

## 5. Human Review & Manual Corrections
- Reviewed by Hưng before opening PR #4.

## 6. PR #4 Review Follow-up (2026-12-03)
Reviewer (M1) requested changes; all items fixed:
- **[Blocking] Cross-round leak:** `ListByApplicationAsync` for an Interviewer now resolves the slot ids the interviewer is assigned to where the application has an **active** booking (round-filtered if given) and returns only evaluations of those slots. An interviewer assigned only to round 1 no longer sees round 2 evaluations when `roundNumber` is omitted.
- **[Blocking] Cancelled booking leak:** the same check requires `BookingStatus.Active`, so the interviewer of a cancelled/rescheduled slot gets `403`.
- **[Non-blocking]** `SubmitAsync` checks assignment before application existence (`403` instead of `404` probing); `InternalNotes` > 4000 chars returns `400`; `ResultService` only counts **active** round-2 bookings for funnel/public outcomes.
- Added 4 tests; all 4 failed against the pre-fix code and pass after the fix.

```bash
dotnet build backend/ClubRecruitment.sln   # Build succeeded. 0 Warning(s), 0 Error(s)
dotnet test backend/ClubRecruitment.sln    # UnitTests 30/30, IntegrationTests 1/1 passed
```
