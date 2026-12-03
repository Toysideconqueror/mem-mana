# Tài liệu bàn giao ClubPass

Theo mục 7 "Checklist tài liệu bàn giao cuối dự án" trong [`requirements/ke-hoach-nhom-chot.md`](requirements/ke-hoach-nhom-chot.md). Trạng thái tính tới `main` sau PR #37 (2026-12-04).

| Thành phần | Nơi chạy | Ghi chú |
|---|---|---|
| Backend `backend/src/ClubPass.Api` (.NET 10, EF Core 10, PostgreSQL) | Render, service `clubpass-api` (Docker, free, Singapore) | Swagger: `/swagger`, health: `/health` |
| Database | Neon PostgreSQL | Migration chạy tay, xem mục 3 |
| Frontend `frontend` (Next.js 15) | Vercel, project `mem-mana` | Root Directory `frontend` |
| E2E `tests/e2e` (Playwright) | GitHub Actions | Chạy luồng 2 vòng trên API thật |

## 1. Các module backend

Kiến trúc một project: `Controller → Service → AppDbContext/Infrastructure → PostgreSQL`, mỗi nghiệp vụ một thư mục `Features/<Tên>/`. Lỗi trả về `{code, message, details}`, enum dạng `UPPER_SNAKE`, thời gian UTC. Quyền không bao giờ lấy từ frontend: JWT chỉ cho biết người gọi là ai, `Common/ClubAccessService` đọc lại quyền từ DB ở mỗi request (thu hồi có hiệu lực ngay request sau).

