# AI Usage Logs (`docs/ai-logs/`)

This directory provides a transparent, git-tracked audit trail of how each team member used AI during ClubPass development.

## Rules
1. Every PR that adds or modifies files under `backend/` or `frontend/` MUST include a log file here.
2. Naming convention: `YYYY-MM-DD-<member>-<short-topic>.md`
   - Examples: `2026-12-02-m1-phase0-backbone.md`, `2026-12-02-duy-auth-clubs-campaigns.md`, `2026-12-02-an-conflict-free-booking.md`, `2026-12-02-hung-evaluations-results.md`.
3. Start by copying [TEMPLATE.md](TEMPLATE.md) and filling in all 5 sections honestly, including verification command outputs and human review edits.
4. GitHub Actions (`ai-log-check`) enforces this rule automatically on every Pull Request to `main`.
