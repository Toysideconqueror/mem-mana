# AI Usage Log

- **Date:** 2026-12-04
- **Member:** Hưng
- **Branch / PR:** `chore/hung-deploy-readiness` / PR (see GitHub)
- **Task Reference:** Deploy Render + Neon (preparation), follow-up of the reviews on #33 (T19 Resend)
- **AI Tool & Model:** Claude Code — Claude Opus 5.5

## 1. Prompt / Intent Summary
"Theo dõi repo và làm tiếp task": after #33–#35 landed T4–T19 on `main`, prepare the deploy lane before the team's Render/Neon/Resend accounts are available: make a wrong email configuration visible and bring the runbook up to date with the new settings.

## 2. Key Architecture & Business Decisions
- **Startup warning, not a crash:** `ResendEmailTransport.ConfigurationWarnings` returns a warning when `Email:Provider=Resend` but the API key is missing or still the `REPLACE_…` placeholder (emails would only be logged), or when `Email:FromEmail` is empty (every send would be stored as FAILED). `Program.cs` logs each one right after `Build()`. The API still starts, so a first deploy without the Resend key works; the warning makes the silent fallback visible in Render's logs (review note on #33).
- **Runbook:** Render step now lists `Google__ClientId`, `App__PublicWebUrl`, `Email__Provider`, `Email__FromEmail`, `Email__Resend__ApiKey` (link to `google-email-setup.md` for how to get them), checks the logs for the email warning, and warns to keep `Jwt__Key` stable (stored email bodies are encrypted with a key derived from it: changing it makes old FAILED emails unretryable with `EMAIL_CONTENT_UNAVAILABLE`, and signs every staff member out). Env checklist and troubleshooting (no email, `GOOGLE_NOT_CONFIGURED`, `GOOGLE_TOKEN_INVALID`) updated. Routes checked against the controllers.
- No schema change, no new configuration key.

## 3. Files Created / Modified
- `backend/src/ClubPass.Api/Infrastructure/Email/ResendEmailTransport.cs` — `ConfigurationWarnings`
- `backend/src/ClubPass.Api/Program.cs` — log the warnings at startup
- `backend/tests/ClubPass.Api.Tests/ResendEmailTransportTests.cs` — 6 cases
- `docs/deployment/deploy-runbook.md`

## 4. Verification Commands & Observed Results
```bash
dotnet build backend/ClubPass.sln --configuration Release   # 0 warnings
dotnet ef migrations has-pending-model-changes --project src/ClubPass.Api --no-build --configuration Release   # no changes
CLUBPASS_TEST_POSTGRES="Host=localhost;Port=5433;..." dotnet test backend/ClubPass.sln --configuration Release   # 312 passed
Email__Provider=Resend (no key) dotnet ClubPass.Api.dll   # "warn: Email:Provider is Resend but Email:Resend:ApiKey is missing ..." then "Now listening"
```
Not done: the actual deploy (needs the team's Neon, Render, Resend and Google accounts).

## 5. Human Review & Manual Corrections
- Pending review.
