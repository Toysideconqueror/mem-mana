# AI Usage Log

- **Date:** 2026-12-03
- **Member:** Hưng
- **Branch / PR:** `feat/hung-t08-submit` / PR pending (stacked on #13, #14, #15)
- **Task Reference:** T8 API part 1 — public `POST /api/public/campaigns/{id}/applications` (staff list/detail GETs wait for T4's permission checks)
- **AI Tool & Model:** Claude Code — Claude Opus 5.5

## 1. Prompt / Intent Summary
"Watch the repo and follow the plan." After the T8 schema PR, implement the public submit API: no login, exactly the 7 fields + consent checkbox, block duplicates and out-of-window submissions, send email #1 without letting an email failure lose the application.

## 2. Key Architecture & Business Decisions
- **Validation:** all 7 fields required (`VALIDATION_ERROR` with one entry per missing field); `StudentId` letters/digits, stored trimmed and upper-case; email normalized; Vietnamese phone `0…`/`+84…` with 10–11 digits; Facebook link must be an absolute http(s) URL on facebook.com / fb.com / fb.me with a path (`INVALID_FACEBOOK_URL`); checkbox false → `CONSENT_REQUIRED`.
- **Consent record:** the sentence is built on the server from the club name ("I understand and accept the challenges and requirements of the [Club Name] recruitment process."), stored with `ConsentVersion = "2026-12-v1"` and `ConsentedAt` (UTC). The client only sends `consentAccepted`, so it cannot store a different text.
- **Campaign window:** missing or DRAFT campaign → 404 `CAMPAIGN_NOT_FOUND` (drafts are invisible to the public); CLOSED/CANCELLED, before `OpenAt` or at/after `CloseAt` → 409 `CAMPAIGN_CLOSED` with the window in `details`.
- **Duplicates:** checked before insert and, for simultaneous submissions, by the unique index (unique violation → 409 `DUPLICATE_STUDENT_ID`). Test: 6 parallel submissions with the same student ID → exactly one 201, the rest 409.
- **Email #1:** `EmailType.ApplicationReceived`, key `application:{id}:received`, sent after the application is committed; any exception is logged as a warning and the request still returns 201. The status link (`/status#t=<token>`) is added by T9.
- Response 201 `{ id, campaignId, submittedAt }` only.

## 3. Files Created / Modified
- `backend/src/ClubPass.Api/Features/Applications/` — `Requests.cs`, `Responses.cs`, `ApplicationService.cs`, `PublicApplicationsController.cs`
- `backend/src/ClubPass.Api/Program.cs` — register `ApplicationService`
- `backend/tests/ClubPass.Api.Tests/SubmitApplicationTests.cs` — 15 cases

## 4. Verification Commands & Observed Results
```bash
CLUBPASS_TEST_POSTGRES="Host=localhost;Port=5433;..." dotnet test backend/ClubPass.sln -c Release   # 43 passed
```

## 5. Human Review & Manual Corrections
- Pending review.
