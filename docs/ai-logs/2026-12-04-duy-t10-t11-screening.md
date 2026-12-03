# AI Usage Log

- **Date:** 2026-12-04
- **Member:** Duy
- **Branch / PR:** `feat/duy-t10-t11-screening` / PR, stacked on `feat/duy-t12-slots` (uses `ClubAccessService` club roles and the T11 schema)
- **Task Reference:** T10 `PUT /api/applications/{id}/screening-result`, T11 `POST /api/campaigns/{id}/screening/publish`.
- **AI Tool & Model:** Claude Code — Claude Opus 5.5 (code, tests, review)

## 1. Prompt / Intent Summary
Next Duy tasks after T12: record the internal screening decision (T10), then publish the round, invite PASS applicants and send emails #2/#3 (T11).

## 2. Key Architecture & Business Decisions
- **T10 who:** CLUB_MANAGER or RECRUITER of the campaign's club (SYSTEM_ADMIN too); others 403. Unknown application 404 `APPLICATION_NOT_FOUND`, cancelled campaign 409 `CAMPAIGN_CANCELLED`.
- **T10 upsert:** one `INSERT ... ON CONFLICT (ApplicationId, RoundType) DO UPDATE ... WHERE NOT IsPublished`: parallel saves keep one row; a published result can no longer change (409 `SCREENING_ALREADY_PUBLISHED`). Decision `PENDING|PASS|FAIL`, note ≤ 2000, both reported as `VALIDATION_ERROR`.
- **T11 who:** CLUB_MANAGER (SYSTEM_ADMIN); RECRUITER 403. `bookingDeadline` required and in the future.
- **T11 all-or-nothing:** refused with 409 `SCREENING_INCOMPLETE` (+ `undecidedCount`) while any application has no PASS/FAIL. In one transaction: publish every unpublished decision (`UPDATE ... RETURNING`) and insert one invitation per PASS (`ON CONFLICT DO NOTHING` on the unique index). Repeating or racing the call publishes and invites each applicant once.
- **Emails:** sent after commit with idempotency keys `application:{id}:screening:invitation|failed`, never contain the internal note; a provider failure is logged and never rolls back decisions or invitations.

## 3. Files Created / Modified
- `backend/src/ClubPass.Api/Features/Screening/` — `ScreeningController.cs`, `ScreeningService.cs`, `Requests.cs`, `Responses.cs`
- `backend/src/ClubPass.Api/Program.cs` — registers `ScreeningService`
- `backend/tests/ClubPass.Api.Tests/ScreeningApiTests.cs` — 13 tests (incl. theories) through the real API and PostgreSQL

## 4. Verification Commands & Observed Results
```bash
# PostgreSQL 16 in a dedicated local container, throwaway database per test class. Not Neon.
dotnet test backend/ClubPass.sln   # 193 passed, 0 failed
```

## 5. Human Review & Manual Corrections
- `.http` story for T10/T11 not written yet (follow-up).
- Codex second review unavailable (usage limit); reviewed by Claude.
