# AI Usage Log

- **Date:** 2026-12-04
- **Member:** Duy
- **Branch / PR:** `feat/duy-t13-assignments` / PR, stacked on `feat/duy-t13-schema`
- **Task Reference:** T13 API: assign interviewers to slots without time conflicts, `GET /api/me/schedule`.
- **AI Tool & Model:** Claude Code — Claude Opus 5.5 (agy was delegated the `.http` file but hit its quota; Claude wrote it)

## 1. Prompt / Intent Summary
"tiếp phase": after the T13 schema PR, the API on top of it.

## 2. Key Architecture & Business Decisions
- `POST /api/slots/{slotId}/assignments {permissionId}` (201), `GET /api/slots/{slotId}/assignments`
  (CLUB_MANAGER, RECRUITER), `POST /api/assignments/{id}/cancel` (204, idempotent, keeps the first who/when),
  `GET /api/me/schedule?from&to` (any signed-in user; their own interviews only).
- Only CLUB_MANAGER of the slot's club (or SYSTEM_ADMIN) assigns/cancels; the permission must be an ACTIVE
  INTERVIEWER grant of the same club, else `400 INTERVIEWER_PERMISSION_INVALID`.
- Time conflicts are per person across clubs: inside a transaction, `pg_advisory_xact_lock(hashtextextended(email, 0))`
  serializes one interviewer's assignments, then an overlap check against ACTIVE assignments on ACTIVE slots
  (`other.StartAt < EndAt AND other.EndAt > StartAt`; adjacent slots are fine) → `409 INTERVIEWER_TIME_CONFLICT`
  with `details.conflictingSlotId`. Same slot → `409 ALREADY_ASSIGNED` (also from the partial unique index).
- Schedule shows only ACTIVE assignments on ACTIVE slots while the INTERVIEWER grant is ACTIVE (revoke hides it
  at once); default range today (UTC) + 30 days, `to > from`, at most 90 days, else `400 VALIDATION_ERROR`.
  No applicant data in the response.
- Known gap for T14 (Hưng): editing a slot's time after assignments can create overlaps; not re-checked here.

## 3. Files Created / Modified
- `backend/src/ClubRecruitment.Application/Services/InterviewAssignmentService.cs`, `DTOs/Assignments/{Requests,Responses}.cs`,
  `DependencyInjection.cs` (registration)
- `backend/src/ClubRecruitment.API/Controllers/InterviewAssignmentsController.cs`
- `backend/tests/ClubRecruitment.IntegrationTests/InterviewAssignmentApiTests.cs` — 21 tests
- `backend/http/t13-interview-assignments.http`

## 4. Verification Commands & Observed Results
```bash
# PostgreSQL 16 in a dedicated local container, throwaway database per test class. Not Neon.
dotnet test backend/ClubRecruitment.sln --filter InterviewAssignmentApiTests   # RED: 21 failed (no routes); GREEN: 21 passed
dotnet build backend/ClubRecruitment.sln -c Release                            # 0 warnings
dotnet test backend/ClubRecruitment.sln -c Release                             # 222 passed
dotnet ef migrations has-pending-model-changes ...                             # No changes
git diff --check                                                               # clean
```
Mutations (each reverted): no role filter, no permission-active filter in schedule, overlap counting cancelled slots,
adjacent slots as overlap → each caught by 1 test. Removing the advisory lock first **survived** (5 parallel
requests never raced); the parallel test was strengthened to 8 overlapping slots × 5 rounds: lock removed → failed
3/3 runs, real code → passed 3/3.

## 5. Human Review & Manual Corrections
- Strengthened the concurrency test after the lock mutation survived (no assertion removed).
- `.http` not run against a live server; the integration tests cover the same contract.
