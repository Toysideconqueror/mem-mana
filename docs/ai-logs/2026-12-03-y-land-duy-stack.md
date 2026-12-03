# AI Usage Log

- **Date:** 2026-12-03
- **Member:** Thiên Ý (với Claude Code)
- **Branch / PR:** `claude/project-thread-9hzkue` / PR gộp chuỗi #27–#32 của Duy
- **Task Reference:** T4, T6, T7, T10–T13, T19 trong `docs/requirements/ke-hoach-nhom-chot.md`
- **AI Tool & Model:** Claude Code

## 1. Prompt / Intent Summary
Xử lý chuỗi PR nối nhau của Duy (#27 → #32) chưa vào được `main`: giữ commit của Duy, đưa backend về lại
**1 project `ClubPass.Api`** theo `AGENTS.md` (Thiên Ý chốt, Hưng đã phản đối Clean Architecture ở #26), và sửa
các lỗi mà review đã yêu cầu ở #27, #29, #30, #32.

## 2. Key Architecture & Business Decisions
- **Kiến trúc:** bỏ 4 project `ClubRecruitment.{API,Application,Domain,Infrastructure}`. Code trước refactor được lấy
  lại nguyên trạng từ `406b712` (đỉnh chuỗi trước commit refactor `3e8aa27`); phần Duy viết sau refactor (T13, T6/T7,
  T19) được chuyển vào `Features/Assignments`, `Features/Campaigns`, `Features/EmailDeliveries`.
  Bỏ các interface chỉ có 1 cài đặt (`IAppDbContext`, `ICurrentUser`, `IDatabaseErrors`, `IJwtTokenService`,
  `IEmailContentProtector`); giữ `IEmailSender` (chốt từ P0) và `IEmailTransport` (2 cài đặt: Resend, log).
- **Migration:** không sửa tay snapshot. Xóa 2 migration T13/T19 của nhánh Clean Architecture (chưa từng chạy lên Neon
  vì chưa vào `main`), sinh lại bằng `dotnet ef migrations add AddInterviewAssignments` rồi `AddEmailDeliveries`.
  Phần `Up/Down` của 2 migration mới giống hệt bản của Duy (đã `diff`).
- **Sửa review:**
  - #27: `ClubAccessService` trả `403 PERMISSION_REVOKED` khi người gọi từng có đúng role đó trong CLB nhưng đã bị thu
    hồi (đúng `AGENTS.md` §3.4); chưa từng có quyền vẫn là `CLUB_PERMISSION_REQUIRED`.
  - #29: kiểm tra trùng giờ khi phân công và `GET /api/me/schedule` bỏ qua đợt tuyển `CANCELLED` và quyền `REVOKED`.
  - #30: đợt tuyển `PUBLISHED/CLOSED` sửa được tên/mô tả kể cả khi đã quá `CloseAt`; `openAt/closeAt` được bỏ trống
    hoặc gửi lại với độ chính xác millisecond. Kiểm tra quyền trước khi tra CLB ở `ListAsync`.
  - #32: thêm `ResendEmailTransport` (HTTP `POST /emails`, header `Idempotency-Key`), tự chọn khi
    `Email__Provider=Resend` và có API key thật; retry báo `EMAIL_ALREADY_SENT` trước khi giải mã nội dung; truy vấn
    `clubId` trong `SendAsync` không dùng token hủy của request.
- Hợp đồng API Mục 5 cập nhật cho T6, T13, T19.

## 3. Files Created / Modified
- `backend/src/ClubPass.Api/**` — khôi phục 1 project; thêm `Features/Assignments`, `Features/Campaigns/*Service|Controller|Requests|Responses`,
  `Features/EmailDeliveries`, `Infrastructure/Email/{EmailContentProtector,ResendEmailTransport}.cs`,
  `Infrastructure/Persistence/DatabaseErrors.cs`, 2 migration mới.
- `backend/tests/ClubPass.Api.Tests/**` — test của Duy chuyển namespace; thêm test cho từng lỗi review và `ResendEmailTransportTests`.
- `backend/ClubPass.sln`, `backend/Dockerfile`, `backend/README.md`, `.github/workflows/ci.yml`, `docs/deployment/*` — lấy lại bản trên `main`.
- `docs/requirements/ke-hoach-nhom-chot.md` — Mục 5 (T6, T13, T19).

## 4. Verification Commands & Observed Results
```bash
dotnet build backend/ClubPass.sln --configuration Release          # 0 Warning(s), 0 Error(s)
dotnet ef migrations has-pending-model-changes --project backend/src/ClubPass.Api --no-build --configuration Release
# No changes have been made to the model since the last migration.
CLUBPASS_TEST_POSTGRES='Host=localhost;Port=5432;Username=postgres;Password=postgres' dotnet test backend/ClubPass.sln
# Passed! Failed: 0, Passed: 268 (257 của chuỗi Duy + 11 test mới)
```

## 5. Human Review & Manual Corrections
- Thiên Ý chọn phương án "Quay về 1 project ClubPass.Api" trên thẻ quyết định.
- 2 test cũ (`RevokedManager_*`) đổi mã mong đợi từ `CLUB_PERMISSION_REQUIRED` sang `PERMISSION_REVOKED` cho đúng hợp đồng.
- Cần Thiên Ý test Swagger mục T4 trong `docs/testing/swagger-qa-checklist.md` (thu hồi quyền → `403 PERMISSION_REVOKED`).
