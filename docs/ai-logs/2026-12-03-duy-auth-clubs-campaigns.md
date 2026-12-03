# AI Usage Log

- **Date:** 2026-12-03
- **Member:** Duy (M2)
- **Branch / PR:** `feat/duy-auth-clubs-campaigns` / PR pending
- **Task Reference:** Task 3 in `docs/superpowers/plans/2026-12-02-clubpass-4member-2round-deploy.md`
  (detailed in `docs/superpowers/plans/2026-12-03-lane-a-auth-clubs-campaigns.md`)
- **AI Tool & Model:** Claude Code — Claude Opus 5.5 (design, plan, Tasks 2–4, review fixes); Codex CLI —
  gpt-6.1-sol (Task 1 Auth, reviewed by Claude); fresh Claude Opus reviewer subagent (whole-branch review).

## 1. Prompt / Intent Summary
Brainstormed and implemented BE Lane A: Auth (register/login/me), Clubs (CRUD + slug), AccessControl
(admin role assignment) and Campaigns (CRUD + status) so the merged frontend and Lanes B/C can use them.
Design: `docs/superpowers/specs/2026-12-03-lane-a-auth-clubs-campaigns-design.md`. Test-first throughout.

## 2. Key Architecture & Business Decisions
- **Draft visibility (decided by Duy):** anonymous/Applicant/Interviewer see only `Open` + `Closed`; ClubManager
  also sees own-club `Draft`; Admin sees all. A hidden Draft on `GET /api/campaigns/{id}` returns `404`, not 403.
- **Strict status transitions (decided by Duy):** `Draft→Open`, `Open→Closed`, `Closed→Open` (only before the
  deadline); never back to `Draft`; same status is a no-op.
- **Auth:** email trimmed + lowercased; duplicate → `409` (also on unique-index race); wrong email or password
  → identical `401 "Invalid email or password."`; password ≥ 8 chars; uses backbone `IPasswordHasher`.
- **Clubs:** slug auto-generated from name with Vietnamese diacritics stripped (`CLB Âm Nhạc` → `clb-am-nhac`);
  duplicate name/slug → `409`; `PUT` with null slug keeps the old slug. Added `GET /api/clubs/{id}` (FE uses it).
- **AccessControl:** `ClubManager`/`Interviewer` require an existing `ClubId`; `Admin`/`Applicant` clear it;
  an Admin cannot demote themselves (`400`).
- **Campaigns:** ClubManager's `ClubId` forced to their own (null → `403`); cross-club write → `403`;
  inactive club → `400`; deadline must be future on create, and on update only when it changes
  (minute granularity, because the FE edits via `datetime-local`). Incoming deadlines normalized to UTC kind.
- **Field lengths** validated against the EF column limits → `400` (Postgres would otherwise raise 500/409).
- **Known limitation (for M1):** role/club come from JWT claims, so a role change applies after re-login
  (token lifetime 480 min). Proper fix belongs in backbone token validation, not in one lane.

## 3. Files Created / Modified
- `backend/src/ClubRecruitment.Application/Services/AuthService.cs` — register/login/me
- `backend/src/ClubRecruitment.Application/Services/ClubService.cs` — list/get/create/update + slug
- `backend/src/ClubRecruitment.Application/Services/AccessControlService.cs` — list users, assign role
- `backend/src/ClubRecruitment.Application/Services/CampaignService.cs` — visibility, CRUD, status transitions
- `backend/src/ClubRecruitment.API/Controllers/{Auth,Clubs,AccessControl,Campaigns}Controller.cs` — 14 endpoints
- `backend/tests/ClubRecruitment.UnitTests/LaneAAuthAndCampaignTests.cs` — 4 required + 52 extra tests (SQLite)
- `docs/superpowers/specs/2026-12-03-lane-a-auth-clubs-campaigns-design.md`, `docs/superpowers/plans/2026-12-03-lane-a-auth-clubs-campaigns.md`
- `docs/ai-logs/2026-12-03-duy-auth-clubs-campaigns.md` — this log

## 4. Verification Commands & Observed Results
```bash
dotnet test backend/ClubRecruitment.sln
# UnitTests: Passed 86, Failed 0 (56 Lane A); IntegrationTests: Passed 1, Failed 0
dotnet build backend/ClubRecruitment.sln -c Release
# 0 Warning(s), 0 Error(s)
# HTTP smoke on local PostgreSQL 16 (temporary DB, dropped afterwards):
# register 200 / dup 409; login wrong 401; me 200 / no token 401; GET /api/campaigns with garbage token 200;
# admin create club "CLB Âm Nhạc Đỉnh Smoke 2" 201 slug clb-am-nhac-dinh-smoke-2; dup slug 409;
# applicant create club 403; create campaign 201 Draft; Draft as anon 404; Draft->Open 200; Open->Draft 400;
# title 300 chars 400; phone 40 chars 400; manager edits other club's campaign 403;
# access-control users admin 200 / applicant 403
```
(Note: `--artifacts-path` was used locally because a running API process locked `bin/`.)

## 5. Human Review & Manual Corrections
- Duy chose Draft visibility (A), strict transitions, and approved the design and plan before coding.
- Claude reviewed Codex's Task 1 diff, re-ran its tests red/green, and added a null-password login test.
- A fresh reviewer found 3 Important issues: two were fixed test-first (minute-precision deadline, field
  lengths, both confirmed on real Postgres); the stale-JWT-role issue is documented for M1.
- Deferred minors: login timing difference for unknown emails; case-sensitive club name uniqueness;
  blank slug on update → 400; Draft→Open allowed for an inactive club's campaign.
