# Quy tắc An toàn khi Commit & Push Git

Tài liệu này quy định các nguyên tắc bảo vệ kho mã nguồn và cách kích hoạt bộ kiểm tra tự động (Git hooks) cho dự án **ClubRecruitment**.

---

## 1. Phân loại tệp khi làm việc với Git

| Nhóm | Được phép / Cấm | Ví dụ |
|---|---|---|
| **Nên push** | Bắt buộc có để cả nhóm chạy giống nhau | Mã nguồn (`backend/`, `frontend/`), `tests/`, `*.sln`, `*.csproj`, `package.json`, `pnpm-lock.yaml`, `.gitignore`, `.editorconfig`, `.env.example`, `compose.yaml`, `Dockerfile`, `docs/`, `.github/workflows/` |
| **Cấm tuyệt đối** | Không bao giờ stage/commit/push | `.env`, `.env.*` (trừ `.env.example`), `*.pem`, `*.key`, `*.pfx`, `*.p12`, `client_secret*.json`, `*service-account*.json`, `*credentials*.json`, `appsettings.Production.json`, private key, API token, dump CSDL có dữ liệu thật (`*.bak`, `*.dump`, `*.sqlite`, `*.db`) |
| **Hạn chế / Không push** | Tệp tự sinh hoặc cấu hình cá nhân | `bin/`, `obj/`, `node_modules/`, `.next/`, `out/`, `dist/`, `coverage/`, `playwright-report/`, `test-results/`, `.vs/`, `*.user`, `*.log`, tệp > 5 MB |

---

## 2. Kích hoạt Git Hooks trên máy cá nhân

Repo đã cấu hình sẵn hooks tại `.githooks/`. Mỗi thành viên sau khi clone repo về chỉ cần chạy **1 lệnh**:

```bash
git config core.hooksPath .githooks
```

Kiểm tra đã kích hoạt thành công:

```bash
git config --get core.hooksPath
# Kết quả mong đợi: .githooks
```

> Lưu ý: Không dùng cờ `--no-verify` để bỏ qua hook khi commit/push.

---

## 3. Cơ chế kiểm tra tự động của `.githooks/`

### `.githooks/pre-commit` (chạy trước khi tạo commit)
- Chặn tệp nhạy cảm: `.env` / `.env.*` (cho phép `*.example`), `*.pem`, `*.key`, `*.pfx`, `*.p12`, `*.bak`, `*.dump`, `client_secret*.json`, `*service-account*.json`, `*credentials*.json`, `appsettings.Production.json`, `appsettings.*.local.json`.
- Chặn thư mục build/cache lọt vào staging: `bin/`, `obj/`, `node_modules/`, `.next/`, `out/`, `dist/`, `coverage/`, `playwright-report/`, `test-results/`.
- Chặn tệp có kích thước lớn hơn **5 MB** (`5242880` bytes).
- Quét các dòng mới thêm (trừ tệp `*.example`) để phát hiện chữ ký bí mật: `-----BEGIN ... PRIVATE KEY-----`, GitHub PAT (`ghp_...`, `github_pat_...`), Google API key (`AIza...`), AWS Access Key (`AKIA...`).

### `.githooks/pre-push` (chạy trước khi đẩy lên remote)
- Chặn xóa nhánh `main` hoặc `master`.
- Chặn non-fast-forward / force push ghi đè lịch sử trên `main` hoặc `master`.
- Quét lại danh sách tệp trong dải commit sắp đẩy để bảo đảm không lọt tệp bí mật.

---

## 4. Xử lý khi lỡ push nhầm bí mật (Secret)

Nếu một secret (API key, mật khẩu DB, OAuth client secret, private key) bị đẩy lên GitHub:
1. **Đổi / thu hồi (rotate/revoke) key hoặc mật khẩu đó ngay lập tức** — việc tạo commit mới để xóa file không xóa được secret khỏi lịch sử Git.
2. Tạo bản sao cục bộ sạch và làm sạch lịch sử nếu cần thiết trước khi đẩy lại.
