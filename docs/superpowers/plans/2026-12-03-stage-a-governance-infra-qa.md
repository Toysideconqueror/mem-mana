# Stage A Governance, Infra Config, OAuth Helper, PR QA & M3 OpenAPI Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.
>
> **Execution Rulings (2026-12-03):**
> - Thiên Ý đã chốt dịch vụ email HTTP là **Resend** (`Email:Provider = Resend`, `Email__Resend__ApiKey`, `Email__Resend__BaseUrl = https://api.resend.com`).
> - Đồng bộ khóa cấu hình Google OAuth thành **`Google__ClientId`** (`Google:ClientId`) để khớp 100% với PR `#18` (`feat(t05)`) của Hưng.
> - PR `#15` (T8 schema), `#16` (T8 submit) và `#17` (T9 access token) đã merge vào `main` (`4889ba2`).

**Goal:** Hoàn thiện toàn bộ hạng mục Giai đoạn A của Thiên Ý (điều phối, cập nhật bộ quy tắc 3 người + PR template 5 mục theo SRS, `appsettings.Example.json` + tài liệu cấu hình Google OAuth/Resend Email, trang HTML lấy Google ID token cho T5, checklist review & test Swagger cho các PR nhạy cảm `T4, T5, T8, T9, T14–T18`, cùng cổng chốt M3 sinh TypeScript types bằng `openapi-typescript`).

**Architecture:** Toàn bộ thay đổi tài liệu/cấu hình/công cụ nội bộ (Task 1–3 & Task 5 Step 1) được gộp vào **1 PR duy nhất** (`chore/y-governance-env-oauth-helper`) tách từ `origin/main` (sau PR `#17`) để không tạo xung đột với backend của Hưng/Duy. Các thao tác tạo credential ngoài repo (Resend, Google Cloud Console, Render/Vercel secrets, chốt mốc H0) được tách rõ thành Task 4 (Human Gate). Task 5 chuẩn hóa và vận hành Swagger QA cho các PR nhạy cảm (`T4, T5, T14–T18`). Task 6 chạy ở mốc M3 để đóng băng `/openapi/v1.json` và sinh `frontend/src/lib/api-types.ts`.

**Tech Stack:** Git/GitHub (`gh` CLI), ASP.NET Core `.NET 10` (`ClubPass.Api`, `/openapi/v1.json`, Swagger UI), PostgreSQL 16, Resend HTTP API, Google Identity Services (GIS), Next.js 15 + TypeScript + `pnpm` + `openapi-typescript`.

**Spec:** `docs/requirements/ke-hoach-nhom-chot.md`

## Global Constraints

- **Đội hình 3 thành viên (thay thế hoàn toàn bản 4 người cũ):**
  - **Hưng:** BE đường găng — P0 (T0–T2, schema T6), T3, T5, T8, T9, T14, T15, cập nhật lọc quyền T8 sau T13, T16, T17, T18, Deploy Render + Neon.
  - **Duy:** BE hỗ trợ — T4, T12, T10–T11, T13, T19 (`EmailDelivery` + retry), API T6–T7, T21, bộ test `.http` (cân tải động: nhận T18 nếu xong sớm).
  - **Thiên Ý:** Điều phối, hạ tầng Google/Email, Review & QA Swagger (GĐ A) → toàn bộ Frontend Next.js 15 (GĐ B, hoặc từ M2 nếu chọn phương án rút gọn 20h).
