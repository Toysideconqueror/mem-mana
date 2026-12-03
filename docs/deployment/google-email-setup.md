# Hướng dẫn Cấu hình Email HTTP (Resend), Google OAuth & Biến Môi Trường

Tài liệu này là hướng dẫn từng bước cho **Bước 3 (Dịch vụ Email HTTP — đã chốt Resend)**, **Bước 4 (Google OAuth Client ID)** và **Bước 5 (Nạp secret lên Render & Vercel)** theo [kế hoạch 3 người đã chốt](../requirements/ke-hoach-nhom-chot.md).

> **Nguyên tắc bảo mật tuyệt đối:** Không bao giờ commit API key, mật khẩu DB, JWT key hay `.env` thật vào git. Repo chỉ lưu file mẫu [`backend/src/ClubRecruitment.API/appsettings.Example.json`](../../backend/src/ClubRecruitment.API/appsettings.Example.json), [`.env.example`](../../.env.example), [`backend/.env.example`](../../backend/.env.example), [`frontend/.env.example`](../../frontend/.env.example) và [`render.yaml`](../../render.yaml) (`sync: false`).

---

## 1. Danh sách biến môi trường đầy đủ

| Biến môi trường | Khóa trong `appsettings.Example.json` | Nơi cấu hình | Bắt buộc ở Task | Secret? | Giá trị mẫu / Ghi chú |
|---|---|---|---|---|---|
| `ConnectionStrings__DefaultConnection` | `ConnectionStrings:DefaultConnection` | Local BE, Render | P0 | **Có** | Neon Npgsql direct host + `SSL Mode=Require` |
| `Jwt__Key` | `Jwt:Key` | Render (auto-gen) | P0 | **Có** | Tối thiểu 32 bytes ngẫu nhiên (Dev tự sinh nếu trống) |
| `Jwt__Issuer` / `Jwt__Audience` | `Jwt:Issuer` / `Jwt:Audience` | Local BE, Render | P0 | Không | `ClubPass` |
| `Auth__SystemAdminEmails` | `Auth:SystemAdminEmails` | Local BE, Render | P0, T4 | Không | Danh sách Gmail admin, phân tách bằng dấu phẩy `,` |
| `Google__ClientId` | `Google:ClientId` | Local BE, Render | **T5** | Không *(không commit thật)* | `<id>.apps.googleusercontent.com` (xác minh `aud` trong Google ID token — khớp PR #18) |
| `App__PublicWebUrl` | `App:PublicWebUrl` | Local BE, Render | **T8, T9, T11** | Không | `http://localhost:3000` (local) / `https://<app>.vercel.app` (prod, không `/` cuối) |
| `App__TimeZone` | `App:TimeZone` | Local BE, Render | P0 | Không | `Asia/Ho_Chi_Minh` |
| `Email__Provider` | `Email:Provider` | Local BE, Render | **T19** | Không | `Logging` (local không gửi thật) hoặc `Resend` (production/staging) |
| `Email__FromEmail` | `Email:FromEmail` | Local BE, Render | **T19** | Không | `recruitment@<domain-da-verify>` (hoặc `onboarding@resend.dev` khi test sandbox) |
| `Email__FromName` | `Email:FromName` | Local BE, Render | **T19** | Không | `ClubPass Recruitment` |
| `Email__Resend__BaseUrl` | `Email:Resend:BaseUrl` | Local BE, Render | **T19** | Không | `https://api.resend.com` |
| `Email__Resend__ApiKey` | `Email:Resend:ApiKey` | Local BE, Render | **T19** | **Có** | API key tạo từ Resend (`API Keys → Create API Key`, quyền **Sending access**) |
| `Cors__AllowedOrigins` | `Cors:AllowedOrigins` | Local BE, Render | P0, M4 | Không | `http://localhost:3000` hoặc `https://<app>.vercel.app` |
| `Database__AutoMigrate` | `Database:AutoMigrate` | Chỉ Local Dev | P0 | Không | `true` ở Development; **không đặt** ở Production |
| `Seed__DemoData` | `Seed:DemoData` | Local Dev / Render | P0 | Không | `true` ở Dev; `false` ở Render (chỉ bật khi cần seed 2 CLB + 1 đợt mở) |
| `Swagger__Enabled` | `Swagger:Enabled` | Render | P0 | Không | `true` để mở `/swagger` và `/openapi/v1.json` |
| `GoogleCalendar__Enabled` | `GoogleCalendar:Enabled` | Local BE / Render | T20 *(có điều kiện)* | Không | Mặc định `false` (T12 dùng link Meet nhập thủ công) |
| `NEXT_PUBLIC_API_URL` | — | Local FE, Vercel | GĐ B | Không | `http://localhost:5000` hoặc `https://<render-api>.onrender.com` |
| `NEXT_PUBLIC_GOOGLE_CLIENT_ID` | — | Local FE, Vercel | GĐ B | Không | Giống hệt `Google__ClientId` (bắt buộc redeploy Vercel sau khi sửa) |

---

## 2. Bước 3 (✋) — Cấu hình dịch vụ Email HTTP với Resend (đã chốt)

> **Tại sao dùng HTTP API (Resend)?** Render gói Free chặn cổng SMTP (`25/465/587`). Resend gói Free cung cấp **3.000 email/tháng (100 email/ngày)** qua HTTPS (`POST https://api.resend.com/emails`), REST API cực gọn, hỗ trợ sẵn header `Idempotency-Key` khớp trực tiếp với bảng `EmailDelivery` ở T19.

> **Lưu ý quan trọng về tên miền (Domain) trên Resend:**
> - **Nếu CLB đã có tên miền riêng:** Xác thực domain (DNS DKIM/SPF) trong Resend → gửi được từ `recruitment@<domain-clb>` tới **mọi địa chỉ email ứng viên bất kỳ**.
> - **Nếu chưa có tên miền riêng (chế độ sandbox):** Dùng người gửi mặc định `onboarding@resend.dev`. Lưu ý Resend giới hạn địa chỉ này **chỉ gửi được tới chính email đăng ký tài khoản Resend** — hãy đăng ký tài khoản Resend bằng **hộp thư chung của CLB** (không dùng Gmail cá nhân) và dùng chính hộp thư chung đó làm email ứng viên khi chạy demo để nhận đủ cả 5 loại email thật!

1. **Tạo hộp thư chung của CLB** (ví dụ `clubpass.recruitment.fptu@gmail.com`). **Không** dùng Gmail cá nhân của bất kỳ thành viên nào.
2. **Tạo tài khoản Resend:**
   - Truy cập <https://resend.com/> → Sign up bằng **hộp thư chung của CLB** ở bước 1 → xác nhận email.
3. **Cấu hình địa chỉ gửi (`Email__FromEmail`):**
   - *Trường hợp có domain:* Vào **Domains → Add Domain** → thêm các bản ghi DNS (DKIM, SPF) theo hướng dẫn → chờ trạng thái **Verified** → đặt `Email__FromEmail = recruitment@<domain>`.
   - *Trường hợp chưa có domain (sandbox):* Đặt `Email__FromEmail = onboarding@resend.dev` (gửi nhận kiểm thử trực tiếp về hộp thư chung CLB đã đăng ký tài khoản Resend).
4. **Tạo API Key (chỉ cấp quyền gửi):**
   - Vào **API Keys → Create API Key**.
   - Name: `clubpass-render-prod`.
   - Permission: chọn **Sending access** (giới hạn tối thiểu, đúng nguyên tắc bảo mật).
   - Bấm **Add** → **copy ngay 1 lần** (Resend chỉ hiển thị 1 lần) và cất vào nơi bảo mật cá nhân / nạp thẳng lên Render ở Bước 5.
5. **Kiểm tra gửi email thật bằng PowerShell trước khi bàn giao cho Duy (T19):**
   ```powershell
   # Chạy tạm trong PowerShell, KHÔNG lưu API key vào file
   $apiKey = Read-Host "Nhap Resend API Key"
   $from = "ClubPass Recruitment <onboarding@resend.dev>"   # Hoặc địa chỉ thuộc domain đã verify
   $toEmail = "club-shared-inbox@gmail.com"                 # Phải trùng email tài khoản Resend nếu dùng onboarding@resend.dev

   $body = @{
     from = $from
     to = @($toEmail)
     subject = "[ClubPass] Resend HTTP API smoke test"
     html = "<p>Test gửi email qua Resend HTTP API thành công.</p>"
   } | ConvertTo-Json -Depth 4

   Invoke-RestMethod -Method Post `
     -Uri "https://api.resend.com/emails" `
     -ContentType "application/json; charset=utf-8" `
     -Headers @{
       "Authorization" = "Bearer $apiKey"
       "Idempotency-Key" = "smoke-test-resend-001"
     } `
     -Body ([System.Text.Encoding]::UTF8.GetBytes($body))
   ```
   - **Kết quả đạt:** Trả về JSON `{ "id": "..." }` và hộp thư `$toEmail` nhận được thư.
   - **Thông tin bàn giao cho Duy làm T19:** Endpoint `POST https://api.resend.com/emails`, header `Authorization: Bearer <Email:Resend:ApiKey>`, header `Idempotency-Key: <message.IdempotencyKey>`, JSON body `{ "from": "<FromName> <<FromEmail>>", "to": ["<To>"], "subject": "<Subject>", "html": "<HtmlBody>" }`.

---

## 3. Bước 4 (✋) — Tạo Google OAuth 2.0 Client ID trên Google Cloud Console

> **Lưu ý quan trọng cho T5:** ClubPass dùng **Google Identity Services (ID Token flow)** chỉ với scope `openid email profile`. Backend chỉ cần **`Google__ClientId`** để xác minh chữ ký và claim `aud` bằng `Google.Apis.Auth` — **không** cần Client Secret và **không** cần cấp quyền đọc Gmail/Drive/Calendar.

1. **Tạo Project trên Google Cloud Console:**
   - Truy cập <https://console.cloud.google.com/> → trình chuyển đổi Project góc trên trái → **New Project** → đặt tên `ClubPass` → **Create** → chọn Project `ClubPass`.
2. **Cấu hình Màn hình đồng ý (OAuth Consent Screen / Google Auth Platform):**
   - Vào **APIs & Services → OAuth consent screen** (hoặc **Google Auth Platform → Branding / Audience**).
   - Chọn **User Type: External** → **Create / Get Started**.
   - **App Information:**
     - App name: `ClubPass`
     - User support email: chọn hộp thư chung CLB (hoặc Gmail chủ project)
     - Developer contact email: Gmail điều phối (Thiên Ý)
   - **Scopes (Data Access):** Chỉ thêm đúng 3 scope không nhạy cảm:
     - `openid`
     - `.../auth/userinfo.email`
     - `.../auth/userinfo.profile`
   - **Publishing status:** Giữ nguyên ở chế độ **Testing** (không cần submit Google Verification).
3. **Thêm đầy đủ Test Users (bắt buộc ở chế độ Testing):**
   - Vào **Audience → Test users → Add users**, thêm toàn bộ:
     - Gmail của 3 thành viên: Hưng, Duy, Thiên Ý.
     - Các tài khoản Gmail demo cho từng vai trò (`SYSTEM_ADMIN`, `CLUB_MANAGER`, `RECRUITER`, `INTERVIEWER`, và 1 tài khoản chưa cấp quyền để test case bị từ chối `403 ACCESS_NOT_GRANTED`).
     - Gmail giảng viên / người chấm.
   - Bấm **Save**.
4. **Tạo OAuth 2.0 Web Client ID:**
   - Vào **Clients (hoặc Credentials) → Create Client / Create Credentials → OAuth client ID**.
   - Application type: **Web application**.
   - Name: `ClubPass Web (Local + Vercel)`.
   - **Authorized JavaScript origins** (thêm đầy đủ, **không** có dấu `/` ở cuối):
     - `http://localhost:3000` *(dùng cho cả Next.js local và trang HTML test T5)*
     - `https://<your-vercel-app>.vercel.app` *(địa chỉ Production của Vercel)*
     - *(Tùy chọn)* `http://localhost:5500` nếu muốn mở trang HTML test ở port khác.
   - **Authorized redirect URIs:** Để trống (GIS dùng popup/callback JavaScript trực tiếp).
   - Bấm **Create**.
5. **Gửi Client ID cho Hưng để làm T5:**
   - Copy giá trị **Client ID** (dạng `1234567890-xxxxxxxx.apps.googleusercontent.com`) gửi vào nhóm chat cho Hưng cấu hình `Google__ClientId` để test thật PR T5.
   - **Kiểm tra ngay với công cụ T5:** Xem hướng dẫn tại [`tools/google-id-token-tester/README.md`](../../tools/google-id-token-tester/README.md).

---

## 4. Bước 5 (✋) — Nạp Secret vào Render & Vercel (Tuyệt đối không commit)

### A. Trên Render (`clubpass-api → Environment`)
Thêm / cập nhật các biến sau và bấm **Save Changes** (Render tự redeploy):
- `Google__ClientId` = `<Google OAuth Client ID từ Bước 4>`
- `App__PublicWebUrl` = `https://<your-vercel-app>.vercel.app`
- `Email__Provider` = `Resend`
- `Email__FromEmail` = `<sender đã xác thực trên Resend hoặc onboarding@resend.dev>`
- `Email__FromName` = `ClubPass Recruitment`
- `Email__Resend__BaseUrl` = `https://api.resend.com` *(đã đặt sẵn trong `render.yaml`)*
- `Email__Resend__ApiKey` = `<Resend API key từ Bước 3>`
- Kiểm tra lại `Cors__AllowedOrigins` khớp chính xác `https://<your-vercel-app>.vercel.app` (không `/` cuối) và `Auth__SystemAdminEmails` có Gmail admin.

### B. Trên Vercel (`Project Settings → Environment Variables`)
Chọn phạm vi **Production** và **Preview**, thêm:
- `NEXT_PUBLIC_API_URL` = `https://<your-render-api>.onrender.com`
- `NEXT_PUBLIC_GOOGLE_CLIENT_ID` = `<Google OAuth Client ID từ Bước 4>`

Sau khi lưu, vào tab **Deployments → Redeploy** bản mới nhất vì Next.js nhúng biến `NEXT_PUBLIC_*` vào bundle tại thời điểm build.
