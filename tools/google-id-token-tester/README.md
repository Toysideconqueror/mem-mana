# ClubPass — Google ID Token Tester (QA T5)

Trang HTML nhỏ dùng Google Identity Services để lấy **Google ID Token thật** (chỉ scope `openid email profile`), kiểm thử `POST /api/auth/google` (T5) và `GET /api/me` (T3/T4) trước khi có Frontend Next.js 15.

## 1. Chạy local trên `http://localhost:3000`

> Không mở file bằng `file://` vì Google OAuth từ chối origin `file://`. Chạy trên cổng `3000` để trùng sẵn với `Cors__AllowedOrigins` và **Authorized JavaScript origins** trên Google Cloud Console.

```powershell
# Cách 1: dùng npx (Node.js)
npx serve tools/google-id-token-tester -l 3000

# Cách 2: dùng Python 3
python -m http.server 3000 --directory tools/google-id-token-tester
```

Mở trình duyệt tại <http://localhost:3000>.

## 2. Cấu hình nhanh

1. Nhập **Google OAuth 2.0 Web Client ID** (`*.apps.googleusercontent.com` — trùng với `Google__ClientId` trên backend). Giá trị chỉ lưu tạm trong `localStorage` của trình duyệt, không commit vào git.
2. Nhập **API Base URL** (`http://localhost:5000` khi test local, hoặc `https://<render-app>.onrender.com` khi test Render).
3. Bấm **1. Khởi tạo nút Google Sign-In** → đăng nhập bằng tài khoản nằm trong danh sách **Test users** của Google Cloud Console.
4. Copy **Google ID Token** để dán vào Swagger `POST /api/auth/google`, hoặc bấm trực tiếp **2. Gọi POST /api/auth/google** và **3. Gọi GET /api/me** ngay trên trang.

## 3. Ba kịch bản QA bắt buộc cho T5 (M1)

1. **Gmail được cấp quyền (`SYSTEM_ADMIN` hoặc `ClubUserPermission` đang `ACTIVE`):**
   - `POST /api/auth/google` trả `200 OK` + `{ accessToken, expiresAt, me }`.
   - `GET /api/me` với `Authorization: Bearer <accessToken>` trả đúng `isSystemAdmin` và danh sách `clubs[].roles`.
2. **Gmail có trong Test Users nhưng chưa cấp quyền trong DB:**
   - `POST /api/auth/google` trả `403 ACCESS_NOT_GRANTED`, không tạo tài khoản trong `AspNetUsers`, không cấp JWT.
3. **Thu hồi quyền tức thì (sau khi T4 merge):**
   - Đăng nhập thành công và giữ `accessToken`.
   - Dùng `CLUB_MANAGER` gọi `POST /api/staff-permissions/{id}/revoke`.
   - Bấm lại **3. Gọi GET /api/me** (hoặc gọi API quản trị bất kỳ bằng JWT cũ) → bị chặn ngay lập tức (`403 PERMISSION_REVOKED`) mà không chờ JWT hết hạn.

