"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { ApiError } from "@/lib/api/client";
import { useAuth } from "@/providers/AuthProvider";

export default function RegisterPage() {
  const router = useRouter();
  const { register } = useAuth();
  const [fullName, setFullName] = useState("");
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [studentCode, setStudentCode] = useState("");
  const [phone, setPhone] = useState("");
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setSubmitting(true);
    try {
      await register({
        fullName,
        email,
        password,
        studentCode: studentCode.trim() || null,
        phone: phone.trim() || null,
      });
      router.push("/campaigns");
    } catch (err) {
      setError(err instanceof ApiError ? err.message : "Đăng ký thất bại.");
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <form
      onSubmit={(e) => void handleSubmit(e)}
      className="cp-card cp-stack"
      style={{ maxWidth: "520px", margin: "1rem auto" }}
    >
      <p className="cp-eyebrow">Tài khoản ứng viên</p>
      <h1 style={{ margin: 0 }}>Đăng ký ClubPass</h1>

      {error && <div role="alert" className="cp-alert cp-alert-danger">{error}</div>}

      <div className="cp-field">
        <label htmlFor="fullName">Họ và tên *</label>
        <input
          id="fullName"
          className="cp-input"
          required
          value={fullName}
          onChange={(e) => setFullName(e.target.value)}
        />
      </div>

      <div className="cp-field">
        <label htmlFor="email">Email *</label>
        <input
          id="email"
          type="email"
          className="cp-input"
          required
          value={email}
          onChange={(e) => setEmail(e.target.value)}
        />
      </div>

      <div className="cp-field">
        <label htmlFor="password">Mật khẩu (tối thiểu 8 ký tự) *</label>
        <input
          id="password"
          type="password"
          className="cp-input"
          required
          minLength={8}
          value={password}
          onChange={(e) => setPassword(e.target.value)}
        />
      </div>

      <div className="cp-grid-2">
        <div className="cp-field">
          <label htmlFor="studentCode">MSSV</label>
          <input
            id="studentCode"
            className="cp-input"
            placeholder="SE18xxxx"
            value={studentCode}
            onChange={(e) => setStudentCode(e.target.value)}
          />
        </div>
        <div className="cp-field">
          <label htmlFor="phone">Số điện thoại</label>
          <input
            id="phone"
            className="cp-input"
            value={phone}
            onChange={(e) => setPhone(e.target.value)}
          />
        </div>
      </div>

      <button type="submit" className="cp-btn cp-btn-primary" disabled={submitting}>
        {submitting ? "Đang tạo tài khoản..." : "Tạo tài khoản ứng viên"}
      </button>

      <p className="muted small" style={{ margin: 0 }}>
        Đã có tài khoản?{" "}
        <Link href="/login" style={{ textDecoration: "underline" }}>
          Đăng nhập
        </Link>
      </p>
    </form>
  );
}