- **Kiến trúc Backend:** 1 project duy nhất `backend/src/ClubPass.Api/` theo luồng `Controller → Service → DbContext/Infrastructure → PostgreSQL`, chia theo `Features/<Feature>/` (gồm `<Feature>Controller.cs`, `<Feature>Service.cs`, Entity + `IEntityTypeConfiguration`, `Requests.cs`, `Responses.cs`). Không Clean Architecture nhiều tầng, không trả EF Entity trực tiếp.
- **4 vai trò nhân sự (JSON `UPPER_SNAKE_CASE`):** `SYSTEM_ADMIN`, `CLUB_MANAGER`, `RECRUITER`, `INTERVIEWER` (cùng ứng viên công khai/tra cứu bằng `X-Access-Token`).
- **Định dạng lỗi & thời gian:** JSON `{ "code": "ERROR_CODE", "message": "...", "details": ... }`; lưu DB 100% UTC (`timestamp with time zone`), chỉ đổi sang `Asia/Ho_Chi_Minh` khi hiển thị/gửi email.
- **Database Code-First & Bảo toàn dữ liệu:** 1 migration/task; tắt auto-migrate ở Production (chạy `dotnet ef database update` thủ công lên Neon); cấm xóa cứng (`Remove()`) dữ liệu nghiệp vụ (dùng trạng thái `CANCELLED`); không sửa tay `AppDbContextModelSnapshot.cs`.
- **Bảo mật bắt buộc:** Không commit secret/key thật (`.githooks/pre-commit` đang bật); Google Sign-In chỉ dùng scope `openid email profile` và kiểm tra lại quyền từ DB trên mỗi request qua `ClubAccessService`; T8 đúng 7 trường + checkbox lưu `ConsentVersion`/`ConsentText`/`ConsentedAt`; T9 token 32 bytes base64url chỉ lưu SHA-256 hash, gửi qua `/status#t=<token>` và header `X-Access-Token`, không ghi log, không tra cứu bằng MSSV; T17 ứng viên không bao giờ thấy điểm/nhận xét, `RECRUITER` chỉ xem trong phạm vi `EvaluationViewPermission`.
- **Email & Calendar:** Render free chặn SMTP → bắt buộc gửi qua HTTP API (đã chốt **Resend**), dùng hộp thư chung CLB, ghi `EmailDelivery` có `IdempotencyKey`, lỗi gửi mail không rollback nghiệp vụ. T20 (Calendar/Meet) là có điều kiện — mặc định nhập link Meet thủ công ở T12; nếu chưa có Google Workspace credential thì chỉ giữ cấu hình mẫu trong `appsettings.Example.json`.
- **PR & AI Log:** Mô tả PR bắt buộc đủ 5 mục theo SRS; mọi PR đụng `backend/`, `frontend/`, `tests/`, `render.yaml`, `compose.yaml`, `.github/workflows/` bắt buộc kèm `docs/ai-logs/YYYY-MM-DD-<ten>-<chu-de>.md` để pass CI `ai-log-check`.

## Review Focus

1. **Nhánh tách phải dựa trên `origin/main` mới nhất:** Luôn tách nhánh mới `chore/y-governance-env-oauth-helper` trực tiếp từ `origin/main` và xác minh sự tồn tại của `backend/src/ClubPass.Api/Program.cs` trước khi sửa file.
2. **Hook `.githooks/pre-commit` chặn nhầm hoặc lọt secret trong file mẫu:** Hook chỉ bỏ qua file kết thúc bằng `*.example` (chữ thường), nên `appsettings.Example.json` và `docs/deployment/google-email-setup.md` vẫn bị quét regex. → **Pin tại Task 2:** chỉ dùng placeholder tường minh (`REPLACE_WITH_...`), kiểm tra JSON hợp lệ và chạy kiểm tra trên toàn bộ file staged.
3. **Google Identity Services từ chối `file://` và CORS chặn port lạ ở trang HTML test T5:** → **Pin tại Task 3:** hiển thị banner cảnh báo ngay trên trang nếu `window.location.protocol === 'file:'`, hướng dẫn chạy bằng `http://localhost:3000`, reset state phiên cũ khi đổi tài khoản Google, có fallback copy clipboard và hiển thị rõ JSON lỗi `{ code, message, details }`.
4. **Hợp đồng biến môi trường nhất quán giữa local, `render.yaml`, và BE T5/T19:** → **Pin tại Task 2 & Task 4:** dùng thống nhất `Google__ClientId`, `Email__Provider`, `Email__FromEmail`, `Email__FromName`, `Email__Resend__BaseUrl`, `Email__Resend__ApiKey`, `App__PublicWebUrl`, `NEXT_PUBLIC_API_URL`, `NEXT_PUBLIC_GOOGLE_CLIENT_ID`.
5. **Sai lệch OpenAPI/Swagger ở M3 làm hỏng kiểu TypeScript cho Frontend:** → **Pin tại Task 6:** kiểm tra `/openapi/v1.json` chứa đủ các route Mục 5, enum `UPPER_SNAKE_CASE` (`CLUB_MANAGER`, `SCREENING`, `INTERVIEW`), rồi chạy `pnpm --dir frontend lint && pnpm --dir frontend build` xác nhận type sinh ra biên dịch sạch.

