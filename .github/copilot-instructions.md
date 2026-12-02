# GitHub Copilot Instructions — ClubPass

Always read and strictly follow `AGENTS.md` at the repository root before suggesting or generating code.

- Obey the 4-member lane ownership boundaries (M1: FE/Backbone, Duy: Auth/Clubs/AccessControl/Campaigns, An: Applications/Slots/Assignments/Bookings, Hưng: Evaluations/Results/Deploy/E2E).
- Use `AppException` subclasses for errors, UTC timestamps (`*Utc`), strict `ClubId` tenant checks for `ClubManager`, row-level locking (`FOR UPDATE`) for interview slot bookings, and never expose `Evaluation.InternalNotes` to `Applicant` or unassigned `Interviewer`s.
- Remind the developer to record AI usage in `docs/ai-logs/YYYY-MM-DD-<member>-<topic>.md` (template: `docs/ai-logs/TEMPLATE.md`) before committing or opening a PR.
