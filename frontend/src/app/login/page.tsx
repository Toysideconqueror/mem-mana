"use client";

import { useRouter } from "next/navigation";
import { useEffect, useState } from "react";
import { Field } from "@/components/forms/Field";
import { ErrorAlert } from "@/components/ui/Feedback";
import { ApiError } from "@/lib/api/client";
import { useAuth } from "@/providers/AuthProvider";

/** Only for local development and demos against an API running in Development (POST /api/dev/login). */
const DEV_LOGIN = process.env.NEXT_PUBLIC_ENABLE_DEV_LOGIN === "true";

function nextPath(): string {
  const next = new URLSearchParams(window.location.search).get("next");
  return next && next.startsWith("/staff") ? next : "/staff";
}

export default function LoginPage() {
  const router = useRouter();
  const { me, signIn, devSignIn } = useAuth();
  const [username, setUsername] = useState("");
  const [password, setPassword] = useState("");
  const [error, setError] = useState<unknown>(null);
  const [busy, setBusy] = useState(false);
  const [devEmail, setDevEmail] = useState("");
  const fieldErrors = error instanceof ApiError ? error.fieldErrors : {};

  useEffect(() => {
    if (me) router.replace(nextPath());
  }, [me, router]);

  const run = async (action: () => Promise<unknown>) => {
    setBusy(true);
    setError(null);
    try {
      await action();
      router.replace(nextPath());
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  };

  const submit = (event: React.FormEvent) => {
    event.preventDefault();
    void run(() => signIn(username.trim(), password));
  };

  const submitDev = (event: React.FormEvent) => {
    event.preventDefault();
    void run(() => devSignIn(devEmail.trim()));
  };

  return (
    <div className="cp-stack" style={{ maxWidth: 520, margin: "1rem auto" }}>
      <form className="cp-card cp-stack" onSubmit={submit}>
        <p className="cp-eyebrow">Dành cho nhân sự CLB</p>
        <h1 style={{ margin: 0 }}>Đăng nhập</h1>
        <p className="muted small" style={{ margin: 0 }}>
          Dùng tài khoản nhân sự được cấp sẵn (Quản trị, Quản lý CLB, Ban tuyển, Người phỏng vấn). Ứng viên không cần
          đăng nhập: hãy dùng liên kết tra cứu trong email.
        </p>
        <Field id="username" label="Tên đăng nhập" error={fieldErrors.username}>
          <input
            id="username"
            className="cp-input"
            autoComplete="username"
            autoCapitalize="none"
            spellCheck={false}
            value={username}
            onChange={(e) => setUsername(e.target.value)}
            required
          />
        </Field>
        <Field id="password" label="Mật khẩu" error={fieldErrors.password}>
          <input
            id="password"
            type="password"
            className="cp-input"
            autoComplete="current-password"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            required
          />
        </Field>
        <ErrorAlert error={Object.keys(fieldErrors).length === 0 ? error : null} />
        <div>
          <button type="submit" className="cp-btn cp-btn-primary" disabled={busy}>
            {busy ? "Đang đăng nhập..." : "Đăng nhập"}
          </button>
        </div>
      </form>

      {DEV_LOGIN && (
        <form className="cp-card cp-stack" onSubmit={submitDev}>
          <p className="cp-eyebrow">Chỉ môi trường Development</p>
          <label htmlFor="dev-email" className="small">
            Đăng nhập thử bằng email (API phải chạy ở Development)
          </label>
          <input
            id="dev-email"
            className="cp-input"
            type="email"
            placeholder="admin@gmail.com"
            value={devEmail}
            onChange={(e) => setDevEmail(e.target.value)}
            required
          />
          <button type="submit" className="cp-btn" disabled={busy}>
            Đăng nhập thử
          </button>
        </form>
      )}
    </div>
  );
}