---

## File Structure

| File | Action | Responsibility |
|---|---|---|
| `docs/requirements/ke-hoach-nhom-chot.md` | Create | Lưu bản kế hoạch 3 người đã chốt vào repo làm nguồn chuẩn cho toàn nhóm và AI |
| `AGENTS.md` | Modify | Bộ quy tắc trung tâm 3 thành viên (Hưng, Duy, Thiên Ý), kiến trúc `ClubPass.Api`, Resend, `Google__ClientId`, bảo mật, migration, PR SLA 30p, AI log |
| `CLAUDE.md` | Modify | Trỏ Claude Code sang `AGENTS.md` và `docs/requirements/ke-hoach-nhom-chot.md` bản 3 người |
| `.github/copilot-instructions.md` | Modify | Cập nhật hướng dẫn GitHub Copilot khớp kiến trúc `ClubPass.Api` 3 người |
| `.cursor/rules/clubpass.mdc` | Modify | Cập nhật Cursor rule khớp kiến trúc `ClubPass.Api` 3 người |
| `.github/pull_request_template.md` | Modify | Form PR đúng 5 mục kiểm tra theo SRS + mục AI log + checklist merge |
| `docs/ai-logs/TEMPLATE.md` | Modify | Cập nhật mục `Member` (Hưng / Duy / Thiên Ý) và đường dẫn plan mới |
| `backend/src/ClubPass.Api/appsettings.Example.json` | Create | File cấu hình mẫu đầy đủ (`App`, `ConnectionStrings`, `Jwt`, `Auth`, `Google`, `Email` Resend, `Cors`, `Database`, `Seed`, `Swagger`, mẫu `GoogleCalendar` cho T20) |
| `.env.example` | Modify | Biến môi trường đầy đủ cho local Docker + API (`Google__ClientId` + Resend) + Frontend |
| `backend/.env.example` | Modify | Biến môi trường đầy đủ riêng cho chạy `ClubPass.Api` local |
| `frontend/.env.example` | Modify | Biến môi trường Next.js (`NEXT_PUBLIC_API_URL`, `NEXT_PUBLIC_GOOGLE_CLIENT_ID`) |
| `render.yaml` | Modify | Bổ sung các biến cho Google OAuth (`Google__ClientId`), Email HTTP Resend (`Email__Provider`, `Email__FromEmail`, `Email__FromName`, `Email__Resend__BaseUrl`, `Email__Resend__ApiKey`) và `App__PublicWebUrl` |
| `docs/deployment/google-email-setup.md` | Create | Bảng ma trận biến môi trường + hướng dẫn từng bước cho Bước 3 (Resend + hộp thư CLB), Bước 4 (Google OAuth Console), Bước 5 (nạp secret Render/Vercel) |
| `tools/google-id-token-tester/index.html` | Create | Trang HTML độc lập dùng Google Identity Services lấy Google ID token, giải mã payload preview, gọi thử `POST /api/auth/google` và `GET /api/me` cho QA T5 |
| `tools/google-id-token-tester/README.md` | Create | Hướng dẫn chạy local trên `http://localhost:3000` và quy trình test T5 (allowed, unpermitted, revoked Gmail) |
| `docs/testing/swagger-qa-checklist.md` | Create | Kịch bản QA Swagger chuẩn cho các PR bắt buộc `T4, T5, T8, T9, T14–T18` |
| `docs/ai-logs/2026-12-03-y-governance-env-oauth-helper.md` | Create | AI log bắt buộc cho PR #1 |
| `docs/api/openapi.v1.json` | Create (M3) | Bản đóng băng OpenAPI v1 xuất từ `ClubPass.Api` tại mốc M3 |
| `frontend/package.json` | Modify (M3) | Thêm `openapi-typescript` (devDependency) và script `gen:api` |
| `frontend/src/lib/api-types.ts` | Create (M3) | TypeScript API types sinh tự động từ `docs/api/openapi.v1.json` |
| `docs/ai-logs/YYYY-MM-DD-y-m3-openapi-types.md` | Create (M3) | AI log cho PR chốt M3 OpenAPI + TypeScript types |

