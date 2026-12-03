"use client";

import Link from "next/link";
import { useState } from "react";
import { DecisionBadge } from "@/components/ui/Badges";
import { EmptyState, ErrorAlert } from "@/components/ui/Feedback";
import { SkeletonList } from "@/components/ui/Skeleton";
import { staffApi } from "@/lib/api/client";
import { useApiQuery } from "@/lib/api/query";
import { formatDateTime } from "@/lib/date-time/format";

/** T8: managers and recruiters see every application; an interviewer only those booked in their slots. */
export function ApplicationsTab({ campaignId, clubId }: { campaignId: string; clubId: string }) {
  const [input, setInput] = useState("");
  const [search, setSearch] = useState("");
  const list = useApiQuery(`campaign:${campaignId}:applications:${search}`, () =>
    staffApi.applications(campaignId, search || undefined)
  );

  return (
    <div className="cp-stack">
      <form
        className="cp-row"
        onSubmit={(e) => {
          e.preventDefault();
          setSearch(input.trim());
        }}
      >
        <input
          className="cp-input"
          style={{ flex: 1, minWidth: 220 }}
          placeholder="Tìm theo tên, MSSV hoặc email"
          aria-label="Tìm hồ sơ"
          value={input}
          onChange={(e) => setInput(e.target.value)}
        />
        <button type="submit" className="cp-btn cp-btn-sm">
          Tìm
        </button>
      </form>
      <ErrorAlert error={list.error} />
      {list.isLoading && <SkeletonList count={2} />}
      {list.data?.length === 0 && <EmptyState>Không có hồ sơ nào{search ? " khớp tìm kiếm" : ""}.</EmptyState>}
      {list.data && list.data.length > 0 && (
        <div className="cp-table-wrap">
          <table className="cp-table">
            <thead>
              <tr>
                <th>Ứng viên</th>
                <th>Ngành / Kì</th>
                <th>Vòng 1</th>
                <th>Lịch phỏng vấn</th>
                <th>Vòng 2</th>
              </tr>
            </thead>
            <tbody>
              {list.data.map((a) => (
                <tr key={a.id}>
                  <td>
                    <Link href={`/staff/applications/${a.id}?club=${clubId}`}>
                      <strong>{a.fullName}</strong>
                    </Link>
                    <div className="xsmall muted">
                      {a.studentId} · {a.email}
                    </div>
                  </td>
                  <td className="small">
                    {a.major}
                    <br />
                    <span className="muted">{a.semester}</span>
                  </td>
                  <td>
                    <DecisionBadge decision={a.screeningDecision} published={a.screeningPublished} />
                  </td>
                  <td className="small">
                    {a.bookedSlotStartAt ? formatDateTime(a.bookedSlotStartAt) : a.invited ? "Chưa đặt" : "—"}
                  </td>
                  <td>{a.invited ? <DecisionBadge decision={a.interviewDecision} published={a.interviewPublished} /> : "—"}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}
