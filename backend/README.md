# ClubPass API (`src/ClubPass.Api`)

One ASP.NET Core project (.NET 10, EF Core, PostgreSQL). Flow: Controller → Service → DbContext/Infrastructure → PostgreSQL.

```
src/ClubPass.Api/
  Common/          error format {code,message,details}, UTC JSON times, ClubAccessService, email normalization
  Infrastructure/  Persistence (AppDbContext, Migrations), Auth (JWT), Email (IEmailSender)
  Features/<Name>/ <Name>Controller.cs, <Name>Service.cs, entity + IEntityTypeConfiguration, Requests.cs, Responses.cs
tests/ClubPass.Api.Tests/  real API + throwaway PostgreSQL database per test class
```

## Run locally
```bash
docker compose up -d postgres            # from the repo root (POSTGRES_PORT=5433 if 5432 is taken)
cd backend
ConnectionStrings__DefaultConnection="Host=localhost;Port=5432;Database=clubpass;Username=postgres;Password=postgres" \
Auth__SystemAdminEmails="you@gmail.com" \
  dotnet run --project src/ClubPass.Api   # http://localhost:5000/swagger
```
Development applies migrations on startup and adds demo data (2 clubs, 1 open campaign) because `Seed:DemoData` is true there; migrations never contain data. `POST /api/dev/login {"email": "..."}` (Development only) returns a staff JWT; paste it in Swagger's **Authorize**.

## Tests
```bash
CLUBPASS_TEST_POSTGRES="Host=localhost;Port=5432;Username=postgres;Password=postgres" dotnet test ClubPass.sln
```

## Adding a table (one migration per task)
1. Rebase on the latest `main`.
2. Add the entity and its `IEntityTypeConfiguration` in `Features/<Name>/`, and a `DbSet` in `AppDbContext`.
3. `dotnet tool restore && dotnet ef migrations add Add<Tables> --project src/ClubPass.Api`
4. Read the generated migration: only this task's tables/columns.
5. If `AppDbContextModelSnapshot.cs` conflicts: remove your migration, rebase, add it again. Never edit the snapshot by hand.

CI fails if the model changed without a migration (`dotnet ef migrations has-pending-model-changes`). Production migrations are applied by hand: see `docs/deployment/deploy-runbook.md`.
