# AI Usage Log

- **Date:** 2026-12-04
- **Member:** Thiên Ý
- **Branch / PR:** `feat/y-fe-liquid-glass-ui` / PR #43 (merged); follow-up `feat/y-fe-eval-form-key` (evaluation form key fix from the PR 43 review)
- **Task Reference:** Stage B (frontend Next.js) in `docs/requirements/ke-hoach-nhom-chot.md`; based on `main` (staff keep Google sign-in: PR #42 was closed on purpose)
- **AI Tool & Model:** Claude Code

## 1. Prompt / Intent Summary
Audit the frontend for current bugs and fix them, then redesign the whole web app to a black & white "liquid glass" look
(frosted translucent panels with blur) with a clean layout, run the Playwright E2E, and start the app locally for testing.

## 2. Key Architecture & Business Decisions
- Strictly grayscale. Status is shown by shape instead of colour: ok = solid inverted chip (●), warn = dashed (◌),
  danger = hatched (✕), info = strong outline; alerts carry a glyph (✓ ! i). Works for colour-blind readers too.
- One glass recipe (`--sheen`, `--glass`, `--highlight`, `backdrop-filter`) for nav, cards, sidebar, tabs, menus and
  tables, over a fixed, slowly drifting grayscale backdrop (`.cp-backdrop`). Falls back to a solid surface when
  `backdrop-filter` is unsupported or the user prefers reduced transparency; drift stops with reduced motion.
- Every class name the E2E relies on (`.cp-card`, `.cp-tab`, `.cp-sidebar`, `.cp-badge-ok`, `.cp-alert-danger`,
  `.cp-alert-ok`, aria-labels, button texts) is kept, so the spec did not change.
- No API, route, status code or field changed (Section 5 untouched).

Bugs fixed:
- Phones: staff pages were wider than the screen (grid column `1fr` grew with tables/tabs); now `minmax(0, 1fr)` and
  tables scroll inside their own card.
- Campaign tabs were cut off ("Vòng 2: kết quả" hidden) with no scroll hint on desktop; tabs now wrap / fit.
- "Thu hồi" button in the staff table was clipped and broke into two lines; table cells wrap long e-mails, action
  column never wraps.
- Selects inside a row (round 2 result, screening, slot assignment, viewer grant) took the whole line and pushed the
  next field down; they now size to their content.
- Missing favicon (404 on every page): added `app/icon.svg` (the ClubPass mark).
- Interviewer evaluation: "Lưu nháp" remounted the editor (key on `updatedAt`), so the "Đã lưu nháp" message vanished.
  The editor is now keyed on the application id (review of PR 43), so moving from one application to another still
  resets the scores and comment.
- `/status`: opening the email link while `/status` was already open only changed the hash and the token was ignored.
- Round 1 list linked to applications without `?club=`, so the sidebar lost the active club.
- Criteria row put its error box inside a flex row; Meet link on the application page was raw text, now a link.
- Round 1 publish hint now counts results that are ready to publish (publishing is incremental).
- Home page: club list had no loading or empty state.
- Google sign-in (follow-up after Thiên Ý reported the page "freezing" after picking the account): the wait for
  `/api/auth/google` now has a 60 s limit and a visible "Đang đăng nhập…" status, so a slow or sleeping API ends in an
  error message instead of a silent page. Checked on production: API answers at once, CORS allows the Vercel origin and
  the web uses the right Client ID, and other members sign in fine, so the remaining cause is likely the browser
  (pop-ups, third-party sign-in or an extension blocking Google's reply).
- Stored session on sign-in (Thiên Ý suspected the token saved at the first admin sign-in): Google and dev sign-in now
  clear the stored JWT and cached profile first and never send an old JWT, and a failed sign-in no longer fires the
  "session expired" event. The production API itself answers a stale token with a clean 401 (checked with curl).

## 3. Files Created / Modified
- `frontend/src/app/globals.css` — new liquid glass design system (tokens, glass surfaces, grayscale states, layout fixes)
- `frontend/src/app/layout.tsx`, `frontend/src/components/layout/AppShell.tsx` — backdrop, brand mark, footer, mobile login label
- `frontend/src/app/icon.svg` — favicon
- `frontend/src/app/page.tsx`, `frontend/src/features/public/CampaignCard.tsx` — hero, steps, sections with loading/empty states
- `frontend/src/app/campaigns/[campaignId]/page.tsx` — split layout, consent box, `aria-invalid` on fields with errors
- `frontend/src/app/status/page.tsx`, `frontend/src/features/applicant/BookingPanel.tsx` — hashchange fix, selectable slot cards
- `frontend/src/app/login/page.tsx` — Google sign-in page in a glass card, Google's black pill button (`filled_black`)
- `frontend/src/components/ui/Feedback.tsx`, `Badges.tsx`, `components/forms/Field.tsx` — grayscale alerts, badges, field errors
- `frontend/src/features/staff/*.tsx`, `frontend/src/app/staff/**/page.tsx` — bug fixes listed above

## 4. Verification Commands & Observed Results
```bash
pnpm --dir frontend exec tsc --noEmit   # no errors
pnpm --dir frontend lint                # ✔ No ESLint warnings or errors
pnpm --dir frontend test                # 4 files, 16 tests passed
pnpm --dir frontend build               # compiled, 13 routes
# Full stack locally: PostgreSQL 16 (docker compose), API in Development (dev e-mail sign-in for the E2E actors)
pnpm --dir tests/e2e exec playwright test two-round-flow.spec.ts   # 1 passed (dev server 35 s, production build 17 s)
```
Screenshots of every page (dark, light, 1366 px and 390 px) were reviewed by hand before and after the redesign.

## 5. Human Review & Manual Corrections
- Thiên Ý: keep Google sign-in (the 5 prepared accounts of PR #42 are not wanted), so the work was moved onto `main`.
- Thiên Ý tested locally and asked for the PR (#43, merged).
- After Thiên Ý's screenshot of the old submit screen (green box above a still-open form): the form is now replaced by a confirmation card with next steps, 'Đến trang tra cứu' and 'Nộp hồ sơ khác', scrolled into view. E2E re-run: 1 passed.
