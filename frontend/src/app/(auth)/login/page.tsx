"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { ApiError } from "@/lib/api/client";
import { getHomePathForRole } from "@/lib/permissions/roles";
import { useAuth } from "@/providers/AuthProvider";

const DEMO_ACCOUNTS = [
  { label: "Admin", email: "admin@clubpass.vn", desc: "Quản lý CLB & phân quyền" },
  { label: "Ban tuyển CLB", email: "manager@clubpass.vn", desc: "Tạo đợt tuyển, mở ca, chốt kết quả" },
  { label: "Người đánh giá", email: "interviewer@clubpass.vn", desc: "Chấm điểm & nhận xét nội bộ" },
  { label: "Ứng viên", email: "applicant@clubpass.vn", desc: "Nộp đơn & chọn ca 2 vòng" },
];

export default function LoginPage() {
  const router = useRouter();
  const { login } = useAuth();
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setSubmitting(true);
    try {
      const user = await login({ email, password });
      router.push(getHomePathForRole(user.role));
    } catch (err) {
      setError(err instanceof ApiError ? err.message : "Đăng nhập thất bại.");
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="cp-grid-2" style={{ maxWidth: "880px", margin: "1rem auto" }}>
      <form onSubmit={(e) => void handleSubmit(e)} className="cp-card cp-stack">
        <p className="cp-eyebrow">ClubPass Auth</p>
        <h1 style={{ margin: 0 }}>Đăng nhập</h1>

        {error && <div role="alert" className="cp-alert cp-alert-danger">{error}</div>}

        <div className="cp-field">
          <label htmlFor="email">Email</label>
          <input
            id="email"
            type="email"
            className="cp-input"
            required
            value={email}
            onChange={(e) => setEmail(e.target.value)}
            placeholder="you@clubpass.vn"
          />
        </div>

        <div className="cp-field">
          <label htmlFor="password">Mật khẩu</label>
          <input
            id="password"
            type="password"
            className="cp-input"
            required
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            placeholder="••••••••"
          />
        </div>

        <button type="submit" className="cp-btn cp-btn-primary" disabled={submitting}>
          {submitting ? "Đang đăng nhập..." : "Đăng nhập"}
        </button>

        <p className="muted small" style={{ margin: 0 }}>
          Chưa có tài khoản ứng viên?{" "}
          <Link href="/register" style={{ textDecoration: "underline" }}>
            Đăng ký ngay
          </Link>
        </p>
      </form>

      <aside className="cp-card cp-stack">
        <p className="cp-eyebrow">Tài khoản Demo (4 vai trò)</p>
        <h2 style={{ margin: 0, fontSize: "1.15rem" }}>Điền nhanh để kiểm thử</h2>
        <p className="muted xsmall" style={{ margin: 0 }}>
          Mật khẩu chung cho cả 4 tài khoản seed: <code className="mono">Password123!</code>
        </p>
        <div className="cp-stack" style={{ gap: "0.55rem" }}>
          {DEMO_ACCOUNTS.map((acc) => (
            <button
              key={acc.email}
              type="button"
              className="cp-card-inner cp-between"
              style={{ cursor: "pointer", textAlign: "left", width: "100%" }}
              onClick={() => {
                setEmail(acc.email);
                setPassword("Password123!");
              }}
            >
              <div>
                <strong>{acc.label}</strong>
                <div className="muted xsmall">{acc.desc}</div>
              </div>
              <span className="mono xsmall muted">{acc.email}</span>
            </button>
          ))}
        </div>
      </aside>
    </div>
  );
}
