# AI Usage Log

- **Date:** 2026-12-03
- **Member:** Hưng (M4)
- **Branch / PR:** `feat/hung-deploy-e2e` / PR not opened yet
- **Task Reference:** Task 9 in `docs/superpowers/plans/2026-12-02-clubpass-4member-2round-deploy.md`
- **AI Tool & Model:** Claude Code — Claude Opus 5.5

## 1. Prompt / Intent Summary
Task 9: deploy configuration (Neon + Render + Vercel) and the 4-actor 2-round Playwright E2E suite. Part 1 (config + runbook) was prepared while Tasks 3–8 were pending; part 2 (E2E) was written and run once Tasks 1–8 were all on `main` (PRs #3–#8).

## 2. Key Architecture & Business Decisions
- **Render:** Docker web service from `backend/Dockerfile`, context `./backend` (paths from repo root, no `rootDir`), `buildFilter` on `backend/**`, health check `/health` (also checks the DB). Secrets `ConnectionStrings__DefaultConnection` and `Cors__AllowedOrigins` use `sync: false`; `Jwt__Key` uses `generateValue: true` (≥ 32 bytes).
- **Neon:** runbook requires the direct (non-pooled) host with `SSL Mode=Require`, because `Database__AutoMigrate=true` runs EF Core migrations at startup.
- **Vercel:** Root Directory `frontend`; `frontend/vercel.json` pins Next.js + pnpm. `NEXT_PUBLIC_API_URL` is build-time, so redeploy after changing it.
- **E2E design:** one test, 4 separate browser contexts (one per actor, so sessions don't mix), steps 1–6 of the plan. Each run creates its own campaign, far-future slots (unique per run so the seeded interviewer's overlap rule never trips on re-runs) and a newly registered applicant; it is re-runnable on the same database, including production. The private-note check records **every API response body** the applicant's browser receives, plus the rendered HTML, and asserts `"Secret R1 note"` is absent.
- Club managers cannot list users (`/api/access-control/users` is Admin-only), so the test assigns the seeded interviewer by id, as the UI expects.
- `playwright.config.ts` keeps `E2E_BASE_URL` (default `http://localhost:3000`) and adds longer timeouts for remote runs (Render cold start), 1 worker, traces/screenshots on failure.

## 3. Files Created / Modified
- `render.yaml` — Render Blueprint for `clubpass-api`
- `frontend/vercel.json` — Vercel Next.js config
- `docs/deployment/deploy-runbook.md` — deploy steps, env var checklist, E2E instructions, cold-start warm-up, troubleshooting
- `tests/e2e/tests/two-round-flow.spec.ts` — 4-actor 2-round E2E
- `tests/e2e/playwright.config.ts` — timeouts, reporter, traces
- `docs/ai-logs/2026-12-03-hung-deploy-e2e.md` — this log

## 4. Verification Commands & Observed Results
```bash
# Config syntax
pwsh: Get-Content frontend/vercel.json -Raw | ConvertFrom-Json   # OK
node + js-yaml 4.3.2: load render.yaml                         # OK: clubpass-api docker ./backend/Dockerfile /health, 8 env vars

# Local stack: compose Postgres (port 5433) + API (AutoMigrate + seed, port 5000) + Next.js dev (port 3000)
pnpm --dir tests/e2e exec playwright test two-round-flow.spec.ts
# 1 passed (1.4m)
# Re-run on the same database
# 1 passed (44.1s)
```
Not yet verified: provisioning on Neon / Render / Vercel and the E2E run against the production URL (needs the team's accounts; see runbook).

## 5. Human Review & Manual Corrections
- Pending peer review.
