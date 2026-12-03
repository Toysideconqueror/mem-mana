# Claude Code Project Instructions

Before planning, generating, or editing any code in this repository, you MUST read and strictly follow:

1. `AGENTS.md` (Single Source of Truth: 3-member lane ownership for Hưng / Duy / Thiên Ý, Clean Architecture backend `backend/src/ClubRecruitment.{Domain,Application,Infrastructure,API}`, DB/security rules, mandatory AI logging to `docs/ai-logs/`, and PR + Swagger QA workflow).
2. `docs/requirements/ke-hoach-nhom-chot.md` (Canonical 3-member SRS schedule, API contract Section 5, milestones M0–M4, and migration names).

Key rules:
- Follow the Clean Architecture layout in `AGENTS.md` (`Controller → Service → IAppDbContext → PostgreSQL`; Domain has no EF/ASP.NET, Application has no Npgsql/ASP.NET) — never return EF entities directly.
- Never push directly to `main`, never edit `AppDbContextModelSnapshot.cs` by hand, never commit secrets, and always include a 5-section SRS PR description plus a log entry in `docs/ai-logs/` (from `docs/ai-logs/TEMPLATE.md`) when modifying code, tests, or deploy config.
