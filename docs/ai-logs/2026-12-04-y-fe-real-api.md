# AI Usage Log

- **Date:** 2026-12-04
- **Member:** Thiên Ý
- **Branch / PR:** `feat/y-fe-real-api` / PR (see branch)
- **Task Reference:** Frontend for T3–T21 and the end-to-end scenario (M4) in `docs/requirements/ke-hoach-nhom-chot.md`
- **AI Tool & Model:** Claude Code

## 1. Prompt / Intent Summary
The frontend on `main` still called the old API (password login, applicant accounts, `/api/admin/*`). Rewrite every
API call and screen against the real contract (Mục 5): staff sign in with Google (dev email sign-in only in
Development), applicants never have an account and follow their `/status#t=<token>` link. Keep the existing design
and CSS. Replace the paused E2E spec with the new 4-actor scenario and turn the CI job back on.

## 2. Key Architecture & Business Decisions
- **Typed client from the API:** `pnpm gen:api` (openapi-typescript) turns `generated/openapi.json` into
  `schema.ts`; `lib/api/types.ts` only aliases those schemas, so a contract change shows up as a type error.
  `Program.cs` gets an OpenAPI schema transformer so dates are `string` (date-time) and numbers are plain
  `integer`/`number` instead of `unknown` / `number | string`.
- **One `request()` helper** maps errors to `ApiError(status, code, message, details)` with camelCase
  `fieldErrors`; a 401 on a staff call sends the user to `/login?next=`. Applicant calls carry `X-Access-Token`,
  read from the `#t=` fragment, kept in sessionStorage and stripped from the address bar.
- **Roles come from the API per club** (`GET /api/auth/me`); the UI only hides what the API would refuse.
  Interviewers see only the applications view; recruiters see round-2 summaries only with a read grant (T17).
- **Times:** all inputs and labels are Vietnam time (`Asia/Ho_Chi_Minh`); `datetime-local` values are read as
  `+07:00` so a 09:00 slot is 09:00 whatever the browser's time zone.
- **Retries are safe:** booking/changing a slot reuses the same `Idempotency-Key` only after a network error.
- **No business rule moved to the client:** scores never decide results, deadlines/capacity/conflicts are only
  shown from API errors.
- **E2E:** `tests/e2e/tests/two-round-flow.spec.ts` drives Admin → Manager → Recruiter / Interviewer and 2
  applicants through the UI, creating its own campaign each run. The applicant's status link is read from the
  Development email files (`Email__DevOutputDirectory` / `E2E_EMAIL_DIR`). CI job re-enabled with those settings
  and `NEXT_PUBLIC_ENABLE_DEV_LOGIN=true` (never set on Vercel).

## 3. Files Created / Modified
- `frontend/src/lib/api/*` — `client.ts` (rewritten), `types.ts`, `generated/openapi.json`, `generated/schema.ts`
- `frontend/src/lib/labels.ts`, `lib/date-time/format.ts`, `lib/utils/idempotency.ts`
- `frontend/src/providers/AuthProvider.tsx`, `components/layout/AppShell.tsx`, `components/ui/*`, `components/forms/Field.tsx`
- `frontend/src/app/` — public pages (`page.tsx`, `clubs/[slug]`, `campaigns/[campaignId]`), `status`, `login`,
  `staff/*` (admin, clubs, campaigns, applications, schedule); old `(applicant)`, `(auth)`, `(public)`, `admin`
  routes removed
- `frontend/src/features/{public,applicant,staff}/*`
- `frontend/src/test/*` — client, status page and date tests (old tests for removed code deleted)
- `frontend/package.json` (+ `openapi-typescript`, `gen:api`), `frontend/.env.example`
- `backend/src/ClubPass.Api/Program.cs` — OpenAPI schema transformer only
- `tests/e2e/tests/two-round-flow.spec.ts`, `tests/e2e/playwright.config.ts`, `.github/workflows/ci.yml`

## 4. Verification Commands & Observed Results
```bash
cd frontend && pnpm lint && pnpm test && pnpm build
# ✔ No ESLint warnings or errors · Tests 16 passed (16) · build OK
cd backend && dotnet build ClubPass.sln -c Release
# Build succeeded. 0 Warning(s)
CLUBPASS_TEST_POSTGRES='Host=localhost;Port=5432;Username=postgres;Password=postgres' dotnet test ClubPass.sln --no-build -c Release
# Passed! - Failed: 0, Passed: 306 (one earlier run had 1 failure that did not repeat in 4 later runs)
cd tests/e2e && E2E_BASE_URL=http://localhost:3000 pnpm exec playwright test two-round-flow.spec.ts
# 1 passed (14–15 s), run 3 times against the same database
```

## 5. Human Review & Manual Corrections
- Found in browser runs and fixed: slot times shifted by 7 h (browser time zone), screening note overwritten by an
  empty field, tabs overflowing on narrow screens, booking-history wording.
- A submitted evaluation closes the editor, so the spec checks the "Đã gửi" badge instead of the toast.
- Google sign-in needs `NEXT_PUBLIC_GOOGLE_CLIENT_ID` and the OAuth client set up by the team (not testable here).
- Swagger/UI QA by Thiên Ý still required before merge.