---

### Task 1: Chuẩn hóa Governance 3 người (`AGENTS.md`, `CLAUDE.md`, rules AI) & PR Template 5 mục theo SRS

**Status:** Hoàn thành (`57a8a95`, cập nhật Resend + `Google__ClientId` trong `78fe54a`).

- [x] Tách nhánh mới từ `origin/main` và lưu `docs/requirements/ke-hoach-nhom-chot.md`.
- [x] Viết lại `AGENTS.md`, `CLAUDE.md`, `.github/copilot-instructions.md`, `.cursor/rules/clubpass.mdc`, `.github/pull_request_template.md`, `docs/ai-logs/TEMPLATE.md`.

---

### Task 2: Lập `appsettings.Example.json`, Danh sách Biến Môi Trường & Hướng dẫn Từng Bước (Resend Email + Google OAuth + Render/Vercel)

**Status:** Hoàn thành (`78fe54a` + bản vá review).

- **Hợp đồng khóa cấu hình thống nhất:**
  - Backend Google OAuth: `Google:ClientId` (env: `Google__ClientId`)
  - Backend Email HTTP (Resend): `Email:Provider` (`Logging` | `Resend`), `Email:FromEmail`, `Email:FromName`, `Email:Resend:BaseUrl` (`https://api.resend.com`), `Email:Resend:ApiKey`, `Email:DevOutputDirectory`
  - Backend App URL: `App:TimeZone`, `App:PublicWebUrl`, `App:AccessTokenDays`
  - Backend T20 (mẫu có điều kiện): `GoogleCalendar:Enabled` (`false`), `GoogleCalendar:CalendarId`, `GoogleCalendar:ServiceAccountJsonBase64`
  - Frontend: `NEXT_PUBLIC_API_URL`, `NEXT_PUBLIC_GOOGLE_CLIENT_ID`

- [x] Tạo `backend/src/ClubPass.Api/appsettings.Example.json`.
- [x] Đồng bộ `.env.example`, `backend/.env.example`, `frontend/.env.example`, `render.yaml`.
- [x] Viết `docs/deployment/google-email-setup.md` (Resend + Google OAuth + Render/Vercel).

---

### Task 3: Tạo Trang HTML Nhỏ Lấy Google ID Token Test Đăng Nhập Thật Cho T5 + AI Log Cho PR #1

**Status:** Hoàn thành (`78fe54a` + bản vá review).

- [x] Tạo `tools/google-id-token-tester/index.html` và `tools/google-id-token-tester/README.md`.
- [x] Tạo AI log `docs/ai-logs/2026-12-03-y-governance-env-oauth-helper.md`.

---

### Task 4: Cổng Thao Tác Thủ Công (Thiên Ý ✋) — Resend, Google OAuth Client ID, Nạp Secret & Chốt H0

**Files:** Không thay đổi file trong repo (thao tác trên bảng điều khiển ngoài).

**Interfaces:**
- Consumes: `docs/deployment/google-email-setup.md` (từ Task 2).
- Produces:
  1. Hộp thư chung CLB + tài khoản Resend + `Email__Resend__ApiKey` (đã test gửi thử thành công).
  2. `Google__ClientId` (`*.apps.googleusercontent.com`) chế độ Testing + đủ Test Users + đủ Origins → **gửi ngay cho Hưng test thật T5**.
  3. Toàn bộ secret đã nạp trên Render (`clubpass-api`) và Vercel (`frontend`).
  4. Mốc giờ **H0** đã chốt để đặt lịch nhắc theo dõi SLA 30 phút cho bảng hạn mở PR.

- [ ] **Step 1 (✋): Tạo hộp thư chung CLB & Resend API key**
  Làm theo Mục 2 trong `docs/deployment/google-email-setup.md`: đăng ký Resend bằng hộp thư chung CLB, xác thực domain (nếu có) hoặc dùng sandbox `onboarding@resend.dev`, tạo API key quyền **Sending access**, chạy lệnh PowerShell smoke test xác nhận nhận được thư.

