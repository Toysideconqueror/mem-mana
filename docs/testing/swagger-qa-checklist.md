# Swagger QA Checklist — Các PR Nhạy Cảm Về Bảo Mật & Concurrency

Theo [kế hoạch 3 người đã chốt](../requirements/ke-hoach-nhom-chot.md), toàn bộ các PR thuộc **`T4, T5, T8, T9, T14–T18`** bắt buộc được chạy test thật trên **Swagger (`/swagger`)** trước khi merge.

> **Trạng thái hiện tại (2026-12-03):**
> - PR `#13` (P0), `#14` (T3), `#15` (T8 schema), `#16` (T8 submit), `#17` (T9 access token): **Đã merge vào `main`**.
> - PR `#18` (T5 Google Sign-In): Hưng đã viết xong code & unit test mock, đang chờ **T4 (Duy)** + **`Google__ClientId`** để mở lại và test Google thật.

---

## Chuẩn bị chung trước khi QA một PR
1. Xác nhận CI xanh (`Backend (.NET)`, `Frontend (Next.js)`, `ai-log-check`), có AI log trong `docs/ai-logs/`, và mô tả PR đủ **5 mục SRS**.
2. Nếu PR có migration: đọc trực tiếp file `Migrations/*_*.cs` xác nhận chỉ tạo đúng bảng/cột của task, không có seed data, không xóa cứng dữ liệu nghiệp vụ, và `dotnet ef migrations has-pending-model-changes` sạch.
3. Chạy local với PostgreSQL 16 (`ASPNETCORE_ENVIRONMENT=Development`, `Seed__DemoData=true`), mở `http://localhost:5000/swagger`. Dùng `POST /api/dev/login` để lấy JWT nhân sự trong môi trường dev (trừ khi đang test chính T5).

---

## T4 — Phân quyền nhân sự (`ClubUserPermission`)
- [ ] `SYSTEM_ADMIN` gọi `POST /api/admin/clubs/{clubId}/managers { email }` → `200/201`, tạo quyền `CLUB_MANAGER`.
- [ ] Tài khoản không phải `SYSTEM_ADMIN` gọi route admin → `403 SYSTEM_ADMIN_REQUIRED`.
- [ ] `CLUB_MANAGER` gọi `POST /api/clubs/{clubId}/staff { email, role }` với `RECRUITER` và `INTERVIEWER` trong đúng CLB mình → `200/201`.
- [ ] `CLUB_MANAGER` của CLB A thao tác trên CLB B (hoặc cố cấp `CLUB_MANAGER`/`SYSTEM_ADMIN`) → `403`.
- [ ] `CLUB_MANAGER` gọi `POST /api/staff-permissions/{id}/revoke` → ngay ở request kế tiếp dùng JWT cũ của nhân sự bị thu hồi, API quản trị trả `403 PERMISSION_REVOKED` (không chờ JWT hết hạn).

## T5 — Đăng nhập Google cho nhân sự (`POST /api/auth/google`)
- [ ] Chạy `tools/google-id-token-tester/index.html` trên `http://localhost:3000` với `Google__ClientId` thật.
- [ ] Gmail là `SYSTEM_ADMIN` hoặc có `ClubUserPermission` `ACTIVE` → `200 OK`, trả `{ accessToken, expiresAt, me }`; `GET /api/me` trả đúng `clubs/roles`.
- [ ] Gmail thuộc Test Users nhưng chưa cấp quyền trong DB → `403 ACCESS_NOT_GRANTED`, không tạo user trong `AspNetUsers`, không cấp JWT.
- [ ] ID token giả / hết hạn → `401 GOOGLE_TOKEN_INVALID`; khi server chưa đặt `Google__ClientId` → `503 GOOGLE_NOT_CONFIGURED`.
- [ ] Sau khi thu hồi quyền ở T4 → gọi lại `POST /api/auth/google` hoặc dùng JWT cũ đều bị chặn ngay lập tức.

## T8 & T9 — Nộp hồ sơ ứng viên & Token tra cứu *(PR #15–#17 đã merge — dùng để regression test)*
- [ ] `POST /api/public/campaigns/{id}/applications` chỉ nhận đúng **7 trường** (`fullName`, `studentId`, `major`, `semester`, `email`, `phoneNumber`, `facebookUrl`) + checkbox đồng ý; không có trường ngày sinh/giới tính/avatar/mật khẩu/khoa/lớp.
- [ ] Thiếu bất kỳ 1 trong 7 trường → `400` đúng format `{ code, message, details }`.
- [ ] Chưa tick checkbox đồng ý → `400 CONSENT_REQUIRED`.
- [ ] Nộp trùng `studentId` trong cùng campaign → `409 DUPLICATE_STUDENT_ID`.
- [ ] Đợt tuyển ở trạng thái `Draft` → `404 CAMPAIGN_NOT_FOUND` (ẩn khỏi public); đợt tuyển chưa đến giờ mở / đã đóng / đã hủy → `409 CAMPAIGN_CLOSED`.
- [ ] DB lưu đủ `ConsentVersion`, `ConsentText`, `ConsentedAt` (UTC).
- [ ] Email xác nhận (trong `dev-emails/` ở Dev hoặc inbox Resend) chứa link `/status#t=<token>`; log stdout của API **tuyệt đối không** in raw `<token>`.
- [ ] Bảng `ApplicationAccessTokens` chỉ lưu SHA-256 hash + `ExpiresAt`, không lưu raw token.
- [ ] `GET /api/public/my-application` kèm header `X-Access-Token: <token>` → `200 OK`, chỉ trả trạng thái ứng viên được xem, không có điểm/nhận xét/ghi chú nội bộ; thiếu/sai/hết hạn token → `401`.
- [ ] Không tồn tại endpoint public tra cứu hồ sơ bằng `studentId` hay `applicationId`.

