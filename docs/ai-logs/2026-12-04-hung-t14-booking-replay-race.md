# AI Usage Log

- **Date:** 2026-12-04
- **Member:** Hưng
- **Branch / PR:** `fix/hung-t14-booking-replay-race` / PR (see GitHub)
- **Task Reference:** T14/T15 — replay theo idempotencyKey khi đặt/đổi ca song song (review của Thiên Ý trên #38)
- **AI Tool & Model:** Claude Code — Claude Opus 5.5

## 1. Prompt / Intent Summary
"Sửa lỗi T14": test `Book_SameKeyAgainOrInParallel_ReplaysOneBooking_OtherKeyIsAlreadyBooked` thỉnh thoảng fail trên CI (một request cùng key nhận 409 thay vì 200).

## 2. Key Architecture & Business Decisions
- **Nguyên nhân:** `BookAsync` kiểm tra replay trước, rồi mới đọc booking hiện có. Nếu request A cùng key commit đúng giữa hai bước đó, request B thấy booking của chính A và trả `ALREADY_BOOKED`. `ChangeAsync` có cùng kẽ hở: B có thể thấy ca đã chuyển (`SAME_SLOT`) hoặc ca mới vừa hết chỗ do chính A (`SLOT_FULL`).
- **Sửa:** các kiểm tra trước transaction (hạn, booking hiện có, cùng ca, ca mới còn chỗ) nằm trong `try`; mọi `ApiException` 409 ở đó được thử `ReplayAsync` với cùng key trước khi trả lỗi. Booking và `BookingHistory` (mang key) ghi trong cùng transaction, nên đã thấy booking của A thì chắc chắn thấy dòng lịch sử của A. Key khác vẫn nhận 409 như cũ; key dùng cho thao tác khác vẫn `IDEMPOTENCY_KEY_REUSED`.
- Không đổi API, mã lỗi hay schema.

## 3. Files Created / Modified
- `backend/src/ClubPass.Api/Features/Bookings/BookingService.cs`
- `backend/tests/ClubPass.Api.Tests/BookingApiTests.cs` — `Change_SameKeyInParallel_ReplaysOneChange` (5 request đổi ca song song cùng key sang ca 1 chỗ: tất cả 200, một dòng CHANGED, không gửi email lặp)

## 4. Verification Commands & Observed Results
```bash
dotnet build backend/ClubPass.sln --configuration Release   # 0 warnings
# 2 test song song (đặt ca + đổi ca), chạy lặp 15 lần
dotnet test ... --filter "BookingApiTests.Book_SameKeyAgainOrInParallel|BookingApiTests.Change_SameKeyInParallel"   # 15/15 pass
CLUBPASS_TEST_POSTGRES="Host=localhost;Port=5433;..." dotnet test backend/ClubPass.sln --configuration Release   # 313 passed
```

## 5. Human Review & Manual Corrections
- Pending review.
