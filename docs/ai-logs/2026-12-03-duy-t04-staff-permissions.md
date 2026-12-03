# AI Usage Log

- **Date:** 2026-12-03
- **Member:** Duy
- **Branch / PR:** `feat/duy-t04-staff-permissions` / PR (stacked on the schema PR `feat/duy-t04-schema`)
- **Task Reference:** T4: grant/revoke club staff permissions. Routes from section 5 of the team assignment:
  `POST /api/admin/clubs/{clubId}/managers`, `GET|POST /api/clubs/{clubId}/staff`, `POST /api/staff-permissions/{id}/revoke`.
- **AI Tool & Model:** Claude Code — Claude Opus 5.5 (lead, code, tests, review); Gemini via `agy` (the `.http` file)

## 1. Prompt / Intent Summary
"Port T4 sang ClubPass.Api đi": rebuild the T4 API on the new single-project backend, on top of the `ClubUserPermission` schema PR, so SYSTEM_ADMIN grants CLUB_MANAGER and a CLUB_MANAGER grants/revokes RECRUITER and INTERVIEWER in their own club, with revocation effective on the next request.

## 2. Key Architecture & Business Decisions
- **One access check, read from the database every request.** `ClubAccessService.HasClubRoleAsync / RequireClubRoleAsync(clubId, roles)`: SYSTEM_ADMIN (configuration) passes; otherwise an ACTIVE grant for the JWT email in that club. No role or club claim in the JWT, no caching, so a revoked manager gets `403 CLUB_PERMISSION_REQUIRED` on the very next request with the same token (tested). T6/T10–T13/T19/T21 reuse this.
- **Who may do what:** grant CLUB_MANAGER and revoke a CLUB_MANAGER: SYSTEM_ADMIN only (`403 SYSTEM_ADMIN_REQUIRED`, also for a manager of another club). Grant/list/revoke RECRUITER and INTERVIEWER: SYSTEM_ADMIN or CLUB_MANAGER of that club. RECRUITER/INTERVIEWER cannot list, grant or revoke.
- **Order of checks:** permission first, then the club. A non-admin asking about an unknown club gets 403, not 404, so club ids cannot be probed; SYSTEM_ADMIN gets `404 CLUB_NOT_FOUND`.
- **Email:** trimmed, must be printable ASCII with exactly one `@` and ≤ 320 characters, checked *before* lowercasing (a Kelvin sign `K` would lowercase to ASCII `k` and grant someone else), then `EmailAddress.Normalize`, the same form as the JWT email claim. Invalid → `400 VALIDATION_ERROR` with `details.email`.
- **Role in `/staff`:** bound as a string and accepted only as exactly `RECRUITER` or `INTERVIEWER` (the global enum converter would also accept numbers or other spellings). `CLUB_MANAGER` there → `400 VALIDATION_ERROR` with `details.role`.
- **Duplicates:** the partial unique index `UX_ClubUserPermissions_ActiveGrant` is the only duplicate check (no read-then-insert), so a duplicate, including parallel ones, is `409 PERMISSION_ALREADY_GRANTED`. After a revoke the same role can be granted again (new row, history kept).
- **Revoke:** conditional `UPDATE ... WHERE Status = 'ACTIVE'` records `RevokedBy`/`RevokedAt` once; revoking again is `204` and changes nothing. Unknown id: `404 PERMISSION_NOT_FOUND`.
- **List:** whole club history, `?status=ACTIVE|REVOKED` filter, ACTIVE first then newest. Not paginated: a club has tens of staff, not thousands (deviation from my earlier draft design; easy to add if the FE needs it).
- **`GET /api/me` clubs (Hưng's file, filled as agreed in the T3 log):** the caller's ACTIVE grants grouped by club, `{ clubId, name, roles }`, roles in `CLUB_MANAGER, RECRUITER, INTERVIEWER` order, clubs by name.
- **For T5 (Hưng):** before `SignInAsync`, allow only SYSTEM_ADMIN or an email with at least one ACTIVE `ClubUserPermission` (`db.ClubUserPermissions.AnyAsync(p => p.Email == email && p.Status == PermissionStatus.Active)`).
- **Known limit:** a manager revoked at the exact moment their own revoke request is running can still finish that one request (check, then update). The next request is refused.

## 3. Files Created / Modified
- `backend/src/ClubPass.Api/Features/StaffPermissions/` — `StaffPermissionsController.cs`, `StaffPermissionService.cs`, `Requests.cs`, `Responses.cs`
- `backend/src/ClubPass.Api/Common/ClubAccessService.cs` — `HasClubRoleAsync`, `RequireClubRoleAsync`, `CLUB_PERMISSION_REQUIRED`
- `backend/src/ClubPass.Api/Features/Staff/StaffAccountService.cs` — `/api/me` clubs from ACTIVE grants
- `backend/src/ClubPass.Api/Program.cs` — registers `StaffPermissionService`
- `backend/tests/ClubPass.Api.Tests/StaffPermissionApiTests.cs` — 36 tests through the real API and PostgreSQL
- `backend/http/t04-staff-permissions.http` — manual REST Client story for Swagger/QA (written by agy, reviewed and corrected by Claude)

## 4. Verification Commands & Observed Results
```bash
# PostgreSQL 16 in a dedicated local container; each test class creates and drops its own database. Not Neon.
dotnet test backend/ClubPass.sln --filter StaffPermissionApiTests   # RED first: 36 failed (routes did not exist)
dotnet test backend/ClubPass.sln --filter StaffPermissionApiTests   # GREEN: 36 passed
dotnet build backend/ClubPass.sln -c Release                        # Build succeeded, 0 warnings
dotnet ef migrations has-pending-model-changes --project src/ClubPass.Api   # No changes (no migration in this PR)
dotnet test backend/ClubPass.sln -c Release                         # 107 passed (48 on main incl. T8/T9 + 23 schema + 36 API), run twice
git diff --check                                                    # clean
```
Mutation checks (code broken on purpose, then restored), each caught by the tests:
- access check ignores `Status` → `RevokedManager_IsBlockedOnTheNextRequest_WithTheSameToken` fails
- ASCII check removed → 4 `Grant_InvalidEmail_IsAValidationError` cases fail
- manager allowed to revoke a manager → `Revoke_ManagerPermission_NeedsSystemAdmin` fails
- unique-violation catch removed → both duplicate tests fail. The first version also had a read-then-insert pre-check, and with it this mutation *survived* (the parallel test never actually raced). The pre-check was removed so the index is the single path.

## 5. Human Review & Manual Corrections
- Removed the duplicate pre-check after the mutation above showed the catch path was untested.
- `.http` from agy: checked every route, status and code against the tests; added the note that it needs a fresh database (step 10 re-grants, so a second run gets 409 at step 4.1).
- Codex second review unavailable (usage limit until 2026-12-04 02:25). Per the team rules, Hưng reviews the logic and Thiên Ý runs it on Swagger (T4 is security-sensitive).
