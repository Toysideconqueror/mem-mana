# AI Usage Log

- **Date:** 2026-12-03 (updated 2026-12-04)
- **Member:** Hưng
- **Branch / PR:** `feat/hung-t05-google-signin` / PR #18
- **Task Reference:** T5 — staff Google Sign-In (`POST /api/auth/google {idToken}`), with club permissions from T4 (#20, #23)
- **AI Tool & Model:** Claude Code — Claude Opus 5.5

## 1. Prompt / Intent Summary
"Làm T5 trước": build Google Sign-In for staff before T4 lands. Verify the Google ID token on the backend, refuse Gmail addresses without rights, and only then create the staff account and issue the JWT.

## 2. Key Architecture & Business Decisions
- **Verification:** `GoogleTokenVerifier` uses `Google.Apis.Auth` (`GoogleJsonWebSignature.ValidateAsync`) with `Audience = Google:ClientId`: signature against Google's keys, issuer, expiry and audience. Only openid/email/profile claims are used; no Google secret or Gmail scope is needed. Invalid token → 401 `GOOGLE_TOKEN_INVALID`; unverified email → 401 `GOOGLE_EMAIL_NOT_VERIFIED`; missing `Google__ClientId` → 503 `GOOGLE_NOT_CONFIGURED` (the API does not pretend Google works). The token is never logged.
- **Order (review note on PR #14):** verify → `ClubAccessService.GetStaffAccessAsync(email)` → only then `StaffAccountService.SignInWithGoogleAsync`. A Gmail without rights gets 403 `ACCESS_NOT_GRANTED`, no account and no JWT (test).
- **Account link:** first Google sign-in links the Google subject id in AspNetUserLogins. Afterwards a different Google account for the same email, or the same Google account under a different email, is refused with 403 `GOOGLE_ACCOUNT_MISMATCH`. A parallel first sign-in that already linked the login is tolerated.
- **Club permissions (after T4):** `ClubAccessService.GetStaffAccessAsync(email)` reads the database on every sign-in: SYSTEM_ADMIN or at least one ACTIVE `ClubUserPermission` (any club) → allowed; only REVOKED rows → 403 `PERMISSION_REVOKED` (a separate code so the web can say "your access was revoked"); no row → 403 `ACCESS_NOT_GRANTED`. Grants are stored with the same normalized email as the Google email. Revocation also applies on the next request to club APIs, because every club check reads ACTIVE rows (Duy's `RequireClubRoleAsync`); an already issued 60-minute JWT keeps working only for `/api/me`, whose `clubs` list then becomes empty.
- **Merging T4:** merged `main` (#19, #20) and Duy's `feat/duy-t12-slots` (#21–#25, single project, without #26). Conflicts: `render.yaml` and `backend/.env.example` (kept `main`, but `Google__ClientId` left empty so a copied file gives 503 `GOOGLE_NOT_CONFIGURED`, not a confusing `GOOGLE_TOKEN_INVALID`), `Program.cs` (both registrations), `StaffAccountService.GetMeAsync(StaffUser)` (uses Duy's `clubs` query).
- **Response:** `{ accessToken, expiresAt, me }` where `me` has the shape of `GET /api/me`.
- `IGoogleTokenVerifier` exists so tests can stand in for Google; the real verifier is also tested against malformed and unsigned tokens.
- Config: `Google__ClientId` added to `render.yaml` (`sync: false`), runbook and `.env.example`. No migration.

## 3. Files Created / Modified
- `backend/src/ClubPass.Api/Infrastructure/Google/GoogleTokenVerifier.cs`
- `backend/src/ClubPass.Api/Features/Auth/` — `AuthController.cs`, `AuthService.cs`, `Requests.cs`, `Responses.cs`
- `backend/src/ClubPass.Api/Features/Staff/StaffAccountService.cs` — `SignInWithGoogleAsync`, `GetMeAsync(user)`
- `backend/src/ClubPass.Api/Common/ClubAccessService.cs` — `GetStaffAccessAsync` (+ `StaffAccess` enum)
- `backend/src/ClubPass.Api/Program.cs`, `appsettings.json`, `ClubPass.Api.csproj` (Google.Apis.Auth 1.78.0)
- `render.yaml`, `docs/deployment/deploy-runbook.md`, `backend/.env.example`
- `backend/tests/ClubPass.Api.Tests/GoogleSignInTests.cs` (12 tests: + club staff with an ACTIVE permission signs in and `/api/me` lists the club; revoked permission → `PERMISSION_REVOKED` at the next sign-in), `ApiFactory.cs`

## 4. Verification Commands & Observed Results
```bash
dotnet build backend/ClubPass.sln --configuration Release   # 0 warnings
dotnet ef migrations has-pending-model-changes --project src/ClubPass.Api --no-build --configuration Release   # no changes
CLUBPASS_TEST_POSTGRES="Host=localhost;Port=5433;..." dotnet test backend/ClubPass.sln --configuration Release   # 205 passed (with T4/T10–T12 merged), run 2 times
```
Not verified: sign-in with a real Google account (needs the team's OAuth client id from Thiên Ý).

## 5. Human Review & Manual Corrections
- PR #18 was closed at the user's request before T4 landed ("đừng đẩy lên"); reopened once T4 API is on `main`.
