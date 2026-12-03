# AI Usage Log

- **Date:** 2026-12-03
- **Member:** Thiên Ý
- **Branch / PR:** `chore/y-governance-env-oauth-helper`
- **Task Reference:** Stage A Governance, Env/Config (Resend + Google OAuth), T5 ID Token Tester & Swagger QA Checklist in `docs/requirements/ke-hoach-nhom-chot.md`
- **AI Tool & Model:** Antigravity

## 1. Prompt / Intent Summary
- Viết lại toàn bộ bộ quy tắc AI (`AGENTS.md`, `CLAUDE.md`, Copilot/Cursor rules, `docs/ai-logs/TEMPLATE.md`) theo kế hoạch 3 người (`ke-hoach-nhom-chot.md`) + PR template 5 mục theo SRS.
- Tạo `backend/src/ClubPass.Api/appsettings.Example.json`, đồng bộ `.env.example`, `backend/.env.example`, `frontend/.env.example`, `render.yaml` và viết hướng dẫn từng bước cho **Resend** (đã chốt thay Brevo) + **Google OAuth Client ID** (`Google__ClientId` khớp PR #18 của Hưng) + nạp secret lên Render/Vercel.
- Tạo trang HTML nhỏ `tools/google-id-token-tester/index.html` (+ `README.md`) lấy Google ID token thật để QA T5 (`POST /api/auth/google` + `GET /api/me`).
- Tạo `docs/testing/swagger-qa-checklist.md` (cho `T4, T5, T8, T9, T14–T18`).

## 2. Key Architecture & Business Decisions
- **Chốt dịch vụ Email HTTP = Resend:** Thiên Ý chốt dùng Resend (`Email:Provider = Resend`, `Email:Resend:ApiKey`, `Email:Resend:BaseUrl = https://api.resend.com`), ghi rõ lưu ý sandbox `onboarding@resend.dev` vs verified domain để tránh bất ngờ khi test T19/demo H23.
- **Đồng bộ khóa Google OAuth với PR #18 của Hưng:** Đổi khóa từ `Auth__Google__ClientId` sang `Google__ClientId` (`Google:ClientId`) để khớp 100% với code T5 đã viết.
- **Không commit secret:** Toàn bộ file mẫu chỉ chứa placeholder tường minh (`REPLACE_WITH_...`), vượt qua kiểm tra regex của `.githooks/pre-commit`.
- **Cảnh báo `file://` trong công cụ test T5:** Trang HTML kiểm tra `window.location.protocol === 'file:'` để nhắc chạy trên `http://localhost:3000` (tránh lỗi `origin_mismatch` của Google Identity Services và lỗi CORS).

## 3. Files Created / Modified
- `docs/requirements/ke-hoach-nhom-chot.md` — Lưu kế hoạch 3 người chốt làm nguồn chuẩn trong repo
- `AGENTS.md`, `CLAUDE.md`, `.github/copilot-instructions.md`, `.cursor/rules/clubpass.mdc`, `docs/ai-logs/TEMPLATE.md` — Cập nhật chuẩn 3 người, kiến trúc `ClubPass.Api`, Resend, `Google__ClientId`
- `.github/pull_request_template.md` — Form PR 5 mục bắt buộc theo SRS + AI log + checklist merge
- `backend/src/ClubPass.Api/appsettings.Example.json` — File cấu hình mẫu chuẩn JSON (bao gồm mẫu T20 `GoogleCalendar` tắt mặc định)
- `.env.example`, `backend/.env.example`, `frontend/.env.example`, `render.yaml` — Đồng bộ biến môi trường cho Google OAuth (`Google__ClientId`), Resend (`Email__Resend__ApiKey`), `App__PublicWebUrl`
- `docs/deployment/google-email-setup.md` — Ma trận biến môi trường + hướng dẫn từng bước Bước 3 (Resend), Bước 4 (Google OAuth Console), Bước 5 (Render/Vercel)
- `tools/google-id-token-tester/index.html`, `tools/google-id-token-tester/README.md` — Công cụ HTML độc lập lấy Google ID token và gọi thử `POST /api/auth/google`, `GET /api/me`
- `docs/testing/swagger-qa-checklist.md` — Checklist QA Swagger cho các PR bảo mật/concurrency (`T4, T5, T8, T9, T14–T18`)
- `docs/superpowers/plans/2026-12-03-stage-a-governance-infra-qa.md` — Kế hoạch triển khai Giai đoạn A

## 4. Verification Commands & Observed Results
```powershell
# 1. Kiểm tra JSON hợp lệ
Get-Content backend/src/ClubPass.Api/appsettings.Example.json -Raw | ConvertFrom-Json | Out-Null
# -> JSON OK

# 2. Kiểm tra cú pháp JS trong tools/google-id-token-tester/index.html
node -e "const fs=require('fs'); const html=fs.readFileSync('tools/google-id-token-tester/index.html','utf8'); const m=html.match(/<script>([\s\S]*?)<\/script>/); if(!m) throw new Error('Missing inline script'); new Function(m[1]); console.log('Inline JS syntax OK');"
# -> Inline JS syntax OK

# 3. Quét secret & kiểm tra không còn tham chiếu cũ (4-member, Brevo, Auth__Google)
Select-String -Path AGENTS.md,CLAUDE.md,.github/copilot-instructions.md,.cursor/rules/clubpass.mdc,.github/pull_request_template.md,docs/ai-logs/TEMPLATE.md,backend/src/ClubPass.Api/appsettings.Example.json,.env.example,backend/.env.example,frontend/.env.example,render.yaml,docs/deployment/google-email-setup.md,docs/testing/swagger-qa-checklist.md,tools/google-id-token-tester/index.html,tools/google-id-token-tester/README.md -Pattern "ClubRecruitment|4-member|4 member|An \(|Lane A|Lane B|Lane C|AppException|-----BEGIN|ghp_|github_pat_|AIza|AKIA|re_[A-Za-z0-9]{15}|Auth__Google|Brevo|brevo"
# -> ALL CLEAN (0 matches)
```

*(Lưu ý môi trường local: đồng hồ máy 2026-12-03 khiến `dotnet restore` online gặp lỗi chứng chỉ TLS `NU1301 PartialChain`; PR không sửa file `.cs`/`.csproj`/migration và CI GitHub Actions sẽ chạy full `dotnet build` + `dotnet test` + `ai-log-check`.)*

## 5. Human Review & Manual Corrections
- Thiên Ý chốt dịch vụ email là **Resend** thay vì Brevo; đồng bộ `Google__ClientId` khớp với PR #18 của Hưng.
- Đã khắc phục toàn bộ 6 phát hiện Critical/Important từ Whole-Branch Review độc lập: bổ sung `NEXT_PUBLIC_GOOGLE_CLIENT_ID` vào `frontend/.env.example`, cập nhật `docs/superpowers/plans/2026-12-03-stage-a-governance-infra-qa.md` sang Resend + `Google__ClientId` (bỏ đường dẫn local cá nhân), bổ sung `resetAuthResults()` và `copyText()` có fallback trong `tools/google-id-token-tester/index.html`, sửa lệnh PowerShell 5.1 `-ContentType` + UTF-8 cho Resend smoke test, đồng bộ `Email__Resend__BaseUrl` vào `render.yaml`, và cập nhật T8 Draft trả `404 CAMPAIGN_NOT_FOUND` khớp `ApplicationService.cs`.
