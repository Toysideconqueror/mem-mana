# AI Usage Log

- **Date:** 2026-12-03
- **Member:** M1 (Leader — UI/FE)
- **Branch / PR:** `feat/m1-fe-core-applicant` / PR #5
- **Task Reference:** PR #5 Review Fixes (Tasks 7 & 8 in `docs/superpowers/plans/2026-12-02-clubpass-4member-2round-deploy.md`)
- **AI Tool & Model:** Antigravity (Gemini 4 Neon)

## 1. Prompt / Intent Summary
Addressed all blocking and non-blocking code review findings from PR #5 (`hankfwr23r2`) strictly within M1's `frontend/**` lane:
1. **[Blocking] Prevent evaluation overwrite on re-open:** Load existing evaluations via `evaluationsApi.listByApplication(applicationId, slot.roundNumber)` for applicants with `hasMyEvaluation === true`, select the current interviewer's evaluation (`interviewerId === user.id`), and pass `initialEvaluation` + `key` by evaluation id into `EvaluationForm`.
2. **[Blocking] Localize public result outcomes:** Map backend public result codes (`Pending`, `Passed`, `Failed`, `NotReached`, `Accepted`, `Rejected`) to Vietnamese labels (`Đang chờ`, `Đạt`, `Không đạt`, `Chưa tới vòng`, `Trúng tuyển`, `Không trúng tuyển`) in `roles.ts` and use them in `ApplicationDetailPage`.
3. **[Non-blocking] Campaign-scoped interviewer dropdown for Admin:** Fetch campaign metadata on the interview slots page and filter Admin's interviewer dropdown by `campaign.clubId`.
4. **[Non-blocking] Complete funnel metrics:** Render `round1Failed` and `rejected` drop-off rows in the campaign funnel report.
5. **[Non-blocking] Mid-session 401 token expiry handling:** Clear stored token and dispatch `clubpass:unauthorized` in `apiFetch` on `401` for authenticated non-`/api/auth/*` endpoints; handle the event in `AuthProvider` to clear auth state and redirect to `/login`.

## 2. Key Architecture & Business Decisions
- **Safe `useCallback` dependencies:** Extracted primitive `userId`/`userRole` in `InterviewerSlotDetailPage` and `userRole` in `AdminCampaignInterviewSlotsPage` to avoid unnecessary re-fetch loops if auth user object identity changes.
- **Preserve save confirmation on first evaluation submit:** Passed `defaultSaved` into `EvaluationForm` so remounting when `key` transitions from `"new"` to the created evaluation's UUID still displays the saved banner.
- **Scoped 401 redirect:** Ignored `/api/auth/*` endpoints in the `apiFetch` unauthorized event trigger so invalid login credentials remain on `/login` with the error message and expired tokens on public pages (`/`, `/clubs`, `/campaigns`) degrade gracefully to guest mode via `refreshMe()`.

## 3. Files Created / Modified
- `frontend/src/app/admin/interviews/[slotId]/page.tsx` — fetch existing interviewer evaluation for `hasMyEvaluation` applicants, pass `initialEvaluation` and `key` to `EvaluationForm`.
- `frontend/src/features/evaluations/EvaluationForm.tsx` — add `defaultSaved` prop so save confirmation persists across first-save key transition.
- `frontend/src/lib/permissions/roles.ts` — add `ROUND_OUTCOME_LABELS`, `FINAL_DECISION_LABELS`, `formatRoundOutcome`, and `formatFinalDecision`.
- `frontend/src/app/(applicant)/my/applications/[applicationId]/page.tsx` — display localized Vietnamese labels for `round1Outcome`, `round2Outcome`, and `finalDecision`.
- `frontend/src/app/admin/campaigns/[campaignId]/interview-slots/page.tsx` — filter Admin's interviewer dropdown by `campaign.clubId`.
- `frontend/src/app/admin/campaigns/[campaignId]/results/page.tsx` — render `round1Failed` and `rejected` rows in the campaign funnel report.
- `frontend/src/lib/api/client.ts` & `frontend/src/providers/AuthProvider.tsx` — clear token and redirect to `/login` on mid-session `401`.
- `frontend/src/test/staff-admin-portals.test.tsx` & `frontend/src/test/applicant-result-and-api.test.tsx` — TDD regression tests for evaluation prefill, public outcome localization, and `401` session expiration handling.

## 4. Verification Commands & Observed Results
```bash
pnpm --dir frontend test
# Observed: Test Files 3 passed (3) | Tests 9 passed (9)

pnpm --dir frontend lint
# Observed: ✔ No ESLint warnings or errors

pnpm --dir frontend build
# Observed: ✓ Compiled successfully in 5.4s | ✓ Generating static pages (21/21) | 0 errors
```

## 5. Human Review & Manual Corrections
- Verified every review item against backend Lane C (`EvaluationService.cs`, `ResultService.cs`) and Lane B (`InterviewerAssignmentService.cs`) before implementation.
- TDD caught an infinite re-fetch loop when `useCallback` depended on the whole `user` object reference; simplified dependencies to `user?.id` and `user?.role`.
