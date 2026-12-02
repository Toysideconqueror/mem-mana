"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { RoleGuard } from "@/components/ui/RoleGuard";
import { assignmentsApi } from "@/lib/api/client";
import { formatTimeRange } from "@/lib/date-time/format";
import type { AssignedSlotDto } from "@/types/api";

export default function InterviewerSlotsPage() {
  const [slots, setSlots] = useState<AssignedSlotDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    assignmentsApi
      .listMine()
      .then(setSlots)
      .catch((err) => setError(err instanceof Error ? err.message : "Không tải được lịch phân công."))
      .finally(() => setLoading(false));
  }, []);

  return (
    <RoleGuard allowedRoles={["Interviewer"]}>
      <div className="cp-stack">
        <div>
          <p className="cp-eyebrow">Cổng Người đánh giá</p>
          <h1 style={{ margin: "0.2rem 0 0" }}>Ca phỏng vấn được phân công</h1>
        </div>

        {error && <div className="cp-alert cp-alert-danger">{error}</div>}
        {loading ? (
          <div className="cp-card"><p className="muted">Đang tải lịch của bạn...</p></div>
        ) : slots.length === 0 ? (
          <div className="cp-card"><p className="muted">Bạn chưa được phân công vào ca phỏng vấn nào.</p></div>
        ) : (
          <div className="cp-grid-2">
            {slots.map((slot) => (
              <article key={slot.slotId} className="cp-card cp-stack">
                <div className="cp-between">
                  <span className="cp-badge cp-badge-info">Vòng {slot.roundNumber}</span>
                  <span className="cp-badge">
                    {slot.bookedCount}/{slot.capacity} ứng viên
                  </span>
                </div>
                <h2 style={{ margin: 0, fontSize: "1.1rem" }}>{slot.campaignTitle}</h2>
                <strong>{formatTimeRange(slot.startTimeUtc, slot.endTimeUtc)}</strong>
                <p className="muted small" style={{ margin: 0 }}>Địa điểm: {slot.location}</p>
                <div>
                  <Link
                    href={`/admin/interviews/${slot.slotId}`}
                    className="cp-btn cp-btn-primary cp-btn-sm"
                  >
                    Mở phòng chấm ({slot.applicants.length} ứng viên)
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
