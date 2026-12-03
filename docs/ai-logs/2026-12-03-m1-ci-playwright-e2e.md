# AI Usage Log

- **Date:** 2026-12-03
- **Member:** M1 (Leader — CI/CD enhancement on top of PR #10)
- **Branch / PR:** `feat/m1-ci-playwright-e2e`
- **Task Reference:** CI/CD Pipeline Enhancement (Playwright E2E in CI + Native Auto-Deploy CD docs)
- **AI Tool & Model:** Antigravity — Gemini 4 Neon (High)

## 1. Prompt / Intent Summary
Extend `.github/workflows/ci.yml` with a full-stack `E2E (Playwright)` job running PostgreSQL 16 + `.NET 10` API + Next.js 15 + `tests/e2e/tests/two-round-flow.spec.ts` on GitHub Actions, and document the complete CI/CD pipeline (Render "After CI Checks Pass" + Vercel auto-deploy) in `docs/deployment/deploy-runbook.md`.

## 2. Key Architecture & Business Decisions
- Preserved all 3 existing required status checks (`Backend (.NET)`, `Frontend (Next.js)`, `ai-log-check`) unchanged so the `protect-main` branch ruleset stays unaffected.
- Gated `e2e` with `needs: [api, web]` and `timeout-minutes: 15` so Playwright only runs after backend unit/integration and frontend lint/test/build succeed.
- Built Next.js with `NEXT_PUBLIC_API_URL=http://localhost:5000` and started `next start -p 3000` alongside `dotnet run --configuration Release --no-build --no-launch-profile` with `Database__AutoMigrate=true` against a dedicated `postgres:16-alpine` service (`clubpass_e2e`).
- Added server log dump on failure and `actions/upload-artifact@v4` for `playwright-report` / `test-results` (`retention-days: 7`) for transparent CI debugging.
- Documented Render's native **Auto-Deploy: After CI Checks Pass** option alongside Vercel's Git integration so production CD stays gated by CI without requiring extra GitHub deploy secrets.

## 3. Files Created / Modified
- `.github/workflows/ci.yml` — added `e2e` (`E2E (Playwright)`) job with PostgreSQL 16 service, full-stack boot + healthchecks, Playwright run, and report artifact upload
- `docs/deployment/deploy-runbook.md` — added `## CI/CD Pipeline` section documenting CI gates and Render/Vercel native auto-deploy
- `docs/ai-logs/2026-12-03-m1-ci-playwright-e2e.md` — this log

## 4. Verification Commands & Observed Results
```bash
node -e "const fs=require('fs'), yaml=require('./frontend/node_modules/js-yaml'); const doc=yaml.load(fs.readFileSync('.github/workflows/ci.yml','utf8')); console.log('YAML_OK jobs:', Object.keys(doc.jobs).join(', '));"
# YAML_OK jobs: api, web, e2e, ai-log-check
```
Live execution of `E2E (Playwright)` verified via GitHub Actions on the opened PR.

## 5. Human Review & Manual Corrections
- Kept native Render + Vercel auto-deploy model per user choice; opened PR for teammate review per `AGENTS.md`.
