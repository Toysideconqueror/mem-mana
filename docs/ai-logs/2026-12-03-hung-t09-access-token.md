# AI Usage Log

- **Date:** 2026-12-03
- **Member:** Hưng
- **Branch / PR:** `feat/hung-t09-access-token` / PR pending (stacked on #13–#16)
- **Task Reference:** T9 — applicant status lookup by secure token (`GET /api/public/my-application`, header `X-Access-Token`)
- **AI Tool & Model:** Claude Code — Claude Opus 5.5

## 1. Prompt / Intent Summary
"Watch the repo and follow the plan." T9 depends only on T8: create a random token at submission, store only its hash, email the link `/status#t=<token>`, and let the applicant read only their own allowed data with it.

## 2. Key Architecture & Business Decisions
- **Token:** 32 bytes from `RandomNumberGenerator`, base64url (43 chars). Only `SHA256(token)` is stored (`ApplicationAccessTokens.TokenHash`, unique) with `ExpiresAt` = submission + `App:AccessTokenDays` (default 180, long enough for both rounds). Created in the same `SaveChanges` as the application.
- **Link:** `{App:PublicWebUrl}/status#t=<token>` in email #1. The fragment is never sent to any server; the web app sends the token back only in the `X-Access-Token` header. A token in the query string is ignored (test). Student ID or application id are never accepted as credentials (test).
- **Never logged:** no code logs headers or URLs; `LoggingEmailSender` logs no body. For local testing only, `Email:DevOutputDirectory` (Development settings) saves each email as an .html file on the developer's machine (gitignored); tests turn it off.
- **Response:** `{ applicationId, fullName, studentId, campaignId, campaignTitle, clubName, submittedAt, status }` — the applicant's own submission and a public status (`SUBMITTED` for now; T10/T11/T14/T18 add published results and bookings). No scores, notes, unpublished decisions or other applicants. Invalid, missing or expired token → 401 `ACCESS_TOKEN_INVALID`.
- `ApplicationService.ResolveAccessTokenAsync` is reused by T14/T15 (booking with the same token).
- Config: `App__PublicWebUrl` added to `render.yaml` (`sync: false`) and the runbook.
- Migration `AddApplicationAccessTokens`: read it; only that table, a unique index on the hash and an index on `ApplicationId`.

## 3. Files Created / Modified
- `backend/src/ClubPass.Api/Features/Applications/ApplicationAccessToken.cs` — entity, configuration, generate/hash
- `backend/src/ClubPass.Api/Features/Applications/ApplicationService.cs` — token at submit, email link, lookup
- `backend/src/ClubPass.Api/Features/Applications/MyApplicationController.cs`, `Responses.cs`
- `backend/src/ClubPass.Api/Infrastructure/Email/EmailSender.cs` — optional local .html copies in Development
- `backend/src/ClubPass.Api/Infrastructure/Persistence/AppDbContext.cs`, migration `AddApplicationAccessTokens` + snapshot
- `backend/src/ClubPass.Api/appsettings*.json`, `.gitignore`, `render.yaml`, `docs/deployment/deploy-runbook.md`
- `backend/tests/ClubPass.Api.Tests/MyApplicationTests.cs` (5 tests), `TestEmailSenders.cs`, `ApiFactory.cs`, `SubmitApplicationTests.cs`

## 4. Verification Commands & Observed Results
```bash
dotnet ef migrations has-pending-model-changes --project src/ClubPass.Api   # No changes since the last migration
CLUBPASS_TEST_POSTGRES="Host=localhost;Port=5433;..." dotnet test backend/ClubPass.sln -c Release   # 48 passed
```

## 5. Human Review & Manual Corrections
- Pending review.
