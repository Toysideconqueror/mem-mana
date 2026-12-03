# AI Usage Log

- **Date:** 2026-12-04
- **Member:** Hưng
- **Branch / PR:** `docs/hung-handover` / PR (see GitHub)
- **Task Reference:** Mục 7 `ke-hoach-nhom-chot.md` — checklist tài liệu bàn giao cuối dự án
- **AI Tool & Model:** Claude Code — Claude Opus 5.5

## 1. Prompt / Intent Summary
"Viết bàn giao": viết tài liệu bàn giao cuối dự án theo 6 mục checklist của SRS, dựa trên code thật trên `main` (sau #37).

## 2. Key Architecture & Business Decisions
- Một file `docs/handover.md`; phần cấu hình chi tiết chỉ dẫn link tới `deploy-runbook.md` và `google-email-setup.md` thay vì chép lại.
- Bảng module và route lấy tự động từ các `[Route]`/`[Http*]` của controller; bảng migration lấy từ các `CreateTable` trong thư mục Migrations (không migration nào sửa bảng cũ).
- Ghi rõ nghiệp vụ chưa làm: T20 Calendar/Meet, điểm danh, tạo CLB qua API (chỉ có seed), xuất dữ liệu; và hạn chế đã biết từ review (email kẹt SENDING, T18 sửa riêng ghi chú không ghi lịch sử, Render ngủ, JWT 60 phút không refresh).
- Thêm dấu hiệu nhận biết quên migrate Neon (`/health` ok nhưng `/api/public/clubs` 500), đúng với lỗi gặp trên bản deploy hiện tại.
- Không đổi code, schema hay cấu hình.

## 3. Files Created / Modified
- `docs/handover.md`
- `docs/ai-logs/2026-12-04-hung-handover.md`

## 4. Verification Commands & Observed Results
- Đối chiếu từng khẳng định với code: route (script trích từ controller), 15 migration, `EmailType` (5 loại), `InterviewResultService` (lịch sử chỉ ghi khi đổi decision), `Jwt:ExpiryMinutes` = 60, `compose.yaml` (`POSTGRES_PORT`), `NEXT_PUBLIC_ENABLE_DEV_LOGIN`.
- Không chạy build/test: thay đổi chỉ là tài liệu.

## 5. Human Review & Manual Corrections
- Pending review.
