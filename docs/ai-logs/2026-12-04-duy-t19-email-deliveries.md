# AI Usage Log

- **Date:** 2026-12-04
- **Member:** Duy
- **Branch / PR:** `feat/duy-t19-email-deliveries` / PR, stacked on `feat/duy-t19-schema`
- **Task Reference:** T19 API: EmailDelivery tracking behind `IEmailSender`, `GET /api/clubs/{clubId}/email-deliveries`,
  `POST /api/email-deliveries/{id}/retry`.
- **AI Tool & Model:** Claude Code — Claude Opus 5.5 (agy and Codex unavailable: quota/usage limit)

## 1. Prompt / Intent Summary
"tiếp phase đi": T19 API after its schema PR.

## 2. Key Architecture & Business Decisions
- `IEmailSender` (unchanged for callers) is now `EmailDeliveryService` (Application, scoped). The provider call moved to a new
  `IEmailTransport` (`LoggingEmailSender` renamed `LoggingEmailTransport`); the real HTTP provider (Brevo/Resend) only has
  to implement `IEmailTransport`.
- Send: insert the row as SENDING (the unique key is the claim: a repeated or parallel send of the same event finds the row
  and sends nothing), call the provider, store SENT or FAILED + reason (`Type: message`, ≤ 1000 chars). Never throws the
  provider error back: an email failure cannot undo an application, a result or a booking.
- Retry (CLUB_MANAGER of the email's club, or SYSTEM_ADMIN for emails without a club): conditional FAILED → SENDING with
  `AttemptCount + 1`; SENT → 409 `EMAIL_ALREADY_SENT`, being sent → 409 `EMAIL_DELIVERY_IN_PROGRESS`. Same key, subject and
  body as the first attempt. Returns the new state (200, SENT or FAILED).
- Body stored encrypted (AES-256-GCM, key derived by HKDF from `Jwt:Key`, so no new secret to configure): email #1 holds the
  applicant's private status link, whose token is otherwise stored only as a hash. If `Jwt:Key` changes (or Development
  restarts with its random key) an old FAILED body cannot be read: retry → 409 `EMAIL_CONTENT_UNAVAILABLE`.
  The API never returns the body; logs keep type and key only.
- `EmailMessage` gained an optional `ApplicationId` (default null, source compatible): the club of the email comes from it.
  ApplicationService and ScreeningService pass it. **Hưng: pass it in T14/T15/T18 emails**, or they are tracked but not
  listed per club.
- List: CLUB_MANAGER or RECRUITER, newest first, at most 200, filters `status`/`type` in UPPER_SNAKE (parsed in the
  controller: the default binder does not read `APPLICATION_RECEIVED`).
- Known gap: a process crash between the provider call and the status update leaves SENDING; it is not retried
  automatically (sending again could duplicate the email).

## 3. Files Created / Modified
- `backend/src/ClubRecruitment.Application/Services/EmailDeliveryService.cs`, `DTOs/EmailDeliveries/Responses.cs`,
  `Common/Interfaces/{IEmailTransport.cs, IEmailSender.cs}`, `DependencyInjection.cs`
- `backend/src/ClubRecruitment.Application/Services/{ApplicationService,ScreeningService}.cs` — pass `ApplicationId`
- `backend/src/ClubRecruitment.Infrastructure/Email/{LoggingEmailTransport,AesGcmEmailContentProtector}.cs`, `DependencyInjection.cs`
- `backend/src/ClubRecruitment.API/Controllers/EmailDeliveriesController.cs`
- `backend/tests/ClubRecruitment.IntegrationTests/EmailDeliveryApiTests.cs` — 11 tests; `ScreeningApiTests.cs` — ApplicationId asserted
- `backend/http/t19-email-deliveries.http`

## 4. Verification Commands & Observed Results
```bash
# PostgreSQL 16 in a dedicated local container, throwaway database per test class. Not Neon.
dotnet build backend/ClubRecruitment.sln       # RED: test project did not compile (IEmailTransport missing)
dotnet test ... --filter EmailDelivery         # first run 1 failed (enum query binding, fixed); then 17 passed
dotnet build backend/ClubRecruitment.sln -c Release   # 0 warnings
dotnet test backend/ClubRecruitment.sln -c Release    # 257 passed
dotnet ef migrations has-pending-model-changes ...    # No changes
git diff --check                                      # clean
```
Mutations (each reverted): duplicate key still sending, unconditional retry claim, body stored in clear, provider error
thrown back, RECRUITER allowed to retry, ScreeningService not passing ApplicationId → all caught. An early state check in
retry survived: it duplicated the check made after a failed claim, so it was removed.

## 5. Human Review & Manual Corrections
- Removed the redundant early check found by mutation testing.
- `.http`: in Development every email is SENT (logging transport), so the FAILED → retry path is covered by tests only.
