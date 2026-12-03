# AI Usage Log

- **Date:** 2026-12-03
- **Member:** An (M3) lane — implemented by Hưng (M4) at the team's request
- **Branch / PR:** `feat/an-conflict-free-booking` / PR not opened yet
- **Task Reference:** Task 5 in `docs/superpowers/plans/2026-12-02-clubpass-4member-2round-deploy.md`
- **AI Tool & Model:** Claude Code — Claude Opus 5.5

## 1. Prompt / Intent Summary
Implement conflict-free 2-round slot booking with a last-seat concurrency guard (BE Lane B part 2), test-first against a real PostgreSQL, and run those integration tests in CI.

## 2. Key Architecture & Business Decisions
- **Transaction + row lock before the capacity check:** book / reschedule / cancel each open a transaction, row-lock the affected `InterviewSlots` rows in ascending `Id` order (reschedule locks both old and new, so opposite-direction swaps cannot deadlock), then re-read `BookedCount` and check `BookedCount < Capacity`.
- **Deviation from the plan's `FromSqlInterpolated(... FOR UPDATE)`:** that API lives in `Microsoft.EntityFrameworkCore.Relational`, which the Application project does not reference (changing its csproj is a shared-file change). The lock is taken with a no-op `ExecuteUpdateAsync` (`SET BookedCount = BookedCount`) inside the transaction: in PostgreSQL an `UPDATE` takes an exclusive row lock held until commit, which blocks concurrent bookers of the same slot exactly like `FOR UPDATE`. Verified by a mutation check (below).
- **Round gate:** round 1 booking needs `ApprovedForRound1`, round 2 needs `Round1Passed` (else `409`); reschedule/cancel need `Round1Booked` / `Round2Booked` and only within the same round.
- **Other guards:** own application only (`403`); slot must belong to the application's campaign (`400`); slot not already started (`409`); one active booking per round (`409`, also enforced by the filtered unique index, which catches a concurrent double submit); no overlapping active booking for the same applicant across campaigns (half-open intervals, `409`); full slot → `409 "Ca phỏng vấn đã hết chỗ."` (exact text the frontend shows).
- **Evaluated interviews are frozen:** reschedule/cancel return `409` once an evaluation exists for that application and round.
- **Cancel:** `Status = Cancelled`, `BookedCount - 1`, status rolls back `Round1Booked → ApprovedForRound1` / `Round2Booked → Round1Passed`; the application can book again.
- **CI:** the `Backend (.NET)` job now starts a `postgres:16-alpine` service and runs the integration tests (`CLUBPASS_TEST_POSTGRES`). Each test run creates and drops its own database via EF migrations.

## 3. Files Created / Modified
- `backend/src/ClubRecruitment.Application/Services/BookingService.cs` — implemented
- `backend/src/ClubRecruitment.API/Controllers/BookingsController.cs` — 4 endpoints
- `backend/tests/ClubRecruitment.IntegrationTests/LaneBBookingConcurrencyTests.cs` — 4 required tests + guards (real PostgreSQL)
- `.github/workflows/ci.yml` — Postgres service + integration test step (Hưng's lane)
- `docs/ai-logs/2026-12-03-an-conflict-free-booking.md` — this log

## 4. Verification Commands & Observed Results
```bash
docker compose up -d postgres            # local server on port 5433 (POSTGRES_PORT=5433)
export CLUBPASS_TEST_POSTGRES="Host=localhost;Port=5433;Username=postgres;Password=postgres"

# TDD red against the NotImplemented stub
dotnet test backend/ClubRecruitment.sln --filter LaneBBookingConcurrencyTests
# Failed! - Failed: 25, Passed: 0, Total: 25

# Green after implementation
dotnet test backend/ClubRecruitment.sln --filter LaneBBookingConcurrencyTests
# Passed! - Failed: 0, Passed: 25, Total: 25

# Mutation check: slot locking disabled -> concurrency tests catch overbooking (3 runs)
dotnet test backend/ClubRecruitment.sln --filter "FullyQualifiedName~Concurrent"
# Failed! - Failed: 3, Passed: 1, Total: 4   (x3; lock restored afterwards)

dotnet build backend/ClubRecruitment.sln -c Release
# Build succeeded. 0 Warning(s), 0 Error(s)
dotnet test backend/ClubRecruitment.sln -c Release --no-build
# UnitTests 30/30, IntegrationTests 26/26 passed
```

## 5. Human Review & Manual Corrections
- Pending review by An / the team.