## T14 — Ứng viên chọn ca phỏng vấn (Concurrency)
- [ ] Ứng viên chưa `PASS` V1 (hoặc V1 chưa công bố, hoặc quá `bookingDeadline`) gọi `GET/POST /api/public/my-application/slots|booking` → bị chặn (`400/403`).
- [ ] Tạo 1 ca có `Capacity = 1`, gửi **2 request song song** từ 2 ứng viên `PASS` khác nhau → đúng **1 request thành công (`200/201`)** và đúng **1 request nhận `409 SLOT_FULL`**.
- [ ] Gửi lặp cùng `idempotencyKey` từ cùng ứng viên → không tạo 2 booking `ACTIVE`, không trừ 2 chỗ.
- [ ] Kích hoạt Email #4 (xác nhận đặt ca); lỗi email không làm mất booking.

## T15 — Ứng viên đổi ca phỏng vấn & Lịch sử đổi ca
- [ ] Đổi sang ca đã đầy hoặc đã `CANCELLED` → trả lỗi (`409 SLOT_FULL` / `400`) và **giữ nguyên booking cũ đang `ACTIVE`**.
- [ ] Đổi sang ca hợp lệ → cập nhật atomic trong transaction, sức chứa ca cũ tăng lại +1, ca mới giảm -1.
- [ ] Bấm lặp cùng `idempotencyKey` → idempotent, không tạo bản ghi trùng.
- [ ] `GET /api/applications/{id}/booking-history` ghi đủ ca cũ, ca mới, thời gian (UTC), tác nhân; kích hoạt Email #4 (xác nhận đổi ca).

## T16 & T17 — Chấm điểm & Quyền xem nhận xét phỏng vấn
- [ ] `RECRUITER`/`CLUB_MANAGER` cấu hình tiêu chí (`min`, `max`); nhập điểm ngoài `[min, max]` → `400`.
- [ ] `INTERVIEWER` lưu `DRAFT` rồi `POST /api/evaluations/{id}/submit` sang `SUBMITTED`.
- [ ] `INTERVIEWER` B cố sửa/nộp phiếu của `INTERVIEWER` A → **`403 EVALUATION_FORBIDDEN`** (hoặc `403`).
- [ ] Sau khi T13 merge: `INTERVIEWER` gọi `GET /api/campaigns/{id}/applications` và `GET /api/applications/{id}` **chỉ thấy hồ sơ thuộc ca mình được phân công** (`403` với hồ sơ ca khác).
- [ ] `RECRUITER` chưa được cấp `EvaluationViewPermission` cho đợt tuyển gọi `GET /api/applications/{id}/evaluations` → `403`; sau khi `CLUB_MANAGER` cấp quyền → xem được; sau khi thu hồi → `403` ngay.
- [ ] `CLUB_MANAGER` chỉ xem được phiếu trong CLB mình quản lý (`403` với CLB khác).
- [ ] Ứng viên gọi `GET /api/public/my-application` (và mọi route `/api/public/*`) → **tuyệt đối không có điểm, tiêu chí hay ghi chú nội bộ**.

## T18 — Tổng hợp & Chốt kết quả Vòng 2 + Sửa sau công bố
- [ ] `GET /api/campaigns/{id}/interview-summary` tổng hợp từ các phiếu trong phạm vi được phép xem (dùng chung kiểm tra quyền T17), không tự động chốt `PASS/FAIL` theo điểm.
- [ ] `POST /api/campaigns/{id}/interview/publish` kích hoạt Email #5 (kết quả cuối); lỗi email không làm mất quyết định.
- [ ] Sửa kết quả V2 **sau khi đã công bố**:
  - `RECRUITER` hoặc `INTERVIEWER` gọi `PUT /api/applications/{id}/interview-result` → `403`.
  - `CLUB_MANAGER` gọi nhưng thiếu `reason` (hoặc chuỗi trắng) → `400`.
  - `CLUB_MANAGER` gọi với `reason` hợp lệ → `200`, tự động ghi 1 dòng mới vào `RoundResultHistory` (`OldDecision`, `NewDecision`, `Reason`, `ChangedBy`, `ChangedAt`), kiểm tra qua `GET /api/applications/{id}/result-history`.

