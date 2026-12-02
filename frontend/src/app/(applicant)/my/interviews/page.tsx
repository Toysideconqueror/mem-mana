"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { RoleGuard } from "@/components/ui/RoleGuard";
import { bookingsApi } from "@/lib/api/client";
import { formatTimeRange } from "@/lib/date-time/format";
import type { BookingDto } from "@/types/api";

export default function MyInterviewsPage() {
  const [bookings, setBookings] = useState<BookingDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    bookingsApi
      .listMine()
      .then(setBookings)
      .catch((err) => setError(err instanceof Error ? err.message : "Không thể tải lịch phỏng vấn."))
      .finally(() => setLoading(false));
  }, []);

  return (
    <RoleGuard allowedRoles={["Applicant"]}>
      <div className="cp-stack">
        <div className="cp-page-head">
          <div>
            <p className="cp-eyebrow">Cổng ứng viên</p>
            <h1>Lịch phỏng vấn của tôi</h1>
          </div>
          <Link href="/my/applications" className="cp-btn">
            Xem hồ sơ của tôi
          </Link>
        </div>

        {error && <div className="cp-alert cp-alert-danger">{error}</div>}
        {loading ? (
          <div className="cp-card"><p className="muted">Đang tải lịch phỏng vấn...</p></div>
        ) : bookings.length === 0 ? (
          <div className="cp-card"><p className="muted">Bạn chưa có lịch phỏng vấn nào.</p></div>
        ) : (
          <div className="cp-grid-2">
            {bookings.map((b) => (
              <article key={b.id} className="cp-card cp-stack">
                <div className="cp-between">
                  <span className="cp-badge cp-badge-info">Vòng {b.roundNumber}</span>
                  <span
                    className={`cp-badge ${
                      b.status === "Active" ? "cp-badge-ok" : "cp-badge-danger"
                    }`}
                  >
                    {b.status === "Active" ? "Đang giữ chỗ" : "Đã hủy"}
                  </span>
                </div>
                <h2 style={{ margin: 0, fontSize: "1.1rem" }}>{b.campaignTitle}</h2>
                <strong>{formatTimeRange(b.startTimeUtc, b.endTimeUtc)}</strong>
                <p className="muted small" style={{ margin: 0 }}>Địa điểm: {b.location}</p>
                <div>
                  <Link
                    href={`/my/applications/${b.applicationId}/booking`}
                    className="cp-btn cp-btn-sm"
                  >
                    Đổi ca / Quản lý lịch
                  </Link>
                </div>
              </article>
            ))}
          </div>
        )}
      </div>
    </RoleGuard>
  );
}
