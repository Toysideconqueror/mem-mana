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
  const { me, isConfirmed, sessionError, logout, signInWithGoogle, devSignIn } = useAuth();
  const buttonRef = useRef<HTMLDivElement>(null);
  const [scriptReady, setScriptReady] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [busy, setBusy] = useState(false);
  const [devEmail, setDevEmail] = useState("");

  useEffect(() => {
    // Only a session the API just confirmed leaves this page: a cached profile alone could loop the user between
    // /login and a staff area that cannot load.
    if (me && isConfirmed) router.replace(nextPath());
  }, [me, isConfirmed, router]);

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
    // Google's own black pill button keeps the page strictly black & white.
    window.google.accounts.id.renderButton(buttonRef.current, {
      theme: "filled_black",
      size: "large",
      shape: "pill",
      text: "signin_with",
      logo_alignment: "left",
      width: 300,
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
    <div className="cp-stack" style={{ maxWidth: 480, width: "100%", margin: "1.5rem auto 0" }}>
      {GOOGLE_CONFIGURED && (
        <Script src="https://accounts.google.com/gsi/client" strategy="afterInteractive" onReady={() => setScriptReady(true)} />
      )}
      <div className="cp-card cp-stack" style={{ gap: "1.15rem", padding: "1.9rem" }}>
        <div className="cp-stack" style={{ gap: "0.5rem" }}>
          <p className="cp-eyebrow">Dành cho nhân sự CLB</p>
          <h1 style={{ margin: 0, fontSize: "clamp(1.6rem, 3vw, 2.1rem)", letterSpacing: "-0.035em" }}>Đăng nhập</h1>
          <p className="muted small" style={{ margin: 0 }}>
            Dùng Gmail đã được cấp quyền (Quản trị, Quản lý CLB, Ban tuyển, Người phỏng vấn).
          </p>
        </div>
        <ErrorAlert error={error} />
        {me && !isConfirmed && sessionError !== null && (
          <div role="alert" className="cp-alert cp-alert-danger cp-stack" style={{ gap: "0.5rem" }}>
            <span>
              Không xác nhận được phiên đăng nhập trước ({me.email}). Hãy đăng nhập lại, hoặc xóa phiên cũ trên
              trình duyệt này.
            </span>
            <button type="button" className="cp-btn cp-btn-sm" style={{ alignSelf: "flex-start" }} onClick={logout}>
              Xóa phiên cũ
            </button>
          </div>
        )}
        {GOOGLE_CONFIGURED ? (
          <div className="cp-google" aria-busy={busy}>
            <div ref={buttonRef} />
            {busy && <span className="xsmall muted">Đang đăng nhập...</span>}
          </div>
        ) : (
          <InfoAlert>
            Chưa cấu hình Google Client ID (biến NEXT_PUBLIC_GOOGLE_CLIENT_ID), nên nút đăng nhập Google chưa hiển thị.
          </InfoAlert>
        )}
        <p className="xsmall muted" style={{ margin: 0, paddingTop: "0.9rem", borderTop: "1px solid var(--border)" }}>
          Ứng viên không cần đăng nhập: hãy dùng liên kết tra cứu trong email xác nhận nộp hồ sơ.
        </p>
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
