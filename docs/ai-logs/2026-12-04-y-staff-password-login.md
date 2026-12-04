# AI Usage Log

- **Date:** 2026-12-04
- **Member:** Thiên Ý
- **Branch / PR:** `feat/y-staff-password-login` / PR (see branch)
- **Task Reference:** Change to `T5` (staff sign-in) in `docs/requirements/ke-hoach-nhom-chot.md`, decided by Thiên Ý on 2026-12-04
- **AI Tool & Model:** Claude Code

## 1. Prompt / Intent Summary
"Bỏ đăng nhập bằng mail đối với nhân sự, thay vào đó tạo sẵn 5 tài khoản cho nhân sự (đủ hết các role), đăng nhập
bằng id và pass." Staff no longer sign in with Google on the web app; 5 prepared accounts with user name + password.

## 2. Key Architecture & Business Decisions
- **Accounts:** `admin` (SYSTEM_ADMIN), `quanly` (CLUB_MANAGER), `bantuyen` (RECRUITER), `phongvan1`, `phongvan2`
  (INTERVIEWER), all on "CLB Truyền thông". Emails `<name>@clubpass.local` are only identifiers for the existing
  email-keyed permission model (`ClubUserPermission`, JWT email claim); no email is ever sent to staff.
- **Not in migrations, no secret in the repo:** `StaffAccountSeeder` runs on startup only when
  `Seed:StaffAccounts=true`. Passwords from env only: `Seed__StaffPasswords__<user name>` for one account
  (recommended for `admin`, so a club staff password never gives SYSTEM_ADMIN), otherwise the shared
  `Seed__StaffPassword` (≥ 8 chars each, startup fails clearly otherwise). It only adds the demo clubs (no campaign). Idempotent: accounts created once, each role
  granted once (a role a manager revoked is not re-granted on restart); a new password env + restart rotates it.
- **`admin` is SYSTEM_ADMIN while seeding is on** (`ClubAccessService`), so `Auth__SystemAdminEmails` cannot be
  misconfigured for it.
- **`POST /api/auth/login`:** same answer (401 `INVALID_CREDENTIALS`) for unknown user and wrong password; Identity
  lockout after 5 failures for 5 minutes (423 `ACCOUNT_LOCKED`); rights re-checked exactly like Google sign-in
  (403 `ACCESS_NOT_GRANTED` / `PERMISSION_REVOKED`). The JWT and every permission check are unchanged.
- **Google:** removed from the web app (button, script, `NEXT_PUBLIC_GOOGLE_CLIENT_ID`). `POST /api/auth/google`
  stays in the API (503 when not configured) to keep T5 code and tests; can be removed later.

## 3. Files Created / Modified
- `backend/src/ClubPass.Api/Features/Staff/StaffAccountSeeder.cs` (new), `StaffUser.cs` (comment)
- `backend/src/ClubPass.Api/Features/Auth/AuthService.cs`, `AuthController.cs`, `Requests.cs` — `POST /api/auth/login`
- `backend/src/ClubPass.Api/Common/ClubAccessService.cs` — seeded admin is SYSTEM_ADMIN
- `backend/src/ClubPass.Api/Infrastructure/Persistence/DemoDataSeeder.cs` — `SeedClubsAsync` split out
- `backend/src/ClubPass.Api/Program.cs` — Identity password/lockout options, startup seeding
- `backend/tests/ClubPass.Api.Tests/PasswordSignInTests.cs` (10 tests)
- `frontend/src/app/login/page.tsx`, `providers/AuthProvider.tsx`, `lib/api/client.ts`, `lib/api/generated/*`, `.env.example`
- `render.yaml`, `docs/deployment/deploy-runbook.md`, `docs/requirements/ke-hoach-nhom-chot.md` (Mục 5 T5), `AGENTS.md`

## 4. Verification Commands & Observed Results
```bash
cd backend && dotnet build ClubPass.sln -c Release            # Build succeeded
CLUBPASS_TEST_POSTGRES='Host=localhost;Port=5432;Username=postgres;Password=postgres' dotnet test ClubPass.sln --no-build -c Release
# Passed! - Failed: 0, Passed: 341
dotnet ef migrations has-pending-model-changes --project src/ClubPass.Api --no-build --configuration Release
# No changes have been made to the model since the last migration.
cd frontend && pnpm lint && pnpm test && pnpm build             # clean · 16 passed · build OK
cd tests/e2e && pnpm exec playwright test                       # 1 passed
```
Browser check: wrong password shows "Sai tên đăng nhập hoặc mật khẩu."; `admin` and `phongvan1` reach `/staff`
with the right menus.

## 5. Human Review & Manual Corrections
- Review on the PR: one shared password let any staff member sign in as `admin` → added per-account passwords
  (`Seed__StaffPasswords__admin`); fixed a doubled `<summary>` on the login endpoint. Accepted for the demo and
  documented: public user names allow a 5-minute lockout of any account, and 423 shows the account exists.
- The test host for seeding runs in Development so the throwaway database is migrated before seeding
  (production never migrates on startup; the Neon schema is applied by hand).
- No schema change: Identity's `PasswordHash` and lockout columns already exist.
- Swagger QA by Thiên Ý required before merge (T5 is security sensitive).
