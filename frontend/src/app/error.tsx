"use client";

export default function GlobalError({ reset }: { error: Error & { digest?: string }; reset: () => void }) {
  return (
    <div className="cp-card cp-stack" style={{ maxWidth: 520 }}>
      <h2 style={{ margin: 0 }}>Đã có lỗi xảy ra</h2>
      <p className="muted small" style={{ margin: 0 }}>Vui lòng thử lại. Nếu lỗi lặp lại, hãy tải lại trang.</p>
      <div>
        <button type="button" className="cp-btn cp-btn-primary cp-btn-sm" onClick={reset}>
          Thử lại
        </button>
      </div>
    </div>
  );
}
