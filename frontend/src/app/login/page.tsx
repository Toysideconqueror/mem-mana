"use client";

import { useRouter } from "next/navigation";
import Script from "next/script";
import { useCallback, useEffect, useRef, useState } from "react";
import { ErrorAlert, InfoAlert } from "@/components/ui/Feedback";
import { useAuth } from "@/providers/AuthProvider";

const GOOGLE_CLIENT_ID = process.env.NEXT_PUBLIC_GOOGLE_CLIENT_ID ?? "";
const GOOGLE_CONFIGURED = GOOGLE_CLIENT_ID.endsWith(".apps.googleusercontent.com") && !GOOGLE_CLIENT_ID.startsWith("REPLACE");
/** Only for local development and demos against an API running in Development (POST /api/dev/login). */
const DEV_LOGIN = process.env.NEXT_PUBLIC_ENABLE_DEV_LOGIN === "true";

interface GoogleId {
  initialize: (options: { client_id: string; callback: (res: { credential: string }) => void; ux_mode?: string }) => void;
  renderButton: (element: HTMLElement, options: Record<string, unknown>) => void;
}

declare global {
  interface Window {
    google?: { accounts: { id: GoogleId } };
  }
}

function nextPath(): string {
  const next = new URLSearchParams(window.location.search).get("next");
  return next && next.startsWith("/staff") ? next : "/staff";
}

export default function LoginPage() {
  const router = useRouter();
  const { me, signInWithGoogle, devSignIn } = useAuth();
  const buttonRef = useRef<HTMLDivElement>(null);
  const [scriptReady, setScriptReady] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [busy, setBusy] = useState(false);
  const [devEmail, setDevEmail] = useState("");

  useEffect(() => {
    if (me) router.replace(nextPath());
  }, [me, router]);

  const onCredential = useCallback(
    async (credential: string) => {
      setBusy(true);
      setError(null);
      try {
        await signInWithGoogle(credential);
        router.replace(nextPath());
      } catch (err) {
        setError(err);
      } finally {
        setBusy(false);
      }
    },
    [router, signInWithGoogle]
  );

  useEffect(() => {
    if (!scriptReady || !GOOGLE_CONFIGURED || !buttonRef.current || !window.google) return;
    window.google.accounts.id.initialize({
      client_id: GOOGLE_CLIENT_ID,
      callback: (res) => void onCredential(res.credential),
    });
    window.google.accounts.id.renderButton(buttonRef.current, {
      theme: "outline",
      size: "large",
      text: "signin_with",
      locale: "vi",
    });
  }, [scriptReady, onCredential]);

  const submitDev = async (event: React.FormEvent) => {
    event.preventDefault();
    setBusy(true);
    setError(null);
    try {
      await devSignIn(devEmail.trim());
      router.replace(nextPath());
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="cp-stack" style={{ maxWidth: 520, margin: "1rem auto" }}>
      {GOOGLE_CONFIGURED && (
        <Script src="https://accounts.google.com/gsi/client" strategy="afterInteractive" onReady={() => setScriptReady(true)} />
      )}
      <div className="cp-card cp-stack">
        <p className="cp-eyebrow">Dành cho nhân sự CLB</p>
        <h1 style={{ margin: 0 }}>Đăng nhập bằng Google</h1>
        <p className="muted small" style={{ margin: 0 }}>
          Chỉ Gmail đã được cấp quyền (Quản lý CLB, Ban tuyển, Người phỏng vấn) mới đăng nhập được. Ứng viên không cần
          đăng nhập: hãy dùng liên kết tra cứu trong email.
        </p>
        <ErrorAlert error={error} />
        {GOOGLE_CONFIGURED ? (
          <div ref={buttonRef} aria-busy={busy} />
        ) : (
          <InfoAlert>
            Chưa cấu hình Google Client ID (biến NEXT_PUBLIC_GOOGLE_CLIENT_ID), nên nút đăng nhập Google chưa hiển thị.
          </InfoAlert>
        )}
      </div>

      {DEV_LOGIN && (
        <form className="cp-card cp-stack" onSubmit={(e) => void submitDev(e)}>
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
