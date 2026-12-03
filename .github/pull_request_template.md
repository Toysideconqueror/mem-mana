## 1. Task đã hoàn thành
- **Thành viên:** <!-- Hưng / Duy / Thiên Ý -->
- **Task SRS:** <!-- Ví dụ: T08-schema / T08 / T09 / T04 / FE ... (theo docs/requirements/ke-hoach-nhom-chot.md) -->
- **Tóm tắt nghiệp vụ đã hoàn thành:**
  -

## 2. File chính thêm / sửa
- `path/to/file` — mô tả ngắn gọn

## 3. Bảng và migration đã tạo + lý do
<!-- Nếu PR không thay đổi schema DB, ghi: "Không có thay đổi schema / migration." -->

| Migration | Bảng / Index / FK | Lý do (theo SRS) |
|---|---|---|
| `Add...` | `...` | `T...` |

- [ ] Đã đọc toàn bộ file migration vừa sinh: chỉ chứa đúng bảng/cột thuộc phạm vi task, không chứa seed data, không xóa cứng dữ liệu nghiệp vụ.
- [ ] Không sửa tay `AppDbContextModelSnapshot.cs` và đã chạy `dotnet ef migrations has-pending-model-changes` không còn thay đổi treo.

## 4. Cấu hình / credential còn thiếu
<!-- Liệt kê biến môi trường, secret Render/Vercel, hoặc credential Google/Email còn cần cấu hình. Nếu không có, ghi: "Không có." -->
-

## 5. Cách test qua Swagger / UI
<!-- Ghi rõ các bước tái hiện, payload mẫu, HTTP status & error code kỳ vọng (và cách lấy JWT qua POST /api/dev/login hoặc Google ID token tester nếu cần). -->
1.
2.
3.

---

## AI Usage Audit
- **AI Log File:** `docs/ai-logs/YYYY-MM-DD-<ten>-<chu-de>.md`

## Checklist (Bắt buộc trước khi Merge)
- [ ] Thay đổi đúng phạm vi task & cập nhật Mục 5 hợp đồng API (nếu có đổi route/status/field)
- [ ] Không trả EF Entity trực tiếp, lỗi trả chuẩn `{ code, message, details }`, lưu thời gian UTC
- [ ] Build & test local PASS (`dotnet test backend/ClubRecruitment.sln` hoặc `pnpm --dir frontend lint && pnpm --dir frontend test && pnpm --dir frontend build`)
- [ ] Đã thêm/cập nhật AI log trong `docs/ai-logs/` (nếu chạm `backend/`, `frontend/`, `tests/`, `render.yaml`, `compose.yaml`, `.github/workflows/`)
- [ ] Không commit secret, `.env`, API key hay build artifacts (`.githooks` đang bật)
- [ ] Đã có ≥ 1 peer approval (và đã qua **Swagger QA trực tiếp của Thiên Ý** nếu thuộc `T4, T5, T8, T9, T14–T18`)
