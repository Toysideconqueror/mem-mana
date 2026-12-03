# AI Usage Log

- **Date:** 2026-12-04
- **Member:** Duy
- **Branch / PR:** `chore/duy-clean-architecture` / PR, stacked on `feat/duy-t10-t11-screening` (merge last)
- **Task Reference:** Backend structure: move `ClubPass.Api` into Clean Architecture `ClubRecruitment.{API,Application,Domain,Infrastructure}` (no behavior change).
- **AI Tool & Model:** Claude Code — Claude Opus 5.5 (restructure, review, docs). agy was asked for the docs but hit its quota; Claude wrote them.

## 1. Prompt / Intent Summary
"Tôi muốn giữ lại cấu trúc này Clean hãy fix lại hết cho tôi": keep the 4-layer `ClubRecruitment.*` structure and move all current backend code into it, one test project.

## 2. Key Architecture & Business Decisions
- **Layers, inward only:** API → Infrastructure → Application → Domain.
  - Domain: entities + enums only (`Entities/<Area>/`). Only package: `Microsoft.Extensions.Identity.Stores` (for `StaffUser : IdentityUser<Guid>`).
  - Application: services, DTOs, `ApiException`/`ErrorCodes`/`AppTime`/`EmailAddress`/`JwtClaims`, and the interfaces Infrastructure implements: `IAppDbContext`, `IEmailSender`, `ICurrentUser`, `IJwtTokenService`, `IDatabaseErrors`. No Npgsql, no ASP.NET Core web stack.
  - Infrastructure: `AppDbContext : IAppDbContext`, one `IEntityTypeConfiguration` per file in `Persistence/Configurations/` (split out of the entity files), migrations, seeder, JWT issuing, `LoggingEmailSender`, `DatabaseErrors` (Npgsql unique-violation check).
  - API: controllers, error middleware, JSON converter, dev-only controller filter, `HttpCurrentUser`, `Program.cs`.
- **Unique-violation handling** moved from `catch PostgresException` in 3 services to `IDatabaseErrors.IsUniqueViolation(ex, constraint?)`; same behavior.
- **JWT:** bearer validation now reads the `JwtOptions` singleton from DI, so issuing and validating always use the same key (Development without `Jwt:Key` generates one random key per process).
- **Name clash:** entity `Application` vs namespace `ClubRecruitment.Application`: outside Domain the entity is used through the alias `ApplicationEntity`.
- **Migrations:** files moved, namespaces and CLR type names in designer/snapshot rewritten; migration ids unchanged, so databases that already ran them (Neon) are not affected.
- **Unchanged:** routes, request/response JSON, DB schema, error codes, env vars (`CLUBPASS_TEST_POSTGRES` too), product name "ClubPass".

## 3. Files Created / Modified
- `backend/ClubPass.sln` → `backend/ClubRecruitment.sln`; `backend/src/ClubPass.Api/**` → `backend/src/ClubRecruitment.{API,Application,Domain,Infrastructure}/**` (git mv, history kept)
- New: `Application/Common/Interfaces/{IAppDbContext,ICurrentUser,IJwtTokenService,IDatabaseErrors}.cs`, `Application/DependencyInjection.cs`, `Infrastructure/DependencyInjection.cs`, `Infrastructure/Persistence/DatabaseErrors.cs`, `Infrastructure/Persistence/Configurations/*.cs`, `Infrastructure/Email/LoggingEmailSender.cs`, `API/Auth/HttpCurrentUser.cs`, `Application/Common/JwtClaims.cs`
- `backend/tests/ClubPass.Api.Tests` → `backend/tests/ClubRecruitment.IntegrationTests` (namespaces only)
- `backend/Dockerfile`, `.github/workflows/ci.yml`, `backend/README.md`, `docs/deployment/deploy-runbook.md`

## 4. Verification Commands & Observed Results
```bash
dotnet build backend/ClubRecruitment.sln -c Release                         # 0 warnings, 0 errors
dotnet ef migrations has-pending-model-changes --project src/ClubRecruitment.Infrastructure \
  --startup-project src/ClubRecruitment.API --no-build -c Release              # No changes
dotnet ef migrations list ...                                                  # same 9 migrations
dotnet test backend/ClubRecruitment.sln -c Release                            # 193 passed (same as before the move)
docker build backend                                                           # OK
GET /openapi/v1.json before vs after                                           # identical paths and schemas (tag order only)
```
Domain/Application have no `Npgsql`, `Microsoft.AspNetCore.*` web or Infrastructure reference (checked with grep and `dotnet list package --include-transitive`; `Microsoft.AspNetCore.Identity` there is the `Microsoft.Extensions.Identity.*` package namespace).

## 5. Human Review & Manual Corrections
- Teammates' open branches still use `src/ClubPass.Api`: after this PR they must rebase and move new files into the layers (README "Where new code goes").
- `AGENTS.md` lane paths (e.g. `Controllers/{Auth,...}Controller.cs`) already point at `ClubRecruitment.*`; not edited here (shared file).
