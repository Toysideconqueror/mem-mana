# AI Usage Log

- **Date:** 2026-12-03
- **Member:** Hưng (M4)
- **Branch / PR:** `feat/hung-perf-ux` / PR not opened yet
- **Task Reference:** Post-plan improvement (after Task 9): web response speed and UI smoothness, requested by the team.
- **AI Tool & Model:** Claude Code — Claude Opus 5.5

## 1. Prompt / Intent Summary
"The web responds too slowly and the UI/animations are not smooth: apply performance-optimization techniques so response time meets the usual standards and the experience is smooth." Measure first, fix the measured bottlenecks, measure again.

**Lane note:** most of this change is in `frontend/**` (Member 1's lane) plus two settings in `Program.cs` (backbone). The user asked for it directly; M1 should review the frontend part.

## 2. Key Architecture & Business Decisions
Baseline (production build, emulated 150 ms RTT, 1.6 Mbps, 4× CPU slowdown): the API itself answers in ~15 ms locally; the time is spent in the browser.
- **Render-blocking Google Fonts `@import`** (CSS → Google CSS → font files) delayed first paint. Replaced with `next/font/google` (self-hosted, metrics-adjusted fallback → no layout shift), trimmed to the weights the UI uses (sans 400/600/700/800; mono 400, not preloaded) so fonts stop competing with the page JS for bandwidth.
- **`/me` → data waterfall**: `/admin/*` pages did not mount until `/api/auth/me` returned. The last profile is now cached in `localStorage` (`clubpass_user`) and applied in a layout effect before first paint, then revalidated in the background. Display-only: the API still rejects stale role/club tokens (PR #9). A network error / cold API no longer logs the user out; only 401/403/404 from `/me` does.
- **No caching between pages**: added `src/lib/api/query.ts`, a small stale-while-revalidate cache (`useApiQuery`). A visited page renders its last data instantly and refreshes in the background; identical in-flight GETs are shared. Memory only; wiped on login/logout/401 (a generation counter drops late responses from the previous account), and mounted queries refetch after a wipe. 16 list/detail pages moved to it; mutations still call `reload()` and wait for fresh data, so server-side rules (seats, round gates) are unchanged.
- **CORS preflight on every request** (web and API are different origins): `SetPreflightMaxAge(2h)` lets the browser reuse the OPTIONS answer; bodyless requests no longer send `Content-Type: application/json`, so anonymous GETs (home, public lists) need no preflight at all. JSON responses are Brotli/gzip-compressed (`Fastest`).
- **Smoothness**: removed `backdrop-filter` from every card (kept on the sticky nav; per-card blur is expensive to paint while scrolling); transitions limited to specific properties; content eases in with opacity/transform only (GPU-composited); skeleton placeholders (shimmer via transform) instead of "Đang tải..." text; `loading.tsx` with a top progress bar for instant navigation feedback; button press feedback, keyboard focus ring, table row hover; `scrollbar-gutter: stable`; everything respects `prefers-reduced-motion`.
- **Theme flash**: an inline script in `<head>` applies the saved theme before first paint (light theme no longer flashes dark on reload).
- Tried `next dev --turbopack`: no measurable gain on this machine (first route compile 3.4 s), so it was not kept.

## 3. Files Created / Modified
- `frontend/src/lib/api/query.ts` — new SWR cache + `useApiQuery`, `clearQueryCache`, `errorMessage`
- `frontend/src/components/ui/Skeleton.tsx` — new skeleton placeholders
- `frontend/src/app/loading.tsx`, `frontend/src/app/admin/loading.tsx` — route loading UI with progress bar
- `frontend/src/app/layout.tsx` — `next/font`, pre-paint theme script, viewport theme colors
- `frontend/src/app/globals.css` — fonts via CSS variables, no per-card blur, transitions, skeleton/progress/enter animations, focus ring, reduced motion
- `frontend/src/providers/AuthProvider.tsx` — cached profile, background `/me`, cache wipe on auth changes, no logout on network errors
- `frontend/src/components/ui/RoleGuard.tsx` — skeleton while checking the session
- `frontend/src/lib/api/client.ts` — JSON content type only when there is a body
- `frontend/next.config.ts` — `poweredByHeader: false`
- 21 pages under `frontend/src/app/**` — 16 moved to `useApiQuery` + skeletons, 5 skeletons only
- `frontend/src/test/setup.ts`, `frontend/src/test/api-query.test.tsx` — cache reset per test; 6 new tests
- `backend/src/ClubRecruitment.API/Program.cs` — CORS preflight max-age, response compression

## 4. Verification Commands & Observed Results
```bash
pnpm --dir frontend lint            # ✔ No ESLint warnings or errors
pnpm --dir frontend exec tsc --noEmit -p .   # OK
pnpm --dir frontend test            # 15 passed (9 existing + 6 new useApiQuery tests)
pnpm --dir frontend build           # OK, first-load JS unchanged (~103 kB shared)
dotnet test backend/ClubRecruitment.sln -c Release   # 133 unit + 26 integration passed
pnpm --dir tests/e2e exec playwright test two-round-flow.spec.ts   # 1 passed (22.1s, production build)
curl -X OPTIONS ... /api/campaigns   # Access-Control-Max-Age: 7200
curl -H 'Accept-Encoding: br' /api/campaigns   # Content-Encoding: br
```
Benchmark (Playwright, production build, 150 ms RTT, 1.6 Mbps, 4× CPU, median of 3; "ready" = data on screen):

| Scenario | Before | After |
|---|---|---|
| Home, first paint (FCP) | 2192 ms | 1088–1268 ms |
| Home, data ready | 4920 ms | 3099–3566 ms |
| Manager campaigns, FCP | 1560 ms | 628–900 ms |
| Manager campaigns, data ready | 4291 ms | 2965–3531 ms |
| Client nav → results | 2229 ms | 1929–2002 ms |
| Back to campaigns | 408 ms | 222–236 ms |
| Campaigns again from sidebar | 707 ms | 436–441 ms |
| CLS after theme reload | — | 0 |

Each benchmark context is fresh, so the 2 h preflight cache (saves one round trip per request after the first) is not reflected in these numbers. Not verified: production (Vercel + Render) numbers, which depend on Render cold start (30–60 s after idle; see runbook warm-up).

## 5. Human Review & Manual Corrections
- Pending peer review (M1 for `frontend/**`).
