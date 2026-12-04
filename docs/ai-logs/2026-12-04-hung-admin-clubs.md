# AI Usage Log

- **Date:** 2026-12-04
- **Member:** Hưng
- **Branch / PR:** `fix/hung-admin-no-interview-schedule` / PR (see GitHub)
- **Task Reference:** T2 (tạo CLB cho SYSTEM_ADMIN) + sửa menu nhân sự (SYSTEM_ADMIN không phỏng vấn) + thiết kế lại thanh điều hướng
- **AI Tool & Model:** Claude Code — Claude Opus 5.5

## 1. Prompt / Intent Summary
Khi chạy local: "admin thì không tham gia phỏng vấn" (menu "Lịch phỏng vấn của tôi" hiện cho SYSTEM_ADMIN) và "giao diện ko có chỗ cho thêm câu lạc bộ" (chỉ có CLB seed, production không có cách tạo CLB); "nav bar chưa đc sửa ở trang admin, cần thiết kế lại" (khu nhân sự vẫn hiện link của ứng viên, email lặp 3 lần, nav vỡ dòng khi màn hình hẹp).

## 2. Key Architecture & Business Decisions
- **Menu:** "Lịch phỏng vấn của tôi" chỉ hiện khi có quyền INTERVIEWER trong ít nhất một CLB. Backend đã đúng: phân công (T13) chỉ nhận quyền INTERVIEWER, lịch `/api/me/schedule` lọc theo phân công của chính email, trang hồ sơ đã ẩn form chấm với SYSTEM_ADMIN.
- **`POST /api/admin/clubs`** (`Features/Clubs/AdminClubsController.cs`, `ClubService.CreateAsync`): chỉ SYSTEM_ADMIN (kiểm tra trước validate). `name` bắt buộc ≤ 150; `slug` tùy chọn, bỏ trống thì tạo từ tên (bỏ dấu tiếng Việt, đ → d, ký tự khác → `-`), phải khớp `^[a-z0-9]+(-[a-z0-9]+)*$` ≤ 80; `description` ≤ 2000; `logoUrl` http(s) ≤ 500. Trùng slug → 409 `CLUB_SLUG_TAKEN` (kiểm tra trước + bắt unique violation `IX_Clubs_Slug` khi hai request song song). Trả 201 `PublicClubResponse`. Không có migration: bảng `Clubs` đã đủ cột.
- **Frontend:** form "Thêm câu lạc bộ" trên `/staff/admin`, tải lại danh sách CLB (cache dùng chung nên trang chủ cũng cập nhật); `staffApi.createClub`; sinh lại `openapi.json` + `schema.ts` (`pnpm gen:api`).
- **Thanh điều hướng (`AppShell.tsx`, `globals.css`):** trong `/staff` thanh trên chỉ còn logo + nhãn "Nhân sự", link "Trang công khai", nút đổi giao diện (icon) và menu tài khoản (avatar chữ cái đầu, tên/email, vai trò, mục Không gian nhân sự / Trang công khai / Đăng xuất; đóng khi bấm ra ngoài, Esc hoặc chuyển trang). Trang công khai: link Đợt tuyển / Tra cứu hồ sơ, nút "Không gian nhân sự" khi đã đăng nhập. ≤ 720px: link xuống hàng riêng, ẩn chữ trong nút tài khoản; ≤ 860px sidebar thành một hàng cuộn ngang.
- **Sidebar nhân sự:** các khối tách bằng đường kẻ, không có nhãn nhóm (người dùng thấy "Chung"/"Quản trị" thừa): Tổng quan (+ Lịch phỏng vấn nếu có quyền INTERVIEWER) · Quản trị hệ thống (admin) · "Câu lạc bộ của tôi" chỉ gồm CLB có quyền Quản lý/Ban tuyển (CLB chỉ có quyền phỏng vấn không có không gian riêng, thẻ ở Tổng quan dẫn tới Lịch phỏng vấn). CLB được tô sáng cả khi đang ở trang đợt tuyển (`?club=`). Bỏ email lặp lại. Giữ nhãn "Quản trị hệ thống" vì E2E bấm theo chữ này; vai trò trong menu tài khoản ghi "Admin hệ thống". Dãy tab trang đợt tuyển ẩn thanh cuộn.
- **Gọn trang quản trị ("thừa"):** bỏ ô Gmail lặp ở từng CLB; trang admin chỉ còn danh sách CLB (tên, đường dẫn, nút "Quản lý") và nút "+ Thêm CLB" mở form. Mọi quyền, kể cả Quản lý CLB (admin chọn trong danh sách vai trò, gọi `POST /api/admin/clubs/{id}/managers`), cấp ở một chỗ: tab "Nhân sự & phân quyền". Form cấp quyền thành một hàng; chưa có nhân sự thì hiện thông báo thay vì bảng trống; ẩn nút "Thu hồi" ở dòng Quản lý CLB với người không phải admin (backend trả 403). Admin không còn thấy 3 nhãn vai trò ở tiêu đề CLB. E2E bước 1 đổi theo luồng mới.
- Mục 5 `ke-hoach-nhom-chot.md` (dòng T2) cập nhật route, quy tắc slug và mã lỗi.

## 3. Files Created / Modified
- `backend/src/ClubPass.Api/Features/Clubs/AdminClubsController.cs`, `Requests.cs`, `ClubService.cs`
- `backend/tests/ClubPass.Api.Tests/AdminClubApiTests.cs` (17 test: 401, 403 CLUB_MANAGER, tạo + public + cấp Quản lý, slug tự tạo, 409 trùng slug, 9 trường hợp validate, 3 Slugify)
- `frontend/src/components/layout/AppShell.tsx`, `frontend/src/app/globals.css`, `frontend/src/app/staff/page.tsx`
- `frontend/src/app/staff/layout.tsx`, `frontend/src/app/staff/admin/page.tsx`, `frontend/src/app/staff/clubs/[clubId]/page.tsx`
- `tests/e2e/tests/two-round-flow.spec.ts` — bước admin cấp Quản lý trong tab Nhân sự, `frontend/src/lib/api/client.ts`, `frontend/src/lib/api/generated/openapi.json`, `schema.ts`
- `docs/requirements/ke-hoach-nhom-chot.md`

## 4. Verification Commands & Observed Results
```bash
dotnet build backend/ClubPass.sln --configuration Release   # 0 warnings
CLUBPASS_TEST_POSTGRES="Host=localhost;Port=5433;..." dotnet test backend/ClubPass.sln --configuration Release   # 329 passed
dotnet ef migrations has-pending-model-changes --project src/ClubPass.Api --no-build --configuration Release   # no changes
pnpm --dir frontend lint && pnpm --dir frontend test && npx tsc --noEmit   # ok, 16 passed
E2E_ADMIN_EMAIL=admin@clubpass.local pnpm --dir tests/e2e exec playwright test two-round-flow.spec.ts   # 1 passed (local stack)
```
Local (API Development + `pnpm dev`): đăng nhập admin → menu không còn "Lịch phỏng vấn của tôi"; tạo "CLB Nhiếp ảnh" → slug `clb-nhiep-anh`, hiện ngay trong danh sách để cấp Quản lý. Nav kiểm tra ở 1280px, 700px và 375px, sáng và tối, mở/đóng menu tài khoản (click, Esc).

## 5. Human Review & Manual Corrections
- Pending review.
