# ClubPass

Landing page cho **ClubPass**, dự án demo đề tài số 7 *Quản lý tuyển thành viên CLB theo từng vòng* (môn AI Thực Chiến, nhóm NuGit).

Trang tĩnh thuần HTML, CSS và JavaScript, không cần build. Phong cách đen trắng, liquid glass.

## Cấu trúc

| File | Nội dung |
| --- | --- |
| `index.html` | Nội dung trang (tiếng Việt) |
| `styles.css` | Giao diện đen trắng, hiệu ứng kính mờ |
| `script.js` | Hiệu ứng cuộn, demo chọn/đổi ca, demo phân quyền nhận xét |
| `favicon.svg` | Icon |

## Chạy thử trên máy

Mở thẳng `index.html` bằng trình duyệt, hoặc chạy một server tĩnh:

```bash
npx serve .
```

## Deploy lên Vercel

1. Vào [vercel.com/new](https://vercel.com/new) và import repo `mem-mana`.
2. **Framework Preset**: `Other`. Để trống Build Command và Output Directory.
3. Bấm **Deploy**.

Không cần biến môi trường hay cấu hình thêm.
