# AI Usage Log

- **Date:** 2026-12-03
- **Member:** Hưng
- **Branch / PR:** `feat/hung-t03-staff-identity` / PR #14 (stacked on P0, PR #13)
- **Task Reference:** T3 — staff accounts with ASP.NET Core Identity + `GET /api/me`
- **AI Tool & Model:** Claude Code — Claude Opus 5.5

## 1. Prompt / Intent Summary
"Làm T3 tiếp": add ASP.NET Core Identity for club staff only (no applicant accounts) and the current-user endpoint, without granting any club rights.

## 2. Key Architecture & Business Decisions
- `StaffUser : IdentityUser<Guid>` (+ `DisplayName`, `CreatedAt`, `LastLoginAt`). `AppDbContext` now derives from `IdentityUserContext<StaffUser, Guid>`: user tables only (AspNetUsers, AspNetUserLogins for the Google link in T5, AspNetUserClaims, AspNetUserTokens). No Identity roles: staff roles are per club (ClubUserPermission, T4).
- `AddIdentityCore` only (no cookies, no passwords, no UI). User name = normalized Gmail; unique index on `NormalizedEmail` (Identity's default index is not unique), so one account per Gmail.
- `StaffAccountService.SignInAsync(email, name)`: find or create the account for an email already proven by the caller, update name and `LastLoginAt`, issue the JWT. Used by the Development dev login now and by Google Sign-In in T5. Creating an account grants no rights.
- JWT `sub` is now the staff user id (email still in the `email` claim, which `ClubAccessService` uses).
- `GET /api/me` (`[Authorize]`) returns `{ id, email, name, isSystemAdmin, clubs: [] }` as in the API contract. The account is read on every call, so a deleted account is rejected at once (401 `STAFF_ACCOUNT_NOT_FOUND`). `clubs` stays empty until T4 adds ClubUserPermission (Duy fills it from active permissions).
- Migration `AddStaffAccounts`: read it; it only creates the four Identity user tables and their indexes.
- Parallel first sign-ins with the same Gmail (review note): `CreateAsync` treats Identity's `DuplicateEmail`/`DuplicateUserName` or the PostgreSQL unique violation as "someone else just created it" and reads that account. `LastLoginAt`/`DisplayName` are written with `ExecuteUpdateAsync` instead of `UserManager.UpdateAsync`, whose concurrency-stamp check made simultaneous sign-ins fail (the new test reproduced 500s before the fix).
- `/api/me` returns `id` in addition to the contract in section 5 of the plan (`email, name, isSystemAdmin, clubs`); flagged to Thiên Ý in the PR.
- For T5 (review note): `POST /api/auth/google` must check SYSTEM_ADMIN or an ACTIVE ClubUserPermission **before** calling `SignInAsync`, so an unpermitted Gmail gets no account and no JWT.

## 3. Files Created / Modified
- `backend/src/ClubPass.Api/Features/Staff/` — `StaffUser.cs`, `StaffAccountService.cs`, `MeController.cs`, `Responses.cs`
- `backend/src/ClubPass.Api/Infrastructure/Persistence/AppDbContext.cs` — Identity user context
- `backend/src/ClubPass.Api/Infrastructure/Persistence/Migrations/*_AddStaffAccounts*` + snapshot
- `backend/src/ClubPass.Api/Infrastructure/Auth/JwtTokenService.cs` — `sub` = user id
- `backend/src/ClubPass.Api/Features/Dev/DevController.cs` — signs in through `StaffAccountService`
- `backend/src/ClubPass.Api/Program.cs`, `ClubPass.Api.csproj` — `AddIdentityCore` + EF stores
- `backend/tests/ClubPass.Api.Tests/StaffAccountTests.cs` — 7 tests

## 4. Verification Commands & Observed Results
```bash
dotnet build backend/ClubPass.sln -c Release      # Build succeeded, 0 warnings
dotnet ef migrations has-pending-model-changes --project src/ClubPass.Api   # No changes since the last migration
CLUBPASS_TEST_POSTGRES="Host=localhost;Port=5433;..." dotnet test backend/ClubPass.sln -c Release   # 27 passed (20 P0 + 7 T3), run 3 times
```

## 5. Human Review & Manual Corrections
- Thiên Ý reviewed (PR #14): brought up to date with the P0 fixes, `AddStaffAccounts` generated again (snapshot not edited by hand), parallel sign-in handled, T5 rule and the extra `id` field noted above.
