import Link from "next/link";

export default function NotFound() {
  return (
    <div className="cp-card cp-stack" style={{ maxWidth: 520 }}>
      <h1 style={{ margin: 0 }}>Không tìm thấy trang</h1>
      <Link href="/" className="cp-btn cp-btn-sm">
        Về trang chủ
      </Link>
    </div>
  );
}
