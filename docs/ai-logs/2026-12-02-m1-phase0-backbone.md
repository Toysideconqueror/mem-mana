# AI Usage Log

- **Date:** 2026-12-02
- **Member:** M1 (Leader)
- **Branch / PR:** `chore/phase0-backbone`
- **Task Reference:** Phase 0 — Task 1 & Task 2 in `docs/superpowers/plans/2026-12-02-clubpass-4member-2round-deploy.md`
- **AI Tool & Model:** Antigravity (Gemini 4 Neon)

## 1. Prompt / Intent Summary
Designed the 4-member (< 1 day) ClubPass architecture spec and implementation plan (2 interview rounds, 4 actors: `Admin`, `ClubManager`, `Interviewer`, `Applicant`, Render/Neon/Vercel deploy), then implemented Phase 0 backbone:
- Multi-tool AI governance rules & AI log CI enforcement (`AGENTS.md`, `CLAUDE.md`, `.cursor/rules/clubpass.mdc`, `.github/copilot-instructions.md`, `.github/workflows/ci.yml`, `.githooks/pre-commit`, `.github/pull_request_template.md`, `docs/ai-logs/TEMPLATE.md`).
- Domain enums & 8 core entities, EF Core `AppDbContext` with PostgreSQL constraints & indexes, idempotent `DbSeeder` (4 demo accounts + 1 club + 1 open 2-round campaign + 2 interview slots), `Pbkdf2PasswordHasher`, `JwtTokenGenerator`, `CurrentUserService`, CORS, `/health` DB probe, and frozen DTOs + Service Interfaces for all 10 active modules across Lanes A (Duy), B (An), and C (Hưng).

## 2. Key Architecture & Business Decisions (Rulings)
- **Ruling 1 (`backend/global.json`):** Lowered pinned SDK floor from `10.0.403` to `10.0.100` with `rollForward: latestFeature` because local machine had `10.0.401` and failed SDK resolution inside `backend/`. Cost if wrong: none — any `.NET 10` SDK rolls forward safely.
- **Ruling 2 (`Pbkdf2PasswordHasher`):** Implemented `IPasswordHasher` using .NET 10 built-in `Rfc2898DeriveBytes.Pbkdf2` (SHA-256, 100k iterations, constant-time compare) instead of adding an external NuGet dependency, enabling zero-dependency offline unit tests.
- **Ruling 3 (Auto-migrate strictness in `Program.cs`):** Removed unsafe `EnsureCreatedAsync()` fallback after final review so `Database:AutoMigrate=true` runs strictly `MigrateAsync()` + `DbSeeder.SeedAsync()` (preventing `__EFMigrationsHistory` mismatch); set `Database:AutoMigrate=false` by default in `appsettings.Development.json` so `WebApplicationFactory` tests stay decoupled from live Postgres.
- **Ruling 4 (Enum JSON serialization & RFC 7519 HS256 JWT):** Added `JsonStringEnumConverter` globally in `Program.cs`, moved `Npgsql.EntityFrameworkCore.PostgreSQL` to `API.csproj` so `Infrastructure` stays provider-agnostic, implemented zero-dependency RFC 7519 HS256 signing in `JwtTokenGenerator` (eliminating `IdentityModel` 7.x/8.x split and emitting a single `"role"` claim), and enforced fail-fast `JwtOptions.ResolveKey` (`>= 32` UTF-8 bytes) outside Development.
- **Ruling 5 (CI & POSIX hooks hardening):** Added `version: 9.15.0` to `pnpm/action-setup@v4`, enforced `--diff-filter=AM` and aligned job name `ai-log-check` in `.github/workflows/ci.yml`, added `.gitattributes` enforcing `eol=lf` on `.githooks/*`, and fixed `backend/.env.example` `Jwt__Key`.

## 3. Files Created / Modified
- Governance & Plans: `AGENTS.md`, `CLAUDE.md`, `.cursor/rules/clubpass.mdc`, `.github/copilot-instructions.md`, `.github/pull_request_template.md`, `.github/workflows/ci.yml`, `.githooks/pre-commit`, `docs/ai-logs/{README,TEMPLATE}.md`, `docs/superpowers/specs/2026-12-02-clubpass-architecture-spec.md`, `docs/superpowers/plans/2026-12-02-clubpass-4member-2round-deploy.md`
- Domain: `backend/src/ClubRecruitment.Domain/Enums/DomainEnums.cs`, `Entities/{Identity/User,Clubs/Club,Recruitment/Campaign,Applications/Application,Interviews/InterviewSlot,Interviews/InterviewerAssignment,Interviews/Booking,Evaluations/Evaluation}.cs`
- Application Contracts: `Common/Interfaces/{IAppDbContext,ICurrentUserService,IJwtTokenGenerator,IPasswordHasher}.cs`, frozen `DTOs/{Auth,Clubs,AccessControl,Campaigns,Applications,InterviewSlots,InterviewerAssignments,Bookings,Evaluations,Results}/{Requests,Responses}.cs`, frozen `Interfaces/Services/I*Service.cs`, stub `Services/*Service.cs`
- Infrastructure & API: `AppDbContext.cs`, `AppDbContextFactory.cs`, `DbSeeder.cs`, `Pbkdf2PasswordHasher.cs`, `JwtTokenGenerator.cs`, `CurrentUserService.cs`, `DependencyInjection.cs`, `Program.cs`, `appsettings.json`, `appsettings.Development.json`, `global.json`, `.env.example`
- Tests: `backend/tests/ClubRecruitment.UnitTests/BackboneContractTests.cs`

## 4. Verification Commands & Observed Results
```bash
# RED phase verified first (CS0234 missing Domain/Auth types)
dotnet test backend/tests/ClubRecruitment.UnitTests/ClubRecruitment.UnitTests.csproj --no-restore --filter BackboneContractTests

# GREEN phase verified after Domain, AppDbContext, DbSeeder, Auth infra, all 10 frozen contracts & independent review fixes
dotnet test backend/tests/ClubRecruitment.UnitTests/ClubRecruitment.UnitTests.csproj --no-restore
# Observed: Passed! - Failed: 0, Passed: 11, Skipped: 0, Total: 11 (0 Warnings, 0 Errors)
```
Note: Inside the sandboxed agent terminal, NuGet HTTPS restore to `api.nuget.org` failed SSL chain validation against the local proxy cert (`NU1301 PartialChain`), so `Npgsql.EntityFrameworkCore.PostgreSQL` (`10.0.4`), `Microsoft.AspNetCore.Authentication.JwtBearer` (`10.0.14`), and `Microsoft.AspNetCore.OpenApi` (`10.0.14`) require a normal non-sandboxed `dotnet restore backend/ClubRecruitment.sln` + `dotnet ef migrations add InitialCreate` on the developer host or GitHub Actions CI.

## 5. Human Review & Manual Corrections
- Leader (M1) to run `dotnet restore backend/ClubRecruitment.sln && dotnet build backend/ClubRecruitment.sln && dotnet test backend/tests/ClubRecruitment.UnitTests/ClubRecruitment.UnitTests.csproj` in a standard terminal, optionally generate `InitialCreate` EF migration, push `chore/phase0-backbone`, and configure GitHub Branch Protection (`>= 1` approval on `main`).