- [ ] **Step 2 (✋): Tạo Google OAuth Client ID trên Google Cloud Console**
  Làm theo Mục 3 trong `docs/deployment/google-email-setup.md`: OAuth Consent Screen ở chế độ **Testing**, scopes `openid email profile`, thêm đầy đủ Test Users (Gmail 3 thành viên + tài khoản demo + Gmail giảng viên), thêm Authorized JavaScript Origins (`http://localhost:3000` và URL Vercel). Gửi `Google__ClientId` cho Hưng test thật T5.

- [ ] **Step 3 (✋): Nạp secret vào Render & Vercel**
  Làm theo Mục 4 trong `docs/deployment/google-email-setup.md`. Tuyệt đối không commit bất kỳ API key hay secret nào vào git.

- [ ] **Step 4 (✋ + 🤖): Chốt mốc H0 & đặt lịch nhắc SLA mở PR**
  Thiên Ý cung cấp mốc giờ `H0` để theo dõi bảng hạn mở PR (quá 30 phút kích hoạt người nhận thay):
  - `T4` (Duy): hạn `H0 + 3.5h` → nhận thay (Hưng) tại `H0 + 4.0h`
  - `T12 schema` (Duy): hạn `H0 + 5.0h` → nhận thay (Hưng) tại `H0 + 5.5h`
  - `T8 schema` / `T8` / `T9` (Hưng): **đã merge (`#15`, `#16`, `#17`)**
  - `T11 schema` (Duy): hạn `H0 + 6.5h` → nhận thay (Hưng) tại `H0 + 7.0h`
  - `T13` (Duy): hạn `H0 + 9.0h` → nhận thay (Hưng) tại `H0 + 9.5h`
  - `M3` (Hưng + Duy): hạn `H0 + 13.0h` → phương án dự phòng giữ T19 gọn, bỏ T20, làm T21 song song FE.

---

### Task 5: Review Code & Test Swagger Cho Các PR Nhạy Cảm (`T4, T5, T8, T9, T14–T18`) (🤖 + ✋)

**Files:**
- Create: `docs/testing/swagger-qa-checklist.md` *(đã hoàn thành trong PR #1)*

- [x] **Step 1:** Lập `docs/testing/swagger-qa-checklist.md` chuẩn cho toàn bộ `T4, T5, T8, T9, T14–T18`.
- [x] **Step 2:** PR `#15` (T8 schema), `#16` (T8 submit), `#17` (T9 access token) đã merge vào `main` (`4889ba2`).
- [ ] **Step 3 (🤖 + ✋ — khi PR mới mở):** Chạy review code + Swagger QA theo `docs/testing/swagger-qa-checklist.md` cho `T4`, `T5` (dùng `tools/google-id-token-tester/index.html` sau khi có `Google__ClientId`), và `T14–T18`; Thiên Ý Approve & Squash Merge trên GitHub.

---

### Task 6: Cổng M3 — Chốt Swagger/OpenAPI & Sinh TypeScript Types Bằng `openapi-typescript` (🤖)

> **Precondition:** Thực hiện khi toàn bộ Backend M3 (`T0–T19, T21`) đã merge vào `main` và qua kiểm tra QA Swagger (Task 5).

**Files:**
- Create: `docs/api/openapi.v1.json`
- Modify: `frontend/package.json`
- Create: `frontend/src/lib/api-types.ts`
- Create: `docs/ai-logs/YYYY-MM-DD-y-m3-openapi-types.md`

- [ ] **Step 1:** Khởi động `ClubPass.Api` local trên `main` bản M3, tải `/openapi/v1.json` về `docs/api/openapi.v1.json` và xác nhận đủ route Mục 5 + enum `UPPER_SNAKE_CASE`.
- [ ] **Step 2:** Cài `pnpm --dir frontend add -D openapi-typescript`, thêm script `gen:api` và `gen:api:live` vào `frontend/package.json`.
- [ ] **Step 3:** Chạy `pnpm --dir frontend gen:api`, sau đó chạy `pnpm --dir frontend lint && pnpm --dir frontend test && pnpm --dir frontend build` (0 errors).
- [ ] **Step 4:** Ghi AI log & mở PR chốt cổng M3 để bước sang Giai đoạn B (Frontend Next.js 15).
