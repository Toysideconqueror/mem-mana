# AI Usage Log

- **Date:** 2026-12-03
- **Member:** Hưng
- **Branch / PR:** `feat/hung-t08-schema` / PR pending (stacked on #13 P0 and #14 T3)
- **Task Reference:** T8 schema PR — `Application` entity + migration `AddApplications` (the submit API comes in the next PR)
- **AI Tool & Model:** Claude Code — Claude Opus 5.5

## 1. Prompt / Intent Summary
"Watch the repo and follow the plan." Per the plan's schema-first rule, the `Application` table is opened as its own small PR (deadline H5.5) so Duy's T10 (RoundResult) can reference it without waiting for the submit API.

## 2. Key Architecture & Business Decisions
- Exactly the 7 SRS fields: `FullName`, `StudentId`, `Major`, `Semester`, `Email`, `PhoneNumber`, `FacebookUrl`; plus the consent record `ConsentVersion`, `ConsentText`, `ConsentedAt` (UTC) and `SubmittedAt`. No date of birth, gender, photo, password, faculty or class.
- No status column: round decisions live in `RoundResult` (T10), invitations and bookings in their own tables; the applicant-visible status is derived from them (T9).
- Unique index (`CampaignId`, `StudentId`): one application per student per campaign, enforced by the database as well as by the service (`DUPLICATE_STUDENT_ID` in the API PR). The service stores `StudentId` trimmed/upper-case and `Email` normalized.
- `Semester` is text (max 20) because the plan does not fix a format ("5", "Kỳ 5", "SU26"...).
- FK to `RecruitmentCampaigns` is `Restrict`: applications are never hard-deleted.
- Migration `AddApplications`: read it; only the `Applications` table and its two indexes.

## 3. Files Created / Modified
- `backend/src/ClubPass.Api/Features/Applications/Application.cs` — entity + configuration
- `backend/src/ClubPass.Api/Infrastructure/Persistence/AppDbContext.cs` — `DbSet<Application>`
- `backend/src/ClubPass.Api/Infrastructure/Persistence/Migrations/*_AddApplications*` + snapshot
- `backend/tests/ClubPass.Api.Tests/ApplicationSchemaTests.cs`

## 4. Verification Commands & Observed Results
```bash
dotnet ef migrations has-pending-model-changes --project src/ClubPass.Api   # No changes since the last migration
CLUBPASS_TEST_POSTGRES="Host=localhost;Port=5433;..." dotnet test backend/ClubPass.sln -c Release   # 28 passed
```

## 5. Human Review & Manual Corrections
- Pending review.
