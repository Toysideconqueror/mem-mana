# ClubPass API (`ClubRecruitment.sln`)

ASP.NET Core (.NET 10, EF Core, PostgreSQL) in Clean Architecture layers.
Dependencies point inward only: API → Infrastructure → Application → Domain.

```
src/ClubRecruitment.Domain/          entities + enums (Entities/<Area>/), no EF Core, no ASP.NET Core
src/ClubRecruitment.Application/     use cases: Services/*Service.cs, DTOs/<Area>/{Requests,Responses}.cs,
                                     Common/ (ApiException, ErrorCodes, AppTime, EmailAddress, JwtClaims),
                                     Common/Interfaces/ (IAppDbContext, IEmailSender, ICurrentUser, IJwtTokenService,
                                     IDatabaseErrors); no Npgsql, no ASP.NET Core
src/ClubRecruitment.Infrastructure/  Persistence/ (AppDbContext, Configurations/, Migrations/, DemoDataSeeder,
                                     DatabaseErrors), Auth/ (JWT), Email/ (LoggingEmailSender)
src/ClubRecruitment.API/             Controllers/, Middleware/ (error format {code,message,details}), Common/ (UTC JSON
                                     times, dev-only controllers), Auth/ (HttpCurrentUser), Program.cs
tests/ClubRecruitment.IntegrationTests/  real API + throwaway PostgreSQL database per test class
```

Where new code goes: entity → `Domain/Entities/<Area>/`; its `IEntityTypeConfiguration` →
`Infrastructure/Persistence/Configurations/`; service + DTOs → `Application/Services/`, `Application/DTOs/<Area>/`
(register in `Application/DependencyInjection.cs`); controller → `API/Controllers/`. Services use `IAppDbContext`,
never `AppDbContext`.

## Run locally
```bash
docker compose up -d postgres            # from the repo root (POSTGRES_PORT=5433 if 5432 is taken)
cd backend
ConnectionStrings__DefaultConnection="Host=localhost;Port=5432;Database=clubpass;Username=postgres;Password=postgres" \
Auth__SystemAdminEmails="you@gmail.com" \
  dotnet run --project src/ClubRecruitment.API   # http://localhost:5000/swagger
```
Development applies migrations on startup and adds demo data (2 clubs, 1 open campaign) because `Seed:DemoData` is true there; migrations never contain data. `POST /api/dev/login {"email": "..."}` (Development only) returns a staff JWT; paste it in Swagger's **Authorize**.

## Tests
```bash
CLUBPASS_TEST_POSTGRES="Host=localhost;Port=5432;Username=postgres;Password=postgres" dotnet test ClubRecruitment.sln
```

## Adding a table (one migration per task)
1. Rebase on the latest `main`.
2. Add the entity in `Domain/Entities/<Area>/`, its `IEntityTypeConfiguration` in
   `Infrastructure/Persistence/Configurations/`, and a `DbSet` in `AppDbContext` and `IAppDbContext`.
3. `dotnet tool restore && dotnet ef migrations add Add<Tables> --project src/ClubRecruitment.Infrastructure
   --startup-project src/ClubRecruitment.API --output-dir Persistence/Migrations`
4. Read the generated migration: only this task's tables/columns.
5. If `AppDbContextModelSnapshot.cs` conflicts: remove your migration, rebase, add it again. Never edit the snapshot by hand.

CI fails if the model changed without a migration (`dotnet ef migrations has-pending-model-changes`). Production migrations are applied by hand: see `docs/deployment/deploy-runbook.md`.
