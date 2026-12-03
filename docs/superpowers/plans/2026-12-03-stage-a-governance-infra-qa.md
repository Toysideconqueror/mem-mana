# Stage A Governance, Infra Config, OAuth Helper, PR QA & M3 OpenAPI Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Hoàn thiện toàn bộ hạng mục Giai đoạn A của Thiên Ý (điều phối, cập nhật bộ quy tắc 3 người + PR template 5 mục theo SRS, `appsettings.Example.json` + tài liệu cấu hình Google OAuth/Brevo Email, trang HTML lấy Google ID token cho T5, quy trình review & test Swagger cho PR #15/#16/#17 và các PR bắt buộc T4/T5/T14–T18, cùng cổng chốt M3 sinh TypeScript types bằng `openapi-typescript`).

**Architecture:** Toàn bộ thay đổi tài liệu/cấu hình/công cụ nội bộ (Task 1–3) được gộp vào **1 PR duy nhất** (`chore/y-governance-env-oauth-helper`) tách từ `origin/main` (sau PR #13 P0 và #14 T3) để không tạo xung đột với backend của Hưng/Duy. Các thao tác tạo credential ngoài repo (Brevo, Google Cloud Console, Render/Vercel secrets, chốt mốc H0) được tách rõ thành Task 4 (Human Gate). Task 5 chuẩn hóa và chạy review + API/Swagger QA cho chuỗi PR đang mở `#15 → #16 → #17` (và lập checklist cho T4, T5, T14–T18). Task 6 chạy ở mốc M3 để đóng băng `/openapi/v1.json` và sinh `frontend/src/lib/api-types.ts`.

**Tech Stack:** Git/GitHub (`gh` CLI), ASP.NET Core `.NET 10` (`ClubPass.Api`, `/openapi/v1.json`, Swagger UI), PostgreSQL 16, Brevo Transactional Email HTTP API, Google Identity Services (GIS), Next.js 15 + TypeScript + `pnpm` + `openapi-typescript`.

**Spec:** `c:\Users\Toysi\Downloads\ke-hoach-nhom-chot.md` (sẽ được lưu bản chuẩn trong repo tại `docs/requirements/ke-hoach-nhom-chot.md` ở Task 1).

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
- **Email & Calendar:** Render free chặn SMTP → bắt buộc gửi qua HTTP API (đề xuất **Brevo**), dùng hộp thư chung CLB, ghi `EmailDelivery` có `IdempotencyKey`, lỗi gửi mail không rollback nghiệp vụ. T20 (Calendar/Meet) là có điều kiện — mặc định nhập link Meet thủ công ở T12; nếu chưa có Google Workspace credential thì chỉ giữ cấu hình mẫu trong `appsettings.Example.json`.
- **PR & AI Log:** Mô tả PR bắt buộc đủ 5 mục theo SRS; mọi PR đụng `backend/`, `frontend/`, `tests/`, `render.yaml`, `compose.yaml`, `.github/workflows/` bắt buộc kèm `docs/ai-logs/YYYY-MM-DD-<ten>-<chu-de>.md` để pass CI `ai-log-check`.

## Review Focus

1. **Nhánh local hiện tại bị cũ so với `origin/main`:** Workspace đang ở `feat/m1-ci-playwright-e2e` (chưa có `backend/src/ClubPass.Api/`). Nếu sửa trực tiếp trên nhánh này sẽ lệch/xung đột với P0 (#13) và T3 (#14). → **Pin tại Task 1, Step 1:** luôn tách nhánh mới `chore/y-governance-env-oauth-helper` trực tiếp từ `origin/main` và xác minh sự tồn tại của `backend/src/ClubPass.Api/Program.cs` trước khi sửa file.
2. **Hook `.githooks/pre-commit` chặn nhầm hoặc lọt secret trong file mẫu:** Hook chỉ bỏ qua file kết thúc bằng `*.example` (chữ thường), nên `appsettings.Example.json` và `docs/deployment/google-email-setup.md` vẫn bị quét regex (`AIza...`, `ghp_...`, `AKIA...`, `-----BEGIN ... PRIVATE KEY-----`). → **Pin tại Task 2, Step 4:** chỉ dùng placeholder tường minh (`REPLACE_WITH_...`), kiểm tra JSON hợp lệ và chạy thử kiểm tra hook `.githooks/pre-commit` trên toàn bộ file staged.
3. **Google Identity Services từ chối `file://` và CORS chặn port lạ ở trang HTML test T5:** Mở trực tiếp `tools/google-id-token-tester/index.html` bằng `file://` sẽ bị lỗi `origin_mismatch`, còn chạy trên port không nằm trong `Cors__AllowedOrigins` sẽ bị chặn khi gọi `POST /api/auth/google`. → **Pin tại Task 3, Step 2–3:** hiển thị banner cảnh báo ngay trên trang nếu `window.location.protocol === 'file:'`, hướng dẫn chạy bằng `http://localhost:3000` (đã có sẵn trong CORS & OAuth origins) và xử lý hiển thị đúng JSON lỗi `{ code, message, details }` cho cả 4xx/5xx và lỗi mạng/CORS.
4. **Chuỗi PR xếp chồng `#15 → #16 → #17` dễ sót lỗi migration hoặc lọt token vào log:** Các PR đang mở đều chồng lên nhau; merge sai thứ tự hoặc bỏ qua kiểm tra migration có thể làm hỏng `AppDbContextModelSnapshot.cs` trên Neon, hoặc lộ raw access token của T8/T9 ra console log. → **Pin tại Task 5, Step 2–4:** review từng PR theo đúng thứ tự `#15 → #16 → #17`, kiểm tra migration chỉ chứa đúng bảng mục tiêu (`AddApplications`, `AddApplicationAccessTokens`), chạy `dotnet ef migrations has-pending-model-changes`, chạy `dotnet test`, và kiểm tra log stdout không chứa raw token.
5. **Sai lệch OpenAPI/Swagger ở M3 làm hỏng kiểu TypeScript cho Frontend:** `ClubPass.Api` dùng `JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseUpper)` và dùng header `X-Access-Token` cho API ứng viên. Nếu `/openapi/v1.json` thiếu schema header hoặc enum không phải `UPPER_SNAKE_CASE`, `openapi-typescript` sẽ sinh sai type cho Giai đoạn B. → **Pin tại Task 6, Step 2–4:** kiểm tra `/openapi/v1.json` chứa đủ các route Mục 5, enum `UPPER_SNAKE_CASE` (`CLUB_MANAGER`, `SCREENING`, `INTERVIEW`), rồi chạy `pnpm --dir frontend lint && pnpm --dir frontend build` xác nhận type sinh ra biên dịch sạch.

---

## File Structure

| File | Action | Responsibility |
|---|---|---|
| `docs/requirements/ke-hoach-nhom-chot.md` | Create | Lưu bản kế hoạch 3 người đã chốt vào repo làm nguồn chuẩn cho toàn nhóm và AI |
| `AGENTS.md` | Modify | Bộ quy tắc trung tâm 3 thành viên (Hưng, Duy, Thiên Ý), kiến trúc `ClubPass.Api`, bảo mật, migration, PR SLA 30p, AI log |
| `CLAUDE.md` | Modify | Trỏ Claude Code sang `AGENTS.md` và `docs/requirements/ke-hoach-nhom-chot.md` bản 3 người |
| `.github/copilot-instructions.md` | Modify | Cập nhật hướng dẫn GitHub Copilot khớp kiến trúc `ClubPass.Api` 3 người |
| `.cursor/rules/clubpass.mdc` | Modify | Cập nhật Cursor rule khớp kiến trúc `ClubPass.Api` 3 người |
| `.github/pull_request_template.md` | Modify | Form PR đúng 5 mục kiểm tra theo SRS + mục AI log + checklist merge |
| `docs/ai-logs/TEMPLATE.md` | Modify | Cập nhật mục `Member` (Hưng / Duy / Thiên Ý) và đường dẫn plan mới |
| `backend/src/ClubPass.Api/appsettings.Example.json` | Create | File cấu hình mẫu đầy đủ (`App`, `ConnectionStrings`, `Jwt`, `Auth:Google`, `Email` Brevo, `Cors`, `Database`, `Seed`, `Swagger`, mẫu `GoogleCalendar` cho T20) |
| `.env.example` | Modify | Biến môi trường đầy đủ cho local Docker + API (Google OAuth + Brevo) + Frontend |
| `backend/.env.example` | Modify | Biến môi trường đầy đủ riêng cho chạy `ClubPass.Api` local |
| `frontend/.env.example` | Create | Biến môi trường Next.js (`NEXT_PUBLIC_API_URL`, `NEXT_PUBLIC_GOOGLE_CLIENT_ID`) |
| `render.yaml` | Modify | Bổ sung các biến `sync: false` cho Google OAuth (`Auth__Google__ClientId`), Email HTTP (`Email__Provider`, `Email__FromEmail`, `Email__FromName`, `Email__Brevo__ApiKey`) và `App__PublicWebUrl` |
| `docs/deployment/google-email-setup.md` | Create | Bảng ma trận biến môi trường + hướng dẫn từng bước cho Bước 3 (Brevo + hộp thư CLB), Bước 4 (Google OAuth Console), Bước 5 (nạp secret Render/Vercel) |
| `tools/google-id-token-tester/index.html` | Create | Trang HTML độc lập dùng Google Identity Services lấy Google ID token, giải mã payload preview, gọi thử `POST /api/auth/google` và `GET /api/me` cho QA T5 |
| `tools/google-id-token-tester/README.md` | Create | Hướng dẫn chạy local trên `http://localhost:3000` và quy trình test T5 (allowed, unpermitted, revoked Gmail) |
| `docs/ai-logs/2026-12-03-y-governance-env-oauth-helper.md` | Create | AI log bắt buộc cho PR #1 (do có sửa `render.yaml` và thêm file trong `backend/`) |
| `docs/testing/swagger-qa-checklist.md` | Create | Kịch bản QA Swagger chuẩn cho PR #15, #16, #17 và các PR bắt buộc T4, T5, T14–T18 |
| `docs/api/openapi.v1.json` | Create (M3) | Bản đóng băng OpenAPI v1 xuất từ `ClubPass.Api` tại mốc M3 |
| `frontend/package.json` | Modify (M3) | Thêm `openapi-typescript` (devDependency) và script `gen:api` |
| `frontend/src/lib/api-types.ts` | Create (M3) | TypeScript API types sinh tự động từ `docs/api/openapi.v1.json` |
| `docs/ai-logs/2026-12-03-y-m3-openapi-types.md` | Create (M3) | AI log cho PR chốt M3 OpenAPI + TypeScript types |

---

### Task 1: Chuẩn hóa Governance 3 người (`AGENTS.md`, `CLAUDE.md`, rules AI) & PR Template 5 mục theo SRS

**Files:**
- Create: `docs/requirements/ke-hoach-nhom-chot.md`
- Modify: `AGENTS.md`
- Modify: `CLAUDE.md`
- Modify: `.github/copilot-instructions.md`
- Modify: `.cursor/rules/clubpass.mdc`
- Modify: `.github/pull_request_template.md`
- Modify: `docs/ai-logs/TEMPLATE.md`

**Interfaces:**
- Consumes: `c:\Users\Toysi\Downloads\ke-hoach-nhom-chot.md`, nhánh `origin/main` (đã có P0 #13 và T3 #14).
- Produces: Nguồn sự thật thống nhất cho toàn bộ AI assistant và thành viên (tên nhánh, phân lane 3 người, tên vai trò `SYSTEM_ADMIN`/`CLUB_MANAGER`/`RECRUITER`/`INTERVIEWER`, form PR 5 mục SRS, chuẩn AI log).

- [ ] **Step 1: Tách nhánh mới từ `origin/main` và xác nhận cây code `ClubPass.Api`**

Run (PowerShell):
```powershell
git checkout -b chore/y-governance-env-oauth-helper origin/main
Test-Path backend/src/ClubPass.Api/Program.cs
```
Expected: Chuyển sang nhánh `chore/y-governance-env-oauth-helper` tại commit `86fc9b4` (hoặc mới hơn trên `origin/main`), và `Test-Path` trả `True`.

- [ ] **Step 2: Lưu bản kế hoạch chốt vào `docs/requirements/ke-hoach-nhom-chot.md`**

Copy nguyên văn `c:\Users\Toysi\Downloads\ke-hoach-nhom-chot.md` sang `docs/requirements/ke-hoach-nhom-chot.md` để mọi tài liệu trong repo tham chiếu bằng đường dẫn tương đối.

- [ ] **Step 3: Viết lại `AGENTS.md` theo chuẩn 3 người & kiến trúc `ClubPass.Api`**

Cập nhật đầy đủ 6 phần trong `AGENTS.md`:
1. **Project Context & Architecture:** `ClubPass` — `.NET 10` (`backend/src/ClubPass.Api/`, luồng `Controller → Service → DbContext/Infrastructure → PostgreSQL`, tổ chức theo `Features/<Feature>/`), `PostgreSQL 16`, `Next.js 15` (`frontend/`). Trỏ spec tới `docs/requirements/ke-hoach-nhom-chot.md`. 4 vai trò: `SYSTEM_ADMIN`, `CLUB_MANAGER`, `RECRUITER`, `INTERVIEWER`.
2. **3-Member Lane Ownership & Anti-Blocking Protocol:** Bảng lane 3 người (Hưng, Duy, Thiên Ý), cơ chế `Schema trước, API sau`, bảng hạn mở PR & SLA nhận thay 30 phút, cân tải động T18, phạm vi T20 có điều kiện (mặc định nhập link Meet thủ công).
3. **Non-Negotiable Engineering, DB & Security Rules:** JSON lỗi `{ code, message, details }`, UTC 100% (`Asia/Ho_Chi_Minh` hiển thị), không trả EF Entity trực tiếp, không auto-migrate ở Production, không xóa cứng (`Remove()`), không sửa tay `AppDbContextModelSnapshot.cs`, Google ID token (`Google.Apis.Auth`, scope `openid email profile`) + kiểm tra lại quyền DB qua `ClubAccessService` trên mọi request, T8 đúng 7 trường + checkbox audit, T9 token SHA-256 hash qua `/status#t=<token>` + `X-Access-Token` không log/không tra cứu MSSV, T14 khóa dòng chống vượt sức chứa (`409 SLOT_FULL`), T15 đổi ca atomic + `BookingHistory`, T17 bảo mật phiếu đánh giá & `EvaluationViewPermission`, T18 sửa sau công bố chỉ `CLUB_MANAGER` + bắt buộc `reason` → `RoundResultHistory`, T19 email qua HTTP API + `EmailDelivery` idempotency không rollback nghiệp vụ.
4. **Git, Branching & Migration Rules:** `chore/p0-foundation`, `feat/<hung|duy>-t<NN>-<chu-de>` (`-schema` cho PR schema), `feat/y-fe-<man-hinh>`, `chore/y-<chu-de>`. Quy trình xử lý xung đột `AppDbContextModelSnapshot.cs` (xóa migration local → rebase `main` → `dotnet ef migrations add` lại).
5. **Mandatory AI Usage Logging Protocol:** File `docs/ai-logs/YYYY-MM-DD-<ten>-<chu-de>.md` (hoặc `-t<NN>-<chu-de>.md`), khớp job CI `ai-log-check`.
6. **PR Review & Swagger QA Gate:** Squash merge sau CI xanh + ≥ 1 approval; PR bắt buộc Thiên Ý test thật qua Swagger trước khi merge: `T4, T5, T8, T9, T14–T18`.

- [ ] **Step 4: Đồng bộ `CLAUDE.md`, `.github/copilot-instructions.md`, `.cursor/rules/clubpass.mdc` và `docs/ai-logs/TEMPLATE.md`**

Xóa toàn bộ tham chiếu cũ tới "4-member", "An", "Clean Architecture", `ClubRecruitment.API`, `AppException`, `Applicant` role trong `UserRole`. Trỏ tất cả về `AGENTS.md` và `docs/requirements/ke-hoach-nhom-chot.md`. Trong `docs/ai-logs/TEMPLATE.md`, đổi dòng Member thành `Hưng / Duy / Thiên Ý` và Task Reference trỏ tới `T0–T21` trong `docs/requirements/ke-hoach-nhom-chot.md`.

- [ ] **Step 5: Viết lại `.github/pull_request_template.md` đúng 5 mục SRS**

Đảm bảo đủ chính xác 5 tiêu đề bắt buộc từ Mục 6 của `ke-hoach-nhom-chot.md`:
1. `## 1. Task đã hoàn thành`
2. `## 2. File chính thêm / sửa`
3. `## 3. Bảng và migration đã tạo + lý do` (kèm bảng Markdown `Migration | Bảng | Lý do` và checkbox xác nhận đã đọc file migration, không thừa bảng/cột)
4. `## 4. Cấu hình / credential còn thiếu`
5. `## 5. Cách test qua Swagger / UI`
Kèm phần `## AI Usage Audit` (`docs/ai-logs/...`) và checklist trước khi merge (CI xanh, `has-pending-model-changes` sạch, không có secret, không sửa tay `AppDbContextModelSnapshot.cs`, Swagger QA cho PR nhạy cảm).

- [ ] **Step 6: Xác minh không còn dấu vết kiến trúc 4 người cũ trong các file governance**

Run (PowerShell):
```powershell
Select-String -Path AGENTS.md,CLAUDE.md,.github/copilot-instructions.md,.cursor/rules/clubpass.mdc,.github/pull_request_template.md,docs/ai-logs/TEMPLATE.md -Pattern "ClubRecruitment|4-member|4 member|An \(|Lane A|Lane B|Lane C|AppException"
```
Expected: Không trả về kết quả nào (exit code 0, output rỗng).

- [ ] **Step 7: Commit Task 1**

```powershell
git add docs/requirements/ke-hoach-nhom-chot.md AGENTS.md CLAUDE.md .github/copilot-instructions.md .cursor/rules/clubpass.mdc .github/pull_request_template.md docs/ai-logs/TEMPLATE.md
git commit -m "docs(governance): update AGENTS/CLAUDE rules for 3-member SRS plan and 5-section PR template"
```

---

### Task 2: Lập `appsettings.Example.json`, Danh sách Biến Môi Trường & Hướng dẫn Từng Bước (Brevo Email + Google OAuth + Render/Vercel)

**Files:**
- Create: `backend/src/ClubPass.Api/appsettings.Example.json`
- Modify: `.env.example`
- Modify: `backend/.env.example`
- Create: `frontend/.env.example`
- Modify: `render.yaml`
- Create: `docs/deployment/google-email-setup.md`

**Interfaces:**
- Consumes: Các khóa cấu hình đã có trong `backend/src/ClubPass.Api/appsettings.json`, `Program.cs`, `render.yaml`, và nhánh PR #17 (`App:PublicWebUrl`, `App:AccessTokenDays`, `Email:DevOutputDirectory`).
- Produces: Hợp đồng khóa cấu hình thống nhất giữa Hưng (T5 `Auth:Google:ClientId`), Duy (T19 `Email:*`), Thiên Ý (Frontend `NEXT_PUBLIC_GOOGLE_CLIENT_ID`, `NEXT_PUBLIC_API_URL`) và hạ tầng Render/Vercel:
  - Backend Google OAuth: `Auth:Google:ClientId` (env: `Auth__Google__ClientId`)
  - Backend Email HTTP (Brevo mặc định): `Email:Provider` (`Logging` | `Brevo`), `Email:FromEmail`, `Email:FromName`, `Email:Brevo:ApiKey`, `Email:Brevo:BaseUrl` (`https://api.brevo.com/v3`), `Email:DevOutputDirectory` (env: `Email__Provider`, `Email__FromEmail`, `Email__FromName`, `Email__Brevo__ApiKey`)
  - Backend App URL: `App:TimeZone`, `App:PublicWebUrl`, `App:AccessTokenDays` (env: `App__PublicWebUrl`)
  - Backend T20 (mẫu có điều kiện): `GoogleCalendar:Enabled` (`false`), `GoogleCalendar:CalendarId`, `GoogleCalendar:ServiceAccountJsonBase64`
  - Frontend: `NEXT_PUBLIC_API_URL`, `NEXT_PUBLIC_GOOGLE_CLIENT_ID`

- [ ] **Step 1: Tạo `backend/src/ClubPass.Api/appsettings.Example.json`**

Tạo file JSON chuẩn (không có comment `//` để mọi JSON parser đọc trực tiếp được) chứa toàn bộ section thật của `ClubPass.Api`:
- `ConnectionStrings.DefaultConnection`: `"Host=localhost;Port=5432;Database=clubpass;Username=postgres;Password=postgres"`
- `App`: `TimeZone` (`"Asia/Ho_Chi_Minh"`), `PublicWebUrl` (`"http://localhost:3000"`), `AccessTokenDays` (`180`)
- `Jwt`: `Key` (`"REPLACE_WITH_AT_LEAST_32_BYTE_RANDOM_SECRET_KEY"`), `Issuer` (`"ClubPass"`), `Audience` (`"ClubPass"`), `ExpiryMinutes` (`60`)
- `Auth`: `SystemAdminEmails` (`"admin1@gmail.com,admin2@gmail.com"`), `Google.ClientId` (`"REPLACE_WITH_GOOGLE_OAUTH_WEB_CLIENT_ID.apps.googleusercontent.com"`)
- `Email`: `Provider` (`"Brevo"`), `FromEmail` (`"club-recruitment@example.com"`), `FromName` (`"ClubPass Recruitment"`), `DevOutputDirectory` (`"dev-emails"`), `Brevo.BaseUrl` (`"https://api.brevo.com/v3"`), `Brevo.ApiKey` (`"REPLACE_WITH_BREVO_API_KEY"`)
- `GoogleCalendar`: `Enabled` (`false`), `CalendarId` (`"REPLACE_IF_T20_ENABLED"`), `ServiceAccountJsonBase64` (`""`)
- `Cors.AllowedOrigins` (`"http://localhost:3000"`), `Database.AutoMigrate` (`false`), `Seed.DemoData` (`false`), `Swagger.Enabled` (`true`), `Logging`, `AllowedHosts` (`"*"`).

- [ ] **Step 2: Cập nhật `.env.example`, `backend/.env.example`, tạo `frontend/.env.example` và bổ sung `render.yaml`**

Đồng bộ 100% tên biến môi trường dùng dấu phân cách `__` (ASP.NET Core convention) khớp với Step 1:
- `backend/.env.example` và `.env.example`: cập nhật DB mặc định `Database=clubpass`, thêm `App__PublicWebUrl`, `Auth__Google__ClientId`, `Email__Provider`, `Email__FromEmail`, `Email__FromName`, `Email__Brevo__ApiKey`, `Seed__DemoData`, `Swagger__Enabled`, `NEXT_PUBLIC_GOOGLE_CLIENT_ID`.
- `frontend/.env.example`: `NEXT_PUBLIC_API_URL=http://localhost:5000` và `NEXT_PUBLIC_GOOGLE_CLIENT_ID=REPLACE_WITH_GOOGLE_OAUTH_WEB_CLIENT_ID.apps.googleusercontent.com`.
- `render.yaml`: giữ toàn bộ cấu hình hiện có, thêm các mục `sync: false` cho `App__PublicWebUrl`, `Auth__Google__ClientId`, `Email__Provider` (hoặc `value: Brevo` / `sync: false` để dễ chuyển `Logging` khi chưa có key → đặt `sync: false` kèm comment `# Brevo (or Logging when testing without provider)`), `Email__FromEmail`, `Email__FromName`, `Email__Brevo__ApiKey`.

- [ ] **Step 3: Viết tài liệu hướng dẫn từng bước `docs/deployment/google-email-setup.md`**

Gồm 4 mục rõ ràng, làm theo từng click chuột được ngay:
1. **Bảng ma trận biến môi trường đầy đủ** (Tên biến | Nơi cấu hình: Local BE / Local FE / Render / Vercel | Bắt buộc ở Task | Secret? | Giá trị mẫu). Ghi chú rõ `NEXT_PUBLIC_GOOGLE_CLIENT_ID` là public (không phải secret), còn `Email__Brevo__ApiKey`, `Jwt__Key`, `ConnectionStrings__DefaultConnection` tuyệt đối không commit.
2. **Hướng dẫn Bước 3 — Cấu hình Email HTTP với Brevo (đề xuất, thay thế SMTP bị chặn trên Render free):**
   - Tạo/chốt hộp thư chung CLB (ví dụ `fptu.clubpass.recruitment@gmail.com` hoặc email domain CLB), tuyệt đối không dùng Gmail cá nhân nhân viên.
   - Đăng ký Brevo (gói free 300 email/ngày, đủ dùng toàn bộ giai đoạn dev + demo).
   - Xác thực Sender (`Senders, Domains & Dedicated IPs → Senders → Add a sender`) bằng hộp thư chung CLB và click link xác nhận trong inbox.
   - Tạo API key (`SMTP & API → API Keys → Generate a new API key`, đặt tên `clubpass-render`). Copy ngay 1 lần và cất vào trình quản lý mật khẩu/Render.
   - Lệnh `curl` (PowerShell `Invoke-RestMethod`) gửi 1 email test trực tiếp tới `https://api.brevo.com/v3/smtp/email` để xác nhận inbox nhận được thư trước khi giao cho Duy làm T19.
3. **Hướng dẫn Bước 4 — Tạo Google OAuth 2.0 Client ID (Google Cloud Console):**
   - Tạo Project mới (`ClubPass`) trên Google Cloud Console.
   - Vào **Google Auth Platform / OAuth consent screen**: chọn **External**, điền App name (`ClubPass`), User support email (hộp thư chung CLB), Developer contact email.
   - **Scopes:** Chỉ thêm `openid`, `.../auth/userinfo.email`, `.../auth/userinfo.profile` (không thêm scope Gmail/Drive/Calendar khi chưa làm T20).
   - Giữ Publishing status ở chế độ **Testing**; vào **Audience / Test users** thêm toàn bộ: (a) Gmail 3 thành viên (Hưng, Duy, Thiên Ý), (b) tài khoản demo cho các vai trò (`CLUB_MANAGER`, `RECRUITER`, `INTERVIEWER`), (c) Gmail giảng viên / người chấm.
   - Vào **Clients / Credentials → Create OAuth client ID → Web application**:
     - **Authorized JavaScript origins:** `http://localhost:3000`, `https://<your-vercel-app>.vercel.app` (thêm `http://localhost:5500` nếu chạy HTML tester ở port khác).
     - **Authorized redirect URIs:** để trống (GIS ID Token flow dùng popup/callback JS, không cần redirect URI hoặc Client Secret).
   - Copy **Client ID** (`*.apps.googleusercontent.com`) gửi cho Hưng làm T5 (chỉ cần Client ID, **không** cần Client Secret).
4. **Hướng dẫn Bước 5 — Nạp Secret lên Render & Vercel:**
   - Render (`clubpass-api → Environment`): nhập `Auth__Google__ClientId`, `Email__Provider=Brevo`, `Email__FromEmail`, `Email__FromName`, `Email__Brevo__ApiKey`, `App__PublicWebUrl`.
   - Vercel (`Settings → Environment Variables`, áp dụng cho Production + Preview): nhập `NEXT_PUBLIC_API_URL`, `NEXT_PUBLIC_GOOGLE_CLIENT_ID`, sau đó bấm **Redeploy** vì biến `NEXT_PUBLIC_*` được đóng gói lúc build.

- [ ] **Step 4: Kiểm tra cú pháp JSON, không dính pattern secret trong `.githooks/pre-commit`, và đảm bảo Backend vẫn build xanh**

Run (PowerShell):
```powershell
Get-Content backend/src/ClubPass.Api/appsettings.Example.json -Raw | ConvertFrom-Json | Out-Null; "JSON OK"
Select-String -Path backend/src/ClubPass.Api/appsettings.Example.json,docs/deployment/google-email-setup.md,.env.example,backend/.env.example,frontend/.env.example,render.yaml -Pattern "-----BEGIN|ghp_|github_pat_|AIza|AKIA|xkeysib-[A-Za-z0-9]{20}"
dotnet build backend/ClubPass.sln --configuration Release
```
Expected: In `JSON OK`, `Select-String` không ra kết quả nào, và `dotnet build` thành công (0 errors).

- [ ] **Step 5: Commit Task 2**

```powershell
git add backend/src/ClubPass.Api/appsettings.Example.json .env.example backend/.env.example frontend/.env.example render.yaml docs/deployment/google-email-setup.md
git commit -m "chore(config): add appsettings.Example.json, env matrix, and Brevo/Google OAuth setup guide"
```

---

### Task 3: Tạo Trang HTML Nhỏ Lấy Google ID Token Test Đăng Nhập Thật Cho T5 + AI Log Cho PR #1

**Files:**
- Create: `tools/google-id-token-tester/index.html`
- Create: `tools/google-id-token-tester/README.md`
- Create: `docs/ai-logs/2026-12-03-y-governance-env-oauth-helper.md`

**Interfaces:**
- Consumes: Google Identity Services (`https://accounts.google.com/gsi/client`), API T5 `POST /api/auth/google { "idToken": string }` và T3 `GET /api/me` với header `Authorization: Bearer <token>`.
- Produces: Công cụ test local không cần build, giúp Thiên Ý & Hưng lấy Google ID token thật trong 5 giây và kiểm tra ngay cả 3 case bảo mật T5 (Gmail được cấp quyền, Gmail chưa cấp quyền, Gmail bị thu hồi quyền).

- [ ] **Step 1: Tạo `tools/google-id-token-tester/index.html`**

Trang HTML tự chứa (không phụ thuộc framework/bundler, chỉ nạp `<script src="https://accounts.google.com/gsi/client" async defer></script>`) gồm đúng các thành phần:
1. **Banner cảnh báo `file://`:** Nếu `window.location.protocol === 'file:'`, hiển thị thông báo đỏ hướng dẫn chạy qua HTTP (`npx serve tools/google-id-token-tester -l 3000` hoặc `python -m http.server 3000 --directory tools/google-id-token-tester`) vì Google Identity Services từ chối `file://`.
2. **Form cấu hình (lưu vào `localStorage`, không hardcode secret):**
   - `Google OAuth Client ID` (input text)
   - `API Base URL` (mặc định `http://localhost:5000`, cho đổi sang URL Render)
   - Nút **Khởi tạo nút Google Sign-In** gọi `google.accounts.id.initialize({ client_id, callback })` và `google.accounts.id.renderButton(...)`.
3. **Khu vực kết quả Google ID Token:**
   - `<textarea readonly>` chứa `response.credential` + nút **Copy ID Token** (dán thẳng vào Swagger `POST /api/auth/google`).
   - Khối **Decoded JWT Payload (chỉ để xem trước, backend mới xác minh chữ ký):** giải mã base64url phần payload để hiển thị `email`, `name`, `aud`, `email_verified`, `exp` (chuyển sang giờ local + đếm ngược hết hạn).
4. **Khu vực gọi thử API thật:**
   - Nút **Gọi `POST /api/auth/google`** gửi `{ idToken }` tới `${apiBaseUrl}/api/auth/google`, hiển thị HTTP status + JSON trả về (kể cả format lỗi `{ code, message, details }` hoặc hướng dẫn kiểm tra CORS nếu `fetch` ném `TypeError`).
   - Khi nhận được `accessToken` (hoặc `token` — hỗ trợ đọc `data.accessToken ?? data.token`), hiện nút **Copy Staff JWT (cho Swagger Authorize)** và nút **Gọi `GET /api/me`** kèm `Authorization: Bearer <jwt>` để xác minh tức thì khi cấp/thu hồi quyền ở T4.

- [ ] **Step 2: Tạo `tools/google-id-token-tester/README.md`**

Ghi ngắn gọn:
- Lệnh chạy local trên `http://localhost:3000` (trùng sẵn `Cors__AllowedOrigins` và Authorized JavaScript Origin trên Google Cloud Console).
- Quy trình 3 kịch bản test T5 bắt buộc:
  1. Gmail thuộc `Auth__SystemAdminEmails` hoặc có `ClubUserPermission` đang `ACTIVE` → `200 OK` + nhận JWT + `GET /api/me` trả đúng `clubs/roles`.
  2. Gmail có trong Test Users nhưng chưa được cấp quyền trong DB → `403` với mã lỗi chuẩn, không cấp JWT.
  3. Sau khi thu hồi quyền (`POST /api/staff-permissions/{id}/revoke`) → request `GET /api/me` hoặc API quản trị tiếp theo dùng JWT cũ bị chặn ngay lập tức.

- [ ] **Step 3: Kiểm tra nhanh HTML/JS không lỗi cú pháp và không chứa secret**

Run (PowerShell):
```powershell
node -e "const fs=require('fs'); const html=fs.readFileSync('tools/google-id-token-tester/index.html','utf8'); const m=html.match(/<script>([\s\S]*?)<\/script>/); if(!m) throw new Error('Missing inline script'); new Function(m[1]); console.log('Inline JS syntax OK');"
```
Expected: `Inline JS syntax OK`.

- [ ] **Step 4: Tạo AI log bắt buộc `docs/ai-logs/2026-12-03-y-governance-env-oauth-helper.md`**

Dùng mẫu `docs/ai-logs/TEMPLATE.md` vừa cập nhật ở Task 1, ghi đầy đủ các file đã thêm/sửa trong Task 1–3, các lệnh kiểm tra đã chạy và kết quả thực tế (để pass job `ai-log-check` trên GitHub Actions).

- [ ] **Step 5: Commit Task 3, kiểm tra `.githooks/pre-commit` và mở PR #1 để Thiên Ý đọc & merge**

Run (PowerShell):
```powershell
git add tools/google-id-token-tester/index.html tools/google-id-token-tester/README.md docs/ai-logs/2026-12-03-y-governance-env-oauth-helper.md
git commit -m "chore(qa): add Google ID token tester HTML page for T5 and AI log"
git status
```
Expected: Working tree clean, hook pre-commit pass, sẵn sàng `git push -u origin chore/y-governance-env-oauth-helper` và mở PR với đúng template 5 mục để Thiên Ý đọc và merge (lưu ý nếu `git push` HTTPS gặp lỗi chứng chỉ schannel trên máy Windows, xác nhận cấu hình `http.sslBackend` hoặc đẩy qua SSH/GitHub CLI).

---

### Task 4: Cổng Thao Tác Thủ Công (Thiên Ý ✋) — Chốt Brevo, Tạo Google OAuth Client ID, Nạp Secret & Chốt H0

**Files:** Không thay đổi file trong repo (thao tác trên bảng điều khiển ngoài).

**Interfaces:**
- Consumes: `docs/deployment/google-email-setup.md` (từ Task 2).
- Produces:
  1. Hộp thư chung CLB + Brevo verified sender + `Email__Brevo__ApiKey` (đã test gửi thử thành công).
  2. `Google OAuth Client ID` (`*.apps.googleusercontent.com`) chế độ Testing + đủ Test Users + đủ Origins → **gửi ngay cho Hưng làm T5**.
  3. Toàn bộ secret đã nạp trên Render (`clubpass-api`) và Vercel (`frontend`).
  4. Mốc giờ **H0** đã chốt để đặt lịch nhắc theo dõi SLA 30 phút cho bảng hạn mở PR.

- [ ] **Step 1 (✋): Chốt dịch vụ email (Brevo) & tạo hộp thư chung CLB**
  Làm theo Mục 2 trong `docs/deployment/google-email-setup.md`: xác thực Sender trên Brevo, tạo API key và chạy lệnh test gửi email xác nhận thành công.

- [ ] **Step 2 (✋): Tạo Google OAuth Client ID trên Google Cloud Console**
  Làm theo Mục 3 trong `docs/deployment/google-email-setup.md`: OAuth Consent Screen ở chế độ **Testing**, thêm đầy đủ Test Users (Gmail 3 thành viên + tài khoản demo + Gmail giảng viên), thêm Authorized JavaScript Origins (`http://localhost:3000` và URL Vercel). Gửi Client ID cho Hưng để triển khai T5.

- [ ] **Step 3 (✋): Nạp secret vào Render & Vercel**
  Làm theo Mục 4 trong `docs/deployment/google-email-setup.md`. Tuyệt đối không commit bất kỳ API key hay Client ID thật nào vào git (nếu cần chia sẻ Client ID trong nhóm thì gửi qua kênh chat nhóm, không ghi đè file example).

- [ ] **Step 4 (✋ + 🤖): Chốt mốc H0 & đặt lịch nhắc SLA mở PR**
  Thiên Ý cung cấp mốc giờ `H0` (ví dụ `2026-12-04 08:00 +07:00`). Sau khi có `H0`, tính chính xác các mốc nhắc + mốc quá hạn 30 phút theo bảng:
  - `T4` (Duy): hạn `H0 + 3.5h` → cảnh báo nhận thay (Hưng) tại `H0 + 4.0h`
  - `T12 schema` (Duy): hạn `H0 + 5.0h` → cảnh báo nhận thay (Hưng) tại `H0 + 5.5h`
  - `T8 schema` (Hưng): **đã mở PR #15** (chờ review/merge)
  - `T11 schema` (Duy): hạn `H0 + 6.5h` → cảnh báo nhận thay (Hưng) tại `H0 + 7.0h`
  - `T13` (Duy): hạn `H0 + 9.0h` → cảnh báo nhận thay (Hưng) tại `H0 + 9.5h`
  - `M3` (Hưng + Duy): hạn `H0 + 13.0h` → kích hoạt phương án giữ T19 bản gọn, bỏ T20, làm T21 song song FE.

---

### Task 5: Review Code & Test Swagger Cho PR #15, #16, #17 + Lập Checklist QA Cho T4, T5, T14–T18 (🤖 + ✋)

**Files:**
- Create: `docs/testing/swagger-qa-checklist.md` (có thể gộp vào PR #1 hoặc PR riêng `docs/y-swagger-qa-checklist`)

**Interfaces:**
- Consumes: Open PRs `#15` (`feat/hung-t08-schema`), `#16` (`feat/hung-t08-submit`), `#17` (`feat/hung-t09-access-token`), PostgreSQL local (Docker `postgres:16-alpine`), và Swagger UI tại `http://localhost:5000/swagger`.
- Produces: Báo cáo review chi tiết (Pass / Cần sửa) kèm kết quả chạy `dotnet test` + test API thật trên Swagger cho từng PR `#15 → #16 → #17` để Thiên Ý Approve & Squash Merge trên GitHub, cộng thêm checklist tái sử dụng cho T4, T5, T14–T18.

- [ ] **Step 1: Viết `docs/testing/swagger-qa-checklist.md` cho toàn bộ PR nhạy cảm (T4, T5, T8, T9, T14–T18)**

Gồm các ca test bắt buộc (input, HTTP status kỳ vọng, error code kỳ vọng, kiểm tra DB/log):
- **T4:** `SYSTEM_ADMIN` cấp `CLUB_MANAGER`; `CLUB_MANAGER` cấp/thu hồi `RECRUITER`/`INTERVIEWER` cùng CLB; chặn `CLUB_MANAGER` thao tác CLB khác (`403`); thu hồi quyền chặn ngay request kế tiếp.
- **T5:** Dùng `tools/google-id-token-tester/index.html` lấy ID token thật; Gmail chưa cấp quyền bị từ chối (`403`); Gmail có quyền nhận JWT + `GET /api/me` đúng CLB/role; thu hồi quyền → chặn ngay.
- **T8 (#15, #16):** Đúng 7 trường + checkbox (`ConsentVersion`, `ConsentText`, `ConsentedAt` UTC); thiếu bất kỳ trường nào → `400`; chưa tick checkbox → `400 CONSENT_REQUIRED`; trùng `StudentId` cùng campaign → `409 DUPLICATE_STUDENT_ID`; đợt chưa mở/đã đóng → `400/409 CAMPAIGN_CLOSED`; email xác nhận chứa link `/status#t=<token>`, log server không in token gốc.
- **T9 (#17):** `GET /api/public/my-application` với header `X-Access-Token` trả đúng trạng thái, không lộ điểm/nhận xét/ghi chú nội bộ; token sai/thiếu/hết hạn → `401`; không có endpoint tra cứu bằng MSSV; DB chỉ lưu hash SHA-256.
- **T14:** Chặn khi chưa PASS V1 hoặc quá hạn booking; bắn 2 request song song vào ca còn đúng 1 chỗ → đúng 1 thành công (`200/201`) và 1 nhận `409 SLOT_FULL`; gửi lặp cùng `idempotencyKey` không tạo 2 booking `ACTIVE`.
- **T15:** Đổi sang ca đầy/hủy → lỗi và giữ nguyên ca cũ; đổi thành công ghi `BookingHistory` (ca cũ, ca mới, thời gian, tác nhân) và kích hoạt email đổi ca.
- **T16–T17:** Chặn điểm ngoài `[min, max]`; `INTERVIEWER` sửa phiếu người khác → `403`; `INTERVIEWER` gọi API T8 chỉ thấy hồ sơ thuộc ca mình được giao; `RECRUITER` chưa có `EvaluationViewPermission` → `403`; link ứng viên không bao giờ lộ điểm/nhận xét.
- **T18:** Công bố V2 gửi Email #5; chỉ `CLUB_MANAGER` được sửa sau công bố, bắt buộc `reason` khác rỗng và ghi `RoundResultHistory`.

- [ ] **Step 2: Review code & test cục bộ PR #15 (`feat/hung-t08-schema`)**

Run (PowerShell):
```powershell
gh pr diff 15 --name-only
git checkout origin/feat/hung-t08-schema
dotnet build backend/ClubPass.sln --configuration Release
dotnet tool restore --tool-manifest backend/dotnet-tools.json
dotnet ef migrations has-pending-model-changes --project backend/src/ClubPass.Api --no-build --configuration Release
```
Kiểm tra thủ công trên diff commit cuối của #15:
- `Application.cs` chỉ có đúng 7 trường SRS + 4 trường audit (`ConsentVersion`, `ConsentText`, `ConsentedAt`, `SubmittedAt`), không có cột status hay trường bị cấm.
- Migration `AddApplications.cs` chỉ tạo bảng `Applications`, unique index `(CampaignId, StudentId)`, FK `Restrict`.
- Chạy test Postgres local:
```powershell
$env:CLUBPASS_TEST_POSTGRES="Host=localhost;Port=5432;Username=postgres;Password=postgres"
dotnet test backend/ClubPass.sln --no-build --configuration Release
```
Expected: Tất cả test PASS, `has-pending-model-changes` trả về không có pending changes.

- [ ] **Step 3: Review code & chạy test API/Swagger thật cho PR #16 (`feat/hung-t08-submit`) và PR #17 (`feat/hung-t09-access-token`)**

Kiểm tra riêng diff giữa `#15..#16` và `#16..#17`:
```powershell
git diff origin/feat/hung-t08-schema..origin/feat/hung-t08-submit --stat
git diff origin/feat/hung-t08-submit..origin/feat/hung-t09-access-token --stat
```
Chạy API local trên nhánh `#17` (chứa cả `#15` và `#16` ở chế độ Development + `Seed__DemoData=true`) và thực hiện bộ request thực tế (qua `Invoke-RestMethod` / Swagger `/swagger`):
1. Lấy danh sách đợt tuyển mở từ seed (hoặc DB) → kiểm tra `POST /api/public/campaigns/{id}/applications` hợp lệ → trả `201`, file HTML trong `backend/src/ClubPass.Api/dev-emails/` chứa `/status#t=<token>`, kiểm tra stdout log của `dotnet run` **không** chứa chuỗi `<token>`.
2. Nộp lại cùng `StudentId` → `409 DUPLICATE_STUDENT_ID`.
3. Nộp với `acceptedTerms: false` hoặc thiếu 1 trong 7 trường → `400` đúng format `{ code, message, details }`.
4. Gọi `GET /api/public/my-application` với header `X-Access-Token: <token>` → `200`, kiểm tra JSON chỉ chứa thông tin ứng viên được xem (không có field điểm/nhận xét nội bộ).
5. Gọi `GET /api/public/my-application` với token sai / thiếu header → `401`.
6. Kiểm tra DB bảng `ApplicationAccessTokens` không chứa chuỗi `<token>` gốc (chỉ lưu hash 64 ký tự hex SHA-256).

- [ ] **Step 4 (✋): Gửi báo cáo review cho Thiên Ý để Approve & Squash Merge theo đúng thứ tự `#15 → #16 → #17`**

Báo cáo tóm tắt từng PR: CI status, kết quả kiểm tra migration, kết quả test API thật, và lưu ý nếu `#16` / `#17` cần bấm "Update branch / rebase" trên GitHub sau khi `#15` được squash merge. Thiên Ý thực hiện thao tác Approve và Merge trên GitHub.

---

### Task 6: Cổng M3 — Chốt Swagger/OpenAPI & Sinh TypeScript Types Bằng `openapi-typescript` (🤖)

> **Precondition:** Thực hiện khi toàn bộ Backend M3 (`T0–T19, T21`) đã merge vào `main` và đã qua kiểm tra QA Swagger (Task 5).

**Files:**
- Create: `docs/api/openapi.v1.json`
- Modify: `frontend/package.json`
- Create: `frontend/src/lib/api-types.ts`
- Create: `docs/ai-logs/YYYY-MM-DD-y-m3-openapi-types.md`

**Interfaces:**
- Consumes: Endpoint `GET /openapi/v1.json` của `ClubPass.Api` trên `main` bản M3.
- Produces: File kiểu tĩnh `frontend/src/lib/api-types.ts` (`paths`, `components`, `operations`) để toàn bộ Giai đoạn B Frontend Next.js 15 dùng an toàn kiểu dữ liệu (type-safe fetch client).

- [ ] **Step 1: Tách nhánh mới từ `main` bản M3 và kiểm tra đầy đủ `/openapi/v1.json`**

Khởi động `ClubPass.Api` local ở Development, tải snapshot OpenAPI về `docs/api/openapi.v1.json`:
```powershell
git checkout -b chore/y-m3-openapi-types origin/main
Invoke-WebRequest -Uri "http://localhost:5000/openapi/v1.json" -OutFile "docs/api/openapi.v1.json"
```
Kiểm tra nhanh snapshot có đủ các nhóm route Mục 5 (`/api/public/clubs`, `/api/auth/google`, `/api/me`, `/api/public/campaigns`, `/api/public/my-application`, `/api/campaigns/{id}/stats`, `/api/clubs/{clubId}/email-deliveries`) và enum `UPPER_SNAKE_CASE` (`CLUB_MANAGER`, `SCREENING`, `INTERVIEW`):
```powershell
node -e "const doc=JSON.parse(require('fs').readFileSync('docs/api/openapi.v1.json','utf8')); const routes=Object.keys(doc.paths||{}); console.log('Route count:', routes.length); for (const r of ['/api/auth/google','/api/me','/api/public/my-application']) { if(!routes.includes(r)) throw new Error('Missing route: '+r); } console.log('Required routes OK');"
```
Expected: In `Route count: ...` và `Required routes OK`. (Nếu thiếu route hoặc thiếu header `X-Access-Token` trong OpenAPI document, báo ngay Hưng/Duy sửa annotation Controller trước khi sinh type).

- [ ] **Step 2: Cài `openapi-typescript` và thêm script `gen:api` vào `frontend/package.json`**

Run (PowerShell):
```powershell
pnpm --dir frontend add -D openapi-typescript
```
Thêm 2 script vào `frontend/package.json`:
- `"gen:api": "openapi-typescript ../docs/api/openapi.v1.json -o src/lib/api-types.ts"`
- `"gen:api:live": "openapi-typescript http://localhost:5000/openapi/v1.json -o src/lib/api-types.ts"`

- [ ] **Step 3: Sinh `frontend/src/lib/api-types.ts` và xác minh Frontend build/lint/test xanh**

Run (PowerShell):
```powershell
pnpm --dir frontend gen:api
pnpm --dir frontend lint
pnpm --dir frontend test
pnpm --dir frontend build
```
Expected: `frontend/src/lib/api-types.ts` được tạo ra (khác rỗng, chứa `export interface paths`), và cả 3 lệnh `lint`, `test`, `build` đều PASS (0 errors).

- [ ] **Step 4: Ghi AI log & Commit PR chốt M3**

Tạo `docs/ai-logs/YYYY-MM-DD-y-m3-openapi-types.md`, commit toàn bộ thay đổi (`docs/api/openapi.v1.json`, `frontend/package.json`, `frontend/pnpm-lock.yaml`, `frontend/src/lib/api-types.ts`, AI log) và mở PR chuẩn 5 mục SRS để chốt cổng chuyển sang Giai đoạn B (Frontend Next.js 15).
