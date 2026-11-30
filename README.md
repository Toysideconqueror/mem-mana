# ClubPass

Landing page cho **ClubPass**, dự án demo đề tài số 7 *Quản lý tuyển thành viên CLB theo từng vòng* (môn AI Thực Chiến, nhóm NuGit).

Trang tĩnh thuần HTML, CSS và JavaScript, không cần build. Phong cách đen trắng, liquid glass, có nút chuyển giao diện sáng/tối và tiếng Việt/English.

## Cấu trúc

| File | Nội dung |
| --- | --- |
| `index.html` | Nội dung trang (tiếng Việt) |
| `styles.css` | Giao diện sáng/tối, hiệu ứng kính mờ |
| `i18n.js` | Bản dịch tiếng Anh và các câu do demo tạo ra |
| `script.js` | Chuyển giao diện và ngôn ngữ, hiệu ứng cuộn, demo chọn/đổi ca, demo phân quyền nhận xét |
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

## Sửa nội dung

Chữ tiếng Việt nằm trực tiếp trong `index.html`. Mỗi đoạn có thuộc tính `data-i18n="khóa"`, và bản tiếng Anh của khóa đó nằm trong `i18n.js`. Khi sửa một câu, nhớ sửa cả hai nơi.
