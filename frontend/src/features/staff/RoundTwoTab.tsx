"use client";

import Link from "next/link";
import { useState } from "react";
import { DecisionBadge } from "@/components/ui/Badges";
import { EmptyState, ErrorAlert, InfoAlert, SuccessAlert } from "@/components/ui/Feedback";
import { ApiError, staffApi } from "@/lib/api/client";
import { useApiQuery } from "@/lib/api/query";
import type { RoundDecision, Schemas } from "@/lib/api/types";
import { formatDateTime } from "@/lib/date-time/format";

type Row = Schemas["InterviewSummaryRowResponse"];

/**
 * T18: summary from submitted evaluations (only for callers allowed to read them, T17), the round-2 decision
 * (never automatic from scores) and publishing with email #5. Changing a published result is on the
 * application page (manager only, reason required).
 */
export function RoundTwoTab({ campaignId, clubId, isManager }: { campaignId: string; clubId: string; isManager: boolean }) {
  const summary = useApiQuery(`campaign:${campaignId}:summary`, () => staffApi.interviewSummary(campaignId));
  const [error, setError] = useState<unknown>(null);
  const [done, setDone] = useState<string | null>(null);

  const publish = async () => {
    if (!window.confirm("Công bố kết quả vòng phỏng vấn? Ứng viên sẽ nhận email kết quả cuối.")) return;
    setError(null);
    setDone(null);
    try {
      const res = await staffApi.publishInterview(campaignId);
      setDone(`Đã công bố ${res.publishedCount} kết quả (${res.passCount} trúng tuyển, ${res.failCount} không trúng tuyển).`);
      await summary.reload();
    } catch (err) {
      setError(err);
    }
  };

  if (summary.error instanceof ApiError && summary.error.code === "EVALUATION_FORBIDDEN") {
    return <InfoAlert>Bạn chưa được Quản lý CLB cấp quyền xem phiếu đánh giá của đợt tuyển này.</InfoAlert>;
  }

  const criteria = summary.data?.criteria.filter((c) => c.isActive) ?? [];
  return (
    <div className="cp-stack">
      {done && <SuccessAlert>{done}</SuccessAlert>}
      <ErrorAlert error={error ?? summary.error} />
      {isManager && (
        <div className="cp-card cp-between">
          <span className="small">Điểm chỉ để tham khảo: kết quả do Ban tuyển quyết định, không tự động theo điểm.</span>
          <button type="button" className="cp-btn cp-btn-primary cp-btn-sm" onClick={() => void publish()}>
            Công bố vòng 2
          </button>
        </div>
      )}
      {summary.data?.rows.length === 0 && <EmptyState>Chưa có ứng viên được mời phỏng vấn.</EmptyState>}
      {summary.data && summary.data.rows.length > 0 && (
        <div className="cp-table-wrap">
          <table className="cp-table">
            <thead>
              <tr>
                <th>Ứng viên</th>
                <th>Ca</th>
                <th>Phiếu</th>
                {criteria.map((c) => (
                  <th key={c.id}>{c.name}</th>
                ))}
                <th>Tổng TB</th>
                <th>Kết quả</th>
              </tr>
            </thead>
            <tbody>
              {summary.data.rows.map((row) => (
                <tr key={row.applicationId}>
                  <td>
                    <Link href={`/staff/applications/${row.applicationId}?club=${clubId}`}>
                      <strong>{row.fullName}</strong>
                    </Link>
                    <div className="xsmall muted">{row.studentId}</div>
                  </td>
                  <td className="small">{row.slotStartAt ? formatDateTime(row.slotStartAt) : "Chưa đặt"}</td>
                  <td className="small">
                    {row.submittedEvaluations} đã gửi
                    {row.draftEvaluations > 0 ? ` · ${row.draftEvaluations} nháp` : ""}
                  </td>
                  {criteria.map((c) => (
                    <td key={c.id}>{row.criterionAverages.find((a) => a.criterionId === c.id)?.average ?? "—"}</td>
                  ))}
                  <td>
                    <strong>{row.averageTotal ?? "—"}</strong>
                  </td>
                  <td>
                    <DecisionCell row={row} onSaved={summary.reload} />
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}

function DecisionCell({ row, onSaved }: { row: Row; onSaved: () => Promise<void> }) {
  const [error, setError] = useState<unknown>(null);
  if (row.isPublished) return <DecisionBadge decision={row.decision} published />;

  const save = async (decision: RoundDecision) => {
    setError(null);
    try {
      await staffApi.saveInterviewResult(row.applicationId, { decision, note: row.note, reason: null });
      await onSaved();
    } catch (err) {
      setError(err);
    }
  };

  return (
    <div className="cp-stack" style={{ gap: "0.3rem" }}>
      <select
        className="cp-select"
        aria-label={`Kết quả vòng 2 của ${row.fullName}`}
        value={row.decision ?? "PENDING"}
        onChange={(e) => void save(e.target.value as RoundDecision)}
      >
        <option value="PENDING">Chưa quyết định</option>
        <option value="PASS">Đạt</option>
        <option value="FAIL">Không đạt</option>
      </select>
      <ErrorAlert error={error} />
    </div>
  );
}
