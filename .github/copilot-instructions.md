# GitHub Copilot Instructions — ClubPass

Always read and strictly follow `AGENTS.md` at the repository root and `docs/requirements/ke-hoach-nhom-chot.md` before suggesting or generating code.

- Follow the 3-member lane ownership boundaries (Hưng: BE Core/Auth/Applications/Bookings/Evaluations/Round 2/Deploy; Duy: Permissions/Slots/Screening/Assignments/EmailDelivery/Campaigns/Stats; Thiên Ý: Governance/Infra/Swagger QA/Next.js 15 Frontend).
- Backend is `.NET 10` Clean Architecture (`backend/src/ClubRecruitment.{Domain,Application,Infrastructure,API}`, see `AGENTS.md`; `Controller → Service → IAppDbContext → PostgreSQL`). Never return EF entities directly.
- Return standardized errors via `ApiException` (`{ code, message, details }`), store all timestamps in UTC (`Asia/Ho_Chi_Minh` display only), re-check staff permissions from DB on every request via `ClubAccessService` (`SYSTEM_ADMIN`, `CLUB_MANAGER`, `RECRUITER`, `INTERVIEWER`), never hard-delete business records, lock `InterviewSlot` rows (`FOR UPDATE`) when booking, hash applicant access tokens with SHA-256 only (never log raw tokens), and never expose evaluation scores/notes to applicants or unauthorized staff.
- Remind the developer to record AI usage in `docs/ai-logs/YYYY-MM-DD-<ten>-<chu-de>.md` (from `docs/ai-logs/TEMPLATE.md`) and fill all 5 SRS sections in `.github/pull_request_template.md`.
