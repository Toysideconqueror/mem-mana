# AI Usage Log

- **Date:** 2026-12-03
- **Member:** Hưng
- **Branch / PR:** `feat/hung-t05-google-signin` / PR pending
- **Task Reference:** T5 — staff Google Sign-In (`POST /api/auth/google {idToken}`); club-permission part completes when T4 merges
- **AI Tool & Model:** Claude Code — Claude Opus 5.5

## 1. Prompt / Intent Summary
"Làm T5 trước": build Google Sign-In for staff before T4 lands. Verify the Google ID token on the backend, refuse Gmail addresses without rights, and only then create the staff account and issue the JWT.

## 2. Key Architecture & Business Decisions
- **Verification:** `GoogleTokenVerifier` uses `Google.Apis.Auth` (`GoogleJsonWebSignature.ValidateAsync`) with `Audience = Google:ClientId`: signature against Google's keys, issuer, expiry and audience. Only openid/email/profile claims are used; no Google secret or Gmail scope is needed. Invalid token → 401 `GOOGLE_TOKEN_INVALID`; unverified email → 401 `GOOGLE_EMAIL_NOT_VERIFIED`; missing `Google__ClientId` → 503 `GOOGLE_NOT_CONFIGURED` (the API does not pretend Google works). The token is never logged.
- **Order (review note on PR #14):** verify → `ClubAccessService.HasStaffAccessAsync(email)` → only then `StaffAccountService.SignInWithGoogleAsync`. A Gmail without rights gets 403 `ACCESS_NOT_GRANTED`, no account and no JWT (test). `HasStaffAccessAsync` is SYSTEM_ADMIN only for now; **T4 extends it** with "has an ACTIVE ClubUserPermission" (and revoked → `PERMISSION_REVOKED`).
- **Account link:** first Google sign-in links the Google subject id in AspNetUserLogins. Afterwards a different Google account for the same email, or the same Google account under a different email, is refused with 403 `GOOGLE_ACCOUNT_MISMATCH`. A parallel first sign-in that already linked the login is tolerated.
- **Response:** `{ accessToken, expiresAt, me }` where `me` has the shape of `GET /api/me`.
- `IGoogleTokenVerifier` exists so tests can stand in for Google; the real verifier is also tested against malformed and unsigned tokens.
- Config: `Google__ClientId` added to `render.yaml` (`sync: false`), runbook and `.env.example`. No migration.

## 3. Files Created / Modified
- `backend/src/ClubPass.Api/Infrastructure/Google/GoogleTokenVerifier.cs`
- `backend/src/ClubPass.Api/Features/Auth/` — `AuthController.cs`, `AuthService.cs`, `Requests.cs`, `Responses.cs`
- `backend/src/ClubPass.Api/Features/Staff/StaffAccountService.cs` — `SignInWithGoogleAsync`, `GetMeAsync(user)`
- `backend/src/ClubPass.Api/Common/ClubAccessService.cs` — `HasStaffAccessAsync`
- `backend/src/ClubPass.Api/Program.cs`, `appsettings.json`, `ClubPass.Api.csproj` (Google.Apis.Auth 1.78.0)
- `render.yaml`, `docs/deployment/deploy-runbook.md`, `backend/.env.example`
- `backend/tests/ClubPass.Api.Tests/GoogleSignInTests.cs` (10 tests), `ApiFactory.cs`

## 4. Verification Commands & Observed Results
```bash
CLUBPASS_TEST_POSTGRES="Host=localhost;Port=5433;..." dotnet test backend/ClubPass.sln -c Release   # 58 passed
```
Not verified: sign-in with a real Google account (needs the team's OAuth client id from Thiên Ý).

## 5. Human Review & Manual Corrections
- Pending review.
