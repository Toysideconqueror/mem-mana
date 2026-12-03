# AI Usage Log

- **Date:** 2026-12-04
- **Member:** Duy
- **Branch / PR:** `feat/duy-t06-t07-campaigns` / PR, stacked on `feat/duy-t13-assignments`
- **Task Reference:** T6 campaign API (draft, edit, publish, close, cancel) and T7 public campaigns. The schema
  (`AddRecruitmentCampaigns`) was created in P0, so this is an API-only PR: no migration.
- **AI Tool & Model:** Claude Code — Claude Opus 5.5 (Codex was given the spec but hit its usage limit; Claude implemented)

## 1. Prompt / Intent Summary
"tiếp phase đi": next Duy phase after T13.

## 2. Key Architecture & Business Decisions
- Staff routes (SRS §5): `GET/POST /api/clubs/{clubId}/campaigns` (`?status=`), `GET/PUT /api/campaigns/{id}`,
  `POST /api/campaigns/{id}/publish|close|cancel`. CLUB_MANAGER (or SYSTEM_ADMIN) writes; RECRUITER reads.
- Create: club 404 `CLUB_NOT_FOUND`, inactive club 409 `CLUB_INACTIVE`; DRAFT with the two rounds
  (SCREENING/1, INTERVIEW/2) in the same `SaveChanges`. Validation: title 1–200 (trimmed), description ≤ 4000,
  `openAt < closeAt`, `closeAt` in the future → `400 VALIDATION_ERROR` with per-field details.
- Edit: DRAFT changes everything; PUBLISHED/CLOSED only title/description (different times → 409
  `CAMPAIGN_SCHEDULE_LOCKED`, as applicants already rely on them); CANCELLED → 409 `CAMPAIGN_CANCELLED`.
- Transitions DRAFT→PUBLISHED (409 `CAMPAIGN_ENDED` if `closeAt` passed), PUBLISHED→CLOSED, any→CANCELLED
  (idempotent 204). Wrong state → 409 `CAMPAIGN_INVALID_TRANSITION`. Each is an `ExecuteUpdate ... WHERE Status = expected`,
  so parallel calls have exactly one winner. No audit columns added (YAGNI, `UpdatedAt` is set).
- Public (anonymous): only PUBLISHED/CLOSED campaigns of active clubs, else 404 `CAMPAIGN_NOT_FOUND`; response has club
  name/slug, times, rounds and `isAcceptingApplications`, but no `createdBy`, counts or timestamps.
- `isAcceptingApplications` = PUBLISHED and `openAt <= now < closeAt`, matching the existing application submit check.

## 3. Files Created / Modified
- `backend/src/ClubRecruitment.Application/Services/CampaignService.cs`, `DTOs/Campaigns/{Requests,Responses}.cs`,
  `DependencyInjection.cs`
- `backend/src/ClubRecruitment.API/Controllers/{Campaigns,PublicCampaigns}Controller.cs`
- `backend/tests/ClubRecruitment.IntegrationTests/CampaignApiTests.cs` — 18 tests
- `backend/http/t06-t07-campaigns.http`

## 4. Verification Commands & Observed Results
```bash
# PostgreSQL 16 in a dedicated local container, throwaway database per test class. Not Neon.
dotnet test backend/ClubRecruitment.sln --filter CampaignApiTests   # RED: 18 failed (no routes); GREEN: 18 passed
dotnet build backend/ClubRecruitment.sln -c Release                 # 0 warnings
dotnet test backend/ClubRecruitment.sln -c Release                  # 240 passed
dotnet ef migrations has-pending-model-changes ...                  # No changes
git diff --check                                                    # clean
```
Mutations (each reverted), all caught: non-conditional transition (2 tests), public ignoring inactive clubs, no schedule
lock, public showing cancelled, publish after the close time.

## 5. Human Review & Manual Corrections
- Tests written first from the SRS contract, then the implementation; codes reuse existing constants
  (`CAMPAIGN_NOT_FOUND`, `CLUB_NOT_FOUND`, `CAMPAIGN_CANCELLED`).
- `.http` not run against a live server; the integration tests cover the same contract.
