# AI Usage Log

- **Date:** 2026-12-03
- **Member:** Hưng
- **Branch / PR:** `feat/hung-t03-staff-identity` / PR pending (stacked on P0, PR #13)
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

## 3. Files Created / Modified
- `backend/src/ClubPass.Api/Features/Staff/` — `StaffUser.cs`, `StaffAccountService.cs`, `MeController.cs`, `Responses.cs`
- `backend/src/ClubPass.Api/Infrastructure/Persistence/AppDbContext.cs` — Identity user context
- `backend/src/ClubPass.Api/Infrastructure/Persistence/Migrations/*_AddStaffAccounts*` + snapshot
- `backend/src/ClubPass.Api/Infrastructure/Auth/JwtTokenService.cs` — `sub` = user id
- `backend/src/ClubPass.Api/Features/Dev/DevController.cs` — signs in through `StaffAccountService`
- `backend/src/ClubPass.Api/Program.cs`, `ClubPass.Api.csproj` — `AddIdentityCore` + EF stores
- `backend/tests/ClubPass.Api.Tests/StaffAccountTests.cs` — 6 tests

## 4. Verification Commands & Observed Results
```bash
dotnet build backend/ClubPass.sln -c Release      # Build succeeded, 0 warnings
dotnet ef migrations has-pending-model-changes --project src/ClubPass.Api   # No changes since the last migration
CLUBPASS_TEST_POSTGRES="Host=localhost;Port=5433;..." dotnet test backend/ClubPass.sln -c Release   # 24 passed (18 P0 + 6 T3)
```

## 5. Human Review & Manual Corrections
- Pending review (Duy or Thiên Ý).
