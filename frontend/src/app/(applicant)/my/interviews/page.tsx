"use client";

import Link from "next/link";
import { RoleGuard } from "@/components/ui/RoleGuard";
import { SkeletonList } from "@/components/ui/Skeleton";
import { bookingsApi } from "@/lib/api/client";
import { errorMessage, useApiQuery } from "@/lib/api/query";
import { formatTimeRange } from "@/lib/date-time/format";

export default function MyInterviewsPage() {
  const query = useApiQuery("bookings:mine", () => bookingsApi.listMine());
  const bookings = query.data ?? [];
  const loading = query.isLoading;
  const error = errorMessage(query.error, "Không thể tải lịch phỏng vấn.");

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
          <SkeletonList count={2} />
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
