# AI Usage Log

- **Date:** 2026-12-03
- **Member:** Hưng (M4)
- **Branch / PR:** `feat/hung-deploy-e2e` / PR not opened yet
- **Task Reference:** Task 9 in `docs/superpowers/plans/2026-12-02-clubpass-4member-2round-deploy.md`
- **AI Tool & Model:** Claude Code — Claude Opus 5.5

## 1. Prompt / Intent Summary
After PR #4 (Task 6) merged, continue with Hưng's next task where possible. Task 9 depends on Tasks 1–8; Tasks 3–5 (backend lanes A/B) are not on `main` yet and Tasks 7–8 are in open PR #5, so the 4-actor E2E flow cannot run yet.
This first part prepares the deploy configuration that does not depend on unmerged code: Render Blueprint, Vercel config and the deploy runbook.

## 2. Key Architecture & Business Decisions
- **Render:** Docker web service built from `backend/Dockerfile` with context `./backend` (paths given from the repo root, no `rootDir`, to avoid ambiguity); `buildFilter` limits auto-deploys to `backend/**`. Health check `/health` (it also checks the DB connection).
- **Secrets:** `ConnectionStrings__DefaultConnection` and `Cors__AllowedOrigins` use `sync: false` (entered in the Render dashboard, never committed). `Jwt__Key` uses `generateValue: true` (random 256-bit, meets the ≥ 32-byte rule in `JwtOptions`).
- **Neon:** runbook requires the direct (non-pooled) host with `SSL Mode=Require`, because `Database__AutoMigrate=true` runs EF Core migrations at startup.
- **Vercel:** Root Directory `frontend` set in the dashboard; `frontend/vercel.json` pins framework `nextjs` and pnpm install/build. `NEXT_PUBLIC_API_URL` is build-time, so a redeploy is needed after changing it.
- `tests/e2e/playwright.config.ts` already reads `E2E_BASE_URL` (default `http://localhost:3000`) — no change needed.

## 3. Files Created / Modified
- `render.yaml` — Render Blueprint for `clubpass-api`
- `frontend/vercel.json` — Vercel Next.js config
- `docs/deployment/deploy-runbook.md` — ~15-minute deploy steps, env var checklist, cold-start warm-up, troubleshooting
- `docs/ai-logs/2026-12-03-hung-deploy-e2e.md` — this log

## 4. Verification Commands & Observed Results
```bash
# vercel.json parses as JSON
pwsh: Get-Content frontend/vercel.json -Raw | ConvertFrom-Json   # OK

# render.yaml parses as YAML (local js-yaml 4.3.2 from frontend/node_modules)
node -e "...yaml.load(render.yaml)..."
# render.yaml OK: clubpass-api docker ./backend/Dockerfile /health <8 env vars>
```
Not yet verified: actual Render/Vercel/Neon provisioning and the E2E suite (waiting for Tasks 3–5, 7–8 on `main`).

## 5. Human Review & Manual Corrections
- Pending Hưng's review.
