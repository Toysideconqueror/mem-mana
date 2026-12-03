"use client";

import Link from "next/link";
import { ErrorAlert, EmptyState } from "@/components/ui/Feedback";
import { SkeletonList } from "@/components/ui/Skeleton";
import { authApi } from "@/lib/api/client";
import { useApiQuery } from "@/lib/api/query";
import { formatTimeRange } from "@/lib/date-time/format";
import { SLOT_MODE_LABELS } from "@/lib/labels";

/** T13: the interviewer's own assigned slots, with a link to the applicants booked in them. */
export default function SchedulePage() {
  const schedule = useApiQuery("me:schedule", () => authApi.schedule());

  return (
    <div className="cp-stack">
      <div className="cp-page-head">
        <div>
          <p className="cp-eyebrow">Người phỏng vấn</p>
          <h1>Lịch phỏng vấn của tôi</h1>
        </div>
      </div>
      <ErrorAlert error={schedule.error} />
      {schedule.isLoading && <SkeletonList count={2} />}
      {schedule.data?.length === 0 && <EmptyState>Bạn chưa được phân công ca phỏng vấn nào.</EmptyState>}
      {schedule.data?.map((item) => (
        <div key={item.assignmentId} className="cp-card cp-between">
          <div className="cp-stack" style={{ gap: "0.2rem" }}>
            <strong>{formatTimeRange(item.startAt, item.endAt)}</strong>
            <span className="small muted">
              {item.clubName} · {item.campaignTitle}
            </span>
            <span className="small">
              {SLOT_MODE_LABELS[item.mode]}
              {item.location ? ` · ${item.location}` : ""}
              {item.meetUrl && (
                <>
                  {" · "}
                  <a href={item.meetUrl} target="_blank" rel="noreferrer noopener">
                    Link Meet
                  </a>
                </>
              )}
            </span>
          </div>
          <Link
            href={`/staff/campaigns/${item.campaignId}?club=${item.clubId}&slot=${item.slotId}`}
            className="cp-btn cp-btn-sm cp-btn-primary"
          >
            Ứng viên của ca
          </Link>
        </div>
      ))}
    </div>
  );
}
