# AI Usage Log

- **Date:** 2026-12-04
- **Member:** Duy
- **Branch / PR:** `refactor/duy-clean-architecture` (local only, not pushed — needs team agreement first)
- **Task Reference:** Cross-cutting architecture change (no SRS task); keeps every feature of T0–T21 unchanged
- **AI Tool & Model:** Claude Code — Claude Opus 5.5

## 1. Prompt / Intent Summary
Convert the single-project backend `backend/src/ClubPass.Api/` (as merged in PR #33 and later #34–#37) into
Clean Architecture `ClubRecruitment.{Domain,Application,Infrastructure,API}` without changing any behaviour,
API route, database schema or migration id, and update the team rule files to describe the new layout.

## 2. Key Architecture & Business Decisions
- Dependency rule: API → Application ← Infrastructure, all → Domain. Domain: entities + enums only (references
  `Microsoft.Extensions.Identity.Stores` only for `StaffUser : IdentityUser<Guid>`). Application: services, DTOs and
  interfaces; no Npgsql, no ASP.NET Core web packages.
- Application interfaces implemented by Infrastructure: `IAppDbContext`, `IDatabaseErrors` (unique-violation check
  that used `PostgresException`), `IJwtTokenService`, `IGoogleTokenVerifier`, `IEmailTransport`,
  `IEmailContentProtector`; API implements `ICurrentUser` (`HttpCurrentUser`).
- `EF.Functions.ILike` (Npgsql-only) for the staff application search moved behind
  `IAppDbContext.WhereMatches`, implemented in `AppDbContext` with the same ILIKE pattern — same results as before.
- `StatusCodes.*` constants replaced by the same integer codes (401/503) in Application.
- EF configurations moved to `Infrastructure/Persistence/Configurations/<Entity>Configuration.cs`; still picked up by
  `ApplyConfigurationsFromAssembly`. Migration ids unchanged (only the C# namespace of the migration classes
  changed), so `__EFMigrationsHistory` on Neon stays valid; `has-pending-model-changes` reports no change.
- Entity `Application` clashes with namespace `ClubRecruitment.Application`: outside Domain it is used through the
  alias `ApplicationEntity`.
- Dev email folder moves with the API project: `backend/src/ClubRecruitment.API/dev-emails/` (gitignore + E2E path).

## 3. Files Created / Modified
- `backend/ClubRecruitment.sln` (replaces `ClubPass.sln`), 4 `src/ClubRecruitment.*/*.csproj`, tests renamed to
  `backend/tests/ClubRecruitment.IntegrationTests/` — every file moved with `git mv` (history kept).
- `backend/src/ClubRecruitment.Application/DependencyInjection.cs`, `backend/src/ClubRecruitment.Infrastructure/DependencyInjection.cs`,
  `Application/Common/Interfaces/*`, `API/Program.cs` (uses `AddApplication()` + `AddInfrastructure()`).
- `backend/Dockerfile`, `.github/workflows/ci.yml`, `.gitignore`, `tests/e2e/tests/two-round-flow.spec.ts`,
  `backend/README.md`, `docs/deployment/deploy-runbook.md` — new paths/commands.
- `AGENTS.md`, `CLAUDE.md`, `.github/copilot-instructions.md`, `.cursor/rules/clubpass.mdc`,
  `.github/pull_request_template.md`, `docs/requirements/ke-hoach-nhom-chot.md` — architecture section.

## 4. Verification Commands & Observed Results
```bash
dotnet build backend/ClubRecruitment.sln --no-restore            # 0 Warning(s), 0 Error(s)
dotnet ef migrations has-pending-model-changes --project src/ClubRecruitment.Infrastructure \
  --startup-project src/ClubRecruitment.API --no-build           # No changes have been made to the model
dotnet test backend/ClubRecruitment.sln --no-build               # Passed 312/312 (local PostgreSQL 16 container,
                                                                 # throwaway databases; no Neon/shared DB)
docker build -q -t clubrecruitment-api-check backend             # image built, then removed
git diff --check                                                 # clean
```

## 5. Human Review & Manual Corrections
- Fixed script side effects: block-scoped `namespace X;` in migrations, missing DI usings in `Program.cs`,
  a qualified `Assignments.AssignmentStatus` reference.
- No test was changed except namespaces/usings; no assertion removed.
- This reverses the decision of PR #33 and the rule "single project" in AGENTS.md: the branch must be agreed by
  Hưng and Thiên Ý before any PR; all open feature branches will need a rebase (paths changed).
