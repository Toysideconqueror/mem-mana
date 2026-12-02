"use client";

import Link from "next/link";
import { useParams } from "next/navigation";
import { useCallback, useEffect, useState } from "react";
import { RoleGuard } from "@/components/ui/RoleGuard";
import { ApplicationStatusBadge } from "@/components/ui/StatusBadge";
import { EvaluationForm } from "@/features/evaluations/EvaluationForm";
import { assignmentsApi, evaluationsApi } from "@/lib/api/client";
import { formatTimeRange } from "@/lib/date-time/format";
import type { AssignedSlotDto } from "@/types/api";

export default function InterviewerSlotDetailPage() {
  const { slotId } = useParams<{ slotId: string }>();
  const [slot, setSlot] = useState<AssignedSlotDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const load = useCallback(async () => {
    try {
      const assigned = await assignmentsApi.listMine();
      const found = assigned.find((s) => s.slotId === slotId) ?? null;
      if (!found) {
        setError("403 · Bạn không được phân công vào ca phỏng vấn này hoặc ca không tồn tại.");
      } else {
        setSlot(found);
        setError(null);
      }
    } catch (err) {
      setError(err instanceof Error ? err.message : "Không tải được chi tiết ca.");
    } finally {
      setLoading(false);
    }
  }, [slotId]);

  useEffect(() => {
    void load();
  }, [load]);

  return (
    <RoleGuard allowedRoles={["Interviewer"]}>
      {loading ? (
        <div className="cp-card"><p className="muted">Đang tải thông tin ca phỏng vấn...</p></div>
      ) : error || !slot ? (
        <div className="cp-stack">
          <div role="alert" className="cp-alert cp-alert-danger">{error ?? "Không tìm thấy ca."}</div>
          <div>
            <Link href="/admin/interviews" className="cp-btn cp-btn-sm">← Quay lại lịch của tôi</Link>
          </div>
        </div>
      ) : (
        <div className="cp-stack">
          <div className="cp-card cp-between">
            <div>
              <p className="cp-eyebrow">Vòng {slot.roundNumber} · {slot.campaignTitle}</p>
              <h1 style={{ margin: "0.2rem 0 0", fontSize: "1.4rem" }}>
                {formatTimeRange(slot.startTimeUtc, slot.endTimeUtc)}
              </h1>
              <p className="muted small" style={{ margin: "0.2rem 0 0" }}>
                Địa điểm: {slot.location}
              </p>
            </div>
            <Link href="/admin/interviews" className="cp-btn cp-btn-sm">
              ← Lịch của tôi
            </Link>
          </div>

          {slot.applicants.length === 0 ? (
            <div className="cp-card"><p className="muted">Chưa có ứng viên nào đặt ca này.</p></div>
          ) : (
            <div className="cp-stack">
              {slot.applicants.map((applicant) => (
                <div key={applicant.applicationId} className="cp-card cp-stack">
                  <div className="cp-between">
                    <div>
                      <strong>{applicant.applicantName}</strong>
                      <div className="muted xsmall">
                        {applicant.applicantEmail}
                        {applicant.studentCode ? ` · ${applicant.studentCode}` : ""}
                      </div>
                    </div>
                    <div className="cp-row">
                      {applicant.hasMyEvaluation && (
                        <span className="cp-badge cp-badge-ok">Đã chấm</span>
                      )}
                      <ApplicationStatusBadge status={applicant.status} />
                    </div>
                  </div>

                  <p className="small muted" style={{ margin: 0 }}>
                    <strong>Động lực:</strong> {applicant.motivation}
                  </p>

                  <EvaluationForm
                    applicationId={applicant.applicationId}
                    interviewSlotId={slot.slotId}
                    applicantName={applicant.applicantName}
                    onSubmit={async (payload) => {
                      await evaluationsApi.submit(payload);
                      await load();
                    }}
                  />
                </div>
              ))}
            </div>
          )}
        </div>
      )}
    </RoleGuard>
  );
}