| Task | Module (`Features/…`) | API chính | Ghi chú |
|---|---|---|---|
| T1 | `Program.cs`, `Common/` | `GET /health` | Middleware lỗi chuẩn, UTC, Swagger, CORS, nén response |
| T2 | `Clubs` | `GET /api/public/clubs`, `GET /api/public/clubs/{slug}`, `POST /api/admin/clubs` | SYSTEM_ADMIN tạo CLB (trang `/staff/admin`, PR #39); slug tự tạo từ tên; chưa có sửa/ẩn CLB |
| T3 | `Staff` | `GET /api/me` | ASP.NET Core Identity, không mật khẩu |
| T5 | `Auth`, `Infrastructure/Google` | `POST /api/auth/google {idToken}` | Xác minh ID token Google; Gmail chưa cấp quyền → 403 `ACCESS_NOT_GRANTED`, đã thu hồi → 403 `PERMISSION_REVOKED`; JWT 60 phút |
| — | `Dev` | `POST /api/dev/login {email}` | Chỉ tồn tại khi `ASPNETCORE_ENVIRONMENT=Development` |
| T4 | `StaffPermissions` | `POST /api/admin/clubs/{clubId}/managers`, `GET/POST /api/clubs/{clubId}/staff`, `POST /api/staff-permissions/{id}/revoke` | SYSTEM_ADMIN cấp CLUB_MANAGER; CLUB_MANAGER cấp/thu hồi RECRUITER, INTERVIEWER |
| T6, T7 | `Campaigns` | `GET/POST /api/clubs/{clubId}/campaigns`, `GET/PUT /api/campaigns/{id}`, `POST …/publish`, `…/close`, `…/cancel`; public `GET /api/public/campaigns[?clubId=]`, `GET /api/public/campaigns/{id}` | Tự tạo 2 vòng SCREENING, INTERVIEW |
| T8 | `Applications` | `POST /api/public/campaigns/{id}/applications`, `GET /api/campaigns/{id}/applications[?search=]`, `GET /api/applications/{id}` | 7 trường + đồng ý; INTERVIEWER chỉ thấy hồ sơ ca mình được giao |
| T9 | `Applications` | `GET /api/public/my-application` (header `X-Access-Token`) | Token chỉ lưu hash; link dạng `/status#t=<token>` |
| T10, T11 | `Screening` | `PUT /api/applications/{id}/screening-result`, `POST /api/campaigns/{id}/screening/publish {bookingDeadline}` | Công bố V1 tạo InterviewInvitation cho PASS |
| T12 | `Slots` | `GET/POST /api/campaigns/{id}/slots`, `PUT /api/slots/{id}`, `POST /api/slots/{id}/cancel` | Hủy mềm |
| T13 | `Assignments` | `GET/POST /api/slots/{id}/assignments`, `POST /api/assignments/{id}/cancel`, `GET /api/me/schedule` | 409 `INTERVIEWER_TIME_CONFLICT` |
| T14, T15 | `Bookings` | `GET /api/public/my-application/slots`, `POST …/booking`, `POST …/booking/change`, `GET /api/applications/{id}/booking-history` | Khóa dòng chống vượt sức chứa, idempotencyKey |
| T16, T17 | `Evaluations` | `GET/POST /api/campaigns/{id}/criteria`, `PUT …/criteria/{criterionId}`, `GET/POST /api/applications/{id}/evaluations`, `PUT /api/evaluations/{id}`, `POST …/submit`, `GET/POST/DELETE /api/campaigns/{id}/evaluation-viewers` | Phiếu DRAFT/SUBMITTED; quyền xem phiếu cho RECRUITER |
| T18 | `InterviewResults` | `GET /api/campaigns/{id}/interview-summary`, `PUT /api/applications/{id}/interview-result`, `POST /api/campaigns/{id}/interview/publish`, `GET /api/applications/{id}/result-history` | Sửa sau công bố: chỉ CLUB_MANAGER, bắt buộc lý do, lưu lịch sử |
| T19 | `EmailDeliveries`, `Infrastructure/Email` | `GET /api/clubs/{clubId}/email-deliveries`, `POST /api/email-deliveries/{id}/retry` | Theo dõi 5 loại email, chống gửi trùng bằng IdempotencyKey; gửi qua Resend (HTTPS) |
| T21 | `Stats` | `GET /api/campaigns/{id}/stats` | Tính trực tiếp, không bảng snapshot |

5 email (`Infrastructure/Email/EmailSender.cs`, `EmailType`): xác nhận nộp hồ sơ (T8), mời chọn ca (T11), trượt V1 (T11), xác nhận đặt/đổi ca (T14/T15), kết quả cuối (T18). Lỗi gửi email không rollback nghiệp vụ; email lỗi được CLUB_MANAGER retry.

Hợp đồng API đầy đủ (mã lỗi từng API): mục 5 của `ke-hoach-nhom-chot.md` và Swagger. Bộ request mẫu: `backend/http/*.http`.

## 2. Danh sách migration (theo thứ tự)

Thư mục `backend/src/ClubPass.Api/Infrastructure/Persistence/Migrations/`. Không migration nào sửa bảng của migration trước (chỉ tạo bảng, index, khóa ngoại).

| # | Migration | Bảng tạo mới | Task |
|---|---|---|---|
| 1 | `20261203145811_AddClubs` | `Clubs` | T2 |
| 2 | `20261203145829_AddRecruitmentCampaigns` | `RecruitmentCampaigns`, `CampaignRounds` | T6 |
| 3 | `20261203150032_AddStaffAccounts` | `AspNetUsers`, `AspNetUserClaims`, `AspNetUserLogins`, `AspNetUserTokens` | T3, T5 |
| 4 | `20261203151232_AddApplications` | `Applications` | T8 |
| 5 | `20261203152234_AddApplicationAccessTokens` | `ApplicationAccessTokens` | T9 |
| 6 | `20261203162637_AddClubUserPermissions` | `ClubUserPermissions` | T4 |
| 7 | `20261203163705_AddInterviewSlots` | `InterviewSlots` | T12 |
| 8 | `20261203164852_AddRoundResults` | `RoundResults`, `RoundResultHistories` | T10, T18 |
| 9 | `20261203164930_AddInterviewInvitations` | `InterviewInvitations` | T11 |
| 10 | `20261203184107_AddInterviewAssignments` | `InterviewAssignments` | T13 |
| 11 | `20261203184114_AddEmailDeliveries` | `EmailDeliveries` | T19 |
| 12 | `20261203184647_AddInterviewBookings` | `InterviewBookings` | T14 |
| 13 | `20261203184654_AddBookingHistory` | `BookingHistories` | T15 |
| 14 | `20261203185832_AddInterviewEvaluations` | `EvaluationCriteria`, `InterviewEvaluations`, `EvaluationDetails` | T16 |
| 15 | `20261203185841_AddEvaluationViewPermissions` | `EvaluationViewPermissions` | T17 |

Quy tắc: không sửa tay `AppDbContextModelSnapshot.cs`; migration mới tạo bằng `dotnet ef migrations add <Tên>`; CI kiểm tra `dotnet ef migrations has-pending-model-changes`.

## 3. Chạy local và chạy migration thủ công

Yêu cầu: .NET 10 SDK, Node 20 + pnpm 9, Docker (PostgreSQL 16).

```bash
docker compose up -d postgres            # đặt POSTGRES_PORT=5433 nếu cổng 5432 đã bị chiếm

# Backend (Development: tự migrate khi Database__AutoMigrate=true, có /api/dev/login, có dữ liệu mẫu khi Seed__DemoData=true)
ConnectionStrings__DefaultConnection="Host=localhost;Port=5432;Database=clubpass;Username=postgres;Password=postgres" \
Database__AutoMigrate=true Seed__DemoData=true ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS=http://localhost:5000 \
  dotnet run --project backend/src/ClubPass.Api --no-launch-profile
# Swagger: http://localhost:5000/swagger

# Frontend (copy frontend/.env.example → frontend/.env.local; NEXT_PUBLIC_ENABLE_DEV_LOGIN=true để đăng nhập bằng email ở local)
pnpm --dir frontend install
NEXT_PUBLIC_API_URL=http://localhost:5000 pnpm --dir frontend dev   # http://localhost:3000

# Test
CLUBPASS_TEST_POSTGRES="Host=localhost;Port=5432;Username=postgres;Password=postgres" \
  dotnet test backend/ClubPass.sln --configuration Release
pnpm --dir frontend test
pnpm --dir tests/e2e exec playwright test two-round-flow.spec.ts
```

**Migration production (Neon):** API ở Production không bao giờ tự migrate. Sau mỗi lần merge có migration mới, trước khi dùng bản deploy:

```bash
dotnet tool restore --tool-manifest backend/dotnet-tools.json
cd backend
ConnectionStrings__DefaultConnection="Host=<endpoint>.neon.tech;Database=<db>;Username=<user>;Password=<password>;SSL Mode=Require" \
  dotnet ef database update --project src/ClubPass.Api
```

Không cài được `dotnet ef` thì sinh SQL rồi chạy trong SQL Editor của Neon (an toàn khi chạy lại):

```bash
dotnet ef migrations script --idempotent --project src/ClubPass.Api -o clubpass-migrate.sql
```

Dấu hiệu quên migrate: `/health` vẫn `ok` nhưng `/api/public/clubs` trả 500 `INTERNAL_ERROR`.

## 4. Cấu hình PostgreSQL, Google, Email

- Deploy Render + Neon + Vercel từng bước, biến môi trường và xử lý sự cố: [`deployment/deploy-runbook.md`](deployment/deploy-runbook.md).
- Tạo Google OAuth Client ID, Test Users, tài khoản Resend và bảng đầy đủ biến môi trường: [`deployment/google-email-setup.md`](deployment/google-email-setup.md).
- Checklist QA Swagger: [`testing/swagger-qa-checklist.md`](testing/swagger-qa-checklist.md).

Tóm tắt biến bắt buộc khi deploy:

| Nơi | Biến |
|---|---|
| Render | `ConnectionStrings__DefaultConnection`, `Jwt__Key` (Render tự sinh, giữ cố định), `Cors__AllowedOrigins`, `App__PublicWebUrl`, `Auth__SystemAdminEmails`, `Google__ClientId`, `Email__Provider=Resend`, `Email__FromEmail`, `Email__Resend__ApiKey` |
| Vercel | `NEXT_PUBLIC_API_URL`, `NEXT_PUBLIC_GOOGLE_CLIENT_ID` (cùng giá trị `Google__ClientId`; đổi xong phải Redeploy) |

`Jwt__Key` phải giữ cố định: nội dung email lưu để retry được mã hóa bằng khóa suy ra từ nó; đổi khóa thì email FAILED cũ không retry được (`EMAIL_CONTENT_UNAVAILABLE`) và mọi nhân sự bị đăng xuất.

## 5. Phần cần credential / quyền quản trị Google Workspace

| Việc | Ai cần làm | Hiện trạng |
|---|---|---|
| OAuth consent screen ở chế độ **Testing**: chỉ Gmail trong danh sách Test Users đăng nhập được (tối đa 100) | Chủ Google Cloud project | Đủ cho demo; thêm Gmail nhân sự vào Test Users |
| **OAuth Production verification** (bỏ giới hạn Test Users) | Chủ project, có thể cần quản trị Workspace nếu dùng domain trường/CLB | Chưa làm. Chỉ dùng scope `openid email profile` (không phải scope nhạy cảm) nên thường chỉ cần xác minh thương hiệu |
| Authorized JavaScript origins chứa domain Vercel | Chủ OAuth client | Phải khớp chính xác `https://<app>.vercel.app` |
| Gửi email từ domain riêng (Resend: bản ghi DNS SPF/DKIM) | Người quản lý DNS domain CLB | Chưa có domain thì dùng `onboarding@resend.dev`, chỉ gửi tới email chủ tài khoản Resend |
| Google Calendar/Meet (T20) | Quản trị Workspace (scope Calendar, service account hoặc OAuth có quyền ghi lịch) | Không triển khai, xem mục 6 |

## 6. Nghiệp vụ chưa triển khai

| Nghiệp vụ | Lý do | Cách làm hiện tại |
|---|---|---|
| T20 đồng bộ Google Calendar + tạo link Meet | Task có điều kiện (chỉ làm sau T14–T15, T19); cần scope Calendar và quyền Workspace chưa được cấp; hết thời gian | Ca phỏng vấn nhập tay địa điểm hoặc link Meet (T12) |
| Điểm danh phỏng vấn (có mặt/vắng) | Ngoài phạm vi kế hoạch đã chốt | T21 ghi rõ không có chỉ số tham gia/vắng |
| Sửa / ẩn CLB, đổi logo | Ngoài phạm vi kế hoạch; tạo CLB đã có (`POST /api/admin/clubs`, PR #39) | Sửa trực tiếp bảng `Clubs` (`IsActive = false` để ẩn khỏi trang công khai). Dữ liệu mẫu: `Seed__DemoData=true` |
| Xuất dữ liệu (Excel/CSV) | Không có trong hợp đồng API | Xem qua giao diện/Swagger |

Hạn chế đã biết (ghi nhận từ review, chưa sửa):
- Email đang `SENDING` mà server dừng đột ngột sẽ giữ trạng thái đó; retry chỉ nhận email `FAILED`.
- T18: sửa riêng ghi chú sau công bố bắt buộc lý do nhưng lý do không được ghi vào lịch sử (`RoundResultHistories` chỉ ghi khi đổi quyết định).
- Render free ngủ sau ~15 phút không có request; request đầu mất khoảng 20–60 giây.
- JWT nhân sự hết hạn sau 60 phút, không có refresh token: đăng nhập lại bằng Google.
