# AI Usage Log

- **Date:** 2026-12-04
- **Member:** Hưng
- **Branch / PR:** `fix/hung-stuck-staff-session` / PR (see branch)
- **Task Reference:** Task `T5` (staff Google sign-in, frontend session) in `docs/requirements/ke-hoach-nhom-chot.md`
- **AI Tool & Model:** Claude Code — Claude Opus

## 1. Prompt / Intent Summary
After an admin signed in on the Vercel deploy and the API then failed, that browser could no longer be used: `/login` sent the user straight to `/staff`, and every staff page failed. Find what the app keeps in the browser and make a broken session recoverable without clearing site data by hand.

## 2. Key Architecture & Business Decisions
- The app keeps no cookies. Staff sessions live in localStorage: `clubpass_access_token` (JWT, 60 min) and `clubpass_me` (cached `/api/me`). Only a 401/403 from `/api/me` cleared them, so an API that was asleep, unreachable or answering 5xx (e.g. Neon not migrated) left a cached session that was never confirmed.
- `isTokenExpired` reads only the JWT `exp` (30 s skew margin); an expired or unreadable token is dropped on load before any call. The API still verifies the signature on every request.
- `AuthProvider` now exposes `isConfirmed` (true only after `/api/me` or a fresh sign-in in this page load) and `sessionError` (why `/api/me` failed, other than 401/403). The token is still kept on 5xx/network errors, so a sleeping Render instance does not sign the user out.
- `/login` redirects only when the session is confirmed, and offers "Xóa phiên cũ" when a cached session failed to confirm.
- The staff layout shows the error with "Thử lại" (re-runs `/api/me`) and "Đăng xuất" instead of pages whose calls all fail.
- No API, route, status code or schema change.

## 3. Files Created / Modified
- `frontend/src/lib/api/client.ts` — `isTokenExpired(token)`
- `frontend/src/providers/AuthProvider.tsx` — drop expired token on load; `isConfirmed`, `sessionError`
- `frontend/src/app/login/page.tsx` — redirect only after confirmation; "Xóa phiên cũ" notice
- `frontend/src/app/staff/layout.tsx` — session error card with retry and sign-out
- `frontend/src/test/auth-session.test.tsx` — expiry parsing; expired token dropped without API call; 5xx keeps the session unconfirmed with an error; 200 confirms it

## 4. Verification Commands & Observed Results
```bash
pnpm --dir frontend exec tsc --noEmit   # no errors
pnpm --dir frontend lint                # ✔ No ESLint warnings or errors
pnpm --dir frontend test                # 5 files, 20 tests passed
pnpm --dir frontend build               # compiled
```
Manual check in the browser (web dev server, API stopped, token and cached profile injected in localStorage):
- `/staff` → "Không tải được phiên đăng nhập" with "Thử lại" / "Đăng xuất" instead of a broken staff area.
- `/login` → stays on the page with the "Xóa phiên cũ" notice; the button clears both localStorage keys.
- Expired token injected → both keys removed on load and `/staff` redirects to `/login?next=%2Fstaff`.

## 5. Human Review & Manual Corrections
- Kept the "cold API keeps the token" behaviour on purpose (Render free sleeps); only the UI around it changed.
- Checked that the 401 event handler and `signOutLocally` still clear both keys and reset the new state.
