# AI Usage Log

- **Date:** 2026-12-03
- **Member:** Hưng (M4)
- **Branch / PR:** `feat/hung-jwt-fresh-role` / PR not opened yet
- **Task Reference:** Follow-up of PR #8 review note 2 (stale role in JWT)
- **AI Tool & Model:** Claude Code — Claude Opus 5.5

## 1. Prompt / Intent Summary
The JWT carries `role` and `club_id` from sign-in time and lives for 480 minutes, so after an Admin changes a user's role or club (or deletes the user) the old token kept the old permissions until it expired. Fix it so an outdated token stops working immediately.

## 2. Key Architecture & Business Decisions
- **Check on every authenticated request:** `JwtBearerEvents.OnTokenValidated` runs `TokenUserStateChecker`, which loads the user's current `Role` and `ClubId` (one indexed primary-key lookup) and fails authentication when the user no longer exists or either value differs from the token claims → `401`.
- **Reject instead of silently refreshing claims:** the frontend already clears the token and returns to `/login` on `401` (PR #5), and signing in again issues a token with the new role. Rejecting also covers demotions (e.g. an ex-Admin) with no grace period.
- Claims with a missing/invalid `sub` or `role` are rejected too.
- Files outside Hưng's lane: `Program.cs` (auth pipeline) and a new `Infrastructure/Auth/TokenUserStateChecker.cs` — shared backbone files (M1). No DTO / interface / entity / `AppDbContext` / DI registration change.

## 3. Files Created / Modified
- `backend/src/ClubRecruitment.Infrastructure/Auth/TokenUserStateChecker.cs` — new
- `backend/src/ClubRecruitment.API/Program.cs` — `OnTokenValidated` hook
- `backend/tests/ClubRecruitment.UnitTests/TokenUserStateCheckerTests.cs` — 10 tests
- `docs/ai-logs/2026-12-03-hung-jwt-fresh-role.md` — this log

## 4. Verification Commands & Observed Results
```bash
dotnet test backend/ClubRecruitment.sln --filter TokenUserStateCheckerTests
# Passed! - Failed: 0, Passed: 10, Total: 10
# (tests and checker were written together; the tests were not run against a missing implementation first)

dotnet build backend/ClubRecruitment.sln -c Release      # 0 Warning(s), 0 Error(s)
dotnet test backend/ClubRecruitment.sln -c Release --no-build
# UnitTests 133/133, IntegrationTests 26/26 (PostgreSQL)

# Manual end-to-end check against the running API (local PostgreSQL, seeded demo data)
node jwt-check.mjs
# old token /me before change: 200
# admin assigns Interviewer: 200
# old token /me after change: 401
# old token /api/bookings/mine: 401
# re-login role: Interviewer | new token /api/interviewer-assignments/mine: 200
# admin token still valid: 200
```

## 5. Human Review & Manual Corrections
- Pending peer review.
