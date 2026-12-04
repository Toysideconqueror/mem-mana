"use client";

import { useCallback, useEffect, useState } from "react";
import { ApplicantStatusBadge } from "@/components/ui/Badges";
import { ErrorAlert, InfoAlert } from "@/components/ui/Feedback";
import { Skeleton } from "@/components/ui/Skeleton";
import { BookingPanel } from "@/features/applicant/BookingPanel";
import { StatusStepper } from "@/features/applicant/StatusStepper";
import { ApiError, applicantApi } from "@/lib/api/client";
import type { MyApplication, MySlots } from "@/lib/api/types";
import { formatDateTime, formatTimeRange } from "@/lib/date-time/format";
import { SLOT_MODE_LABELS } from "@/lib/labels";

const TOKEN_KEY = "clubpass_status_token";

/**
 * The applicant's private page. The token arrives in the URL fragment (/status#t=...), which browsers never send
 * to servers or put in Referer; it is moved to sessionStorage and removed from the address bar at once.
 */
function takeTokenFromUrl(): string | null {
  const hash = window.location.hash.replace(/^#/, "");
  const token = new URLSearchParams(hash).get("t");
  if (token) {
    try {
      window.sessionStorage.setItem(TOKEN_KEY, token);
    } catch {
      // keep it in memory only
    }
    window.history.replaceState(null, "", window.location.pathname);
    return token;
  }
  try {
    return window.sessionStorage.getItem(TOKEN_KEY);
  } catch {
    return null;
  }
}

function tokenFromPastedLink(value: string): string | null {
  const match = value.match(/[#&?]t=([A-Za-z0-9_-]+)/);
  if (match) return match[1];
  return /^[A-Za-z0-9_-]{20,}$/.test(value.trim()) ? value.trim() : null;
}

export default function StatusPage() {
  const [token, setToken] = useState<string | null>(null);
  const [ready, setReady] = useState(false);
  const [application, setApplication] = useState<MyApplication | null>(null);
  const [slots, setSlots] = useState<MySlots | null>(null);
  const [error, setError] = useState<unknown>(null);
  const [pasted, setPasted] = useState("");

  useEffect(() => {
    setToken(takeTokenFromUrl());
    setReady(true);
    // Opening the email link while this page is already open only changes the hash: no reload, so listen for it.
    const onHash = () => {
      if (window.location.hash.includes("t=")) {
        setError(null);
        setToken(takeTokenFromUrl());
      }
    };
    window.addEventListener("hashchange", onHash);
    return () => window.removeEventListener("hashchange", onHash);
  }, []);

  const load = useCallback(async () => {
    if (!token) return;
    try {
      const me = await applicantApi.me(token);
      setApplication(me);
      setError(null);
      if (me.status === "INTERVIEW_INVITED" || me.status === "INTERVIEW_BOOKED") {
        setSlots(await applicantApi.slots(token));
      } else {
        setSlots(null);
      }
    } catch (err) {
      setError(err);
      if (err instanceof ApiError && err.status === 401) {
        try {
          window.sessionStorage.removeItem(TOKEN_KEY);
        } catch {
          // ignore
        }
        setApplication(null);
        setToken(null);
      }
    }
  }, [token]);

  useEffect(() => {
    void load();
  }, [load]);

  if (!ready) return <Skeleton />;

  if (!token) {
    return (
      <div className="cp-stack" style={{ maxWidth: 640, margin: "0 auto", width: "100%" }}>
        <div>
          <p className="cp-eyebrow">Tra cứu hồ sơ</p>
          <h1 style={{ margin: "0.4rem 0", fontSize: "clamp(1.6rem, 3vw, 2.2rem)", letterSpacing: "-0.035em" }}>
            Mở bằng liên kết trong email
          </h1>
          <p className="muted">
            ClubPass không dùng tài khoản cho ứng viên. Hãy bấm liên kết tra cứu trong email xác nhận nộp hồ sơ, hoặc
            dán liên kết đó vào đây.
          </p>
        </div>
        <ErrorAlert error={error} />
        <form
          className="cp-card cp-stack"
          onSubmit={(e) => {
            e.preventDefault();
            const value = tokenFromPastedLink(pasted);
            if (value) {
              try {
                window.sessionStorage.setItem(TOKEN_KEY, value);
              } catch {
                // ignore
              }
              setError(null);
              setToken(value);
            } else {
              setError(new Error("Liên kết không đúng định dạng. Hãy dán nguyên liên kết trong email."));
            }
          }}
        >
          <input
            className="cp-input"
            aria-label="Liên kết tra cứu"
            placeholder="https://.../status#t=..."
            value={pasted}
            onChange={(e) => setPasted(e.target.value)}
          />
          <button type="submit" className="cp-btn cp-btn-primary">
            Xem hồ sơ
          </button>
        </form>
      </div>
    );
  }

  if (!application) return error ? <ErrorAlert error={error} /> : <Skeleton lines={4} />;

  const booking = application.booking;
  return (
    <div className="cp-stack">
      <section className="cp-page-head">
        <div>
          <p className="cp-eyebrow">
            {application.clubName} · {application.campaignTitle}
          </p>
          <h1>{application.fullName}</h1>
          <p className="muted small" style={{ margin: 0 }}>
            MSSV {application.studentId} · nộp lúc {formatDateTime(application.submittedAt)}
          </p>
        </div>
        <ApplicantStatusBadge status={application.status} />
      </section>

      <StatusStepper status={application.status} />
      <ErrorAlert error={error} />

      {application.status === "SUBMITTED" && (
        <InfoAlert>Hồ sơ đang được CLB xem xét. Kết quả vòng hồ sơ sẽ được gửi qua email và hiển thị tại đây.</InfoAlert>
      )}
      {application.status === "SCREENING_FAILED" && (
        <InfoAlert>Cảm ơn bạn đã ứng tuyển. Rất tiếc hồ sơ chưa phù hợp ở đợt này, hẹn gặp lại ở các đợt sau.</InfoAlert>
      )}
      {application.status === "ACCEPTED" && (
        <div className="cp-alert cp-alert-ok">
          <div>Chúc mừng! Bạn đã trúng tuyển. CLB sẽ liên hệ về các bước tiếp theo.</div>
        </div>
      )}
      {application.status === "REJECTED" && (
        <InfoAlert>Cảm ơn bạn đã tham gia phỏng vấn. Rất tiếc bạn chưa phù hợp ở đợt này.</InfoAlert>
      )}

      {booking && (
        <section className="cp-card cp-stack">
          <h2 className="cp-card-title">Lịch phỏng vấn của bạn</h2>
          <p style={{ margin: 0 }}>
            <strong>{formatTimeRange(booking.startAt, booking.endAt)}</strong>
          </p>
          <p className="small" style={{ margin: 0 }}>
            {SLOT_MODE_LABELS[booking.mode]}
            {booking.location ? ` · ${booking.location}` : ""}
            {booking.meetUrl && (
              <>
                {" · "}
                <a href={booking.meetUrl} target="_blank" rel="noreferrer noopener">
                  Link phỏng vấn trực tuyến
                </a>
              </>
            )}
          </p>
        </section>
      )}

      {slots && <BookingPanel accessToken={token} slots={slots} onChanged={load} />}
    </div>
  );
}
