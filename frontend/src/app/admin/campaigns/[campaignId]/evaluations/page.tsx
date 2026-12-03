"use client";

import Link from "next/link";
import { useParams } from "next/navigation";
import { useEffect, useState } from "react";
import { RoleGuard } from "@/components/ui/RoleGuard";
import {
  ApplicationStatusBadge,
  RecommendationBadge,
} from "@/components/ui/StatusBadge";
import { evaluationsApi } from "@/lib/api/client";
import type { EvaluationSummaryRowDto } from "@/types/api";

export default function AdminCampaignEvaluationsPage() {
  const { campaignId } = useParams<{ campaignId: string }>();
  const [round, setRound] = useState<1 | 2>(1);
  const [rows, setRows] = useState<EvaluationSummaryRowDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    setLoading(true);
    evaluationsApi
      .listByCampaign(campaignId, round)
      .then((data) => {
        setRows(data);
        setError(null);
      })
      .catch((err) =>
        setError(err instanceof Error ? err.message : "Không tải được bảng điểm.")
      )
      .finally(() => setLoading(false));
  }, [campaignId, round]);

  return (
    <RoleGuard allowedRoles={["Admin", "ClubManager"]}>
      <div className="cp-stack">
        <div className="cp-between">
          <div>
            <p className="cp-eyebrow">Ban tuyển · Tổng hợp đánh giá kín</p>
            <h1 style={{ margin: "0.2rem 0 0" }}>Điểm &amp; Nhận xét nội bộ Vòng {round}</h1>
          </div>
          <Link href={`/admin/campaigns/${campaignId}`} className="cp-btn cp-btn-sm">
            ← Tổng quan đợt tuyển
          </Link>
        </div>

        <div className="cp-between">
          <div className="cp-tabs" role="tablist">
            <button
              type="button"
              className={`cp-tab ${round === 1 ? "active" : ""}`}
              onClick={() => setRound(1)}
            >
              Vòng 1
            </button>
            <button
              type="button"
              className={`cp-tab ${round === 2 ? "active" : ""}`}
              onClick={() => setRound(2)}
            >
              Vòng 2
            </button>
          </div>
          <span className="cp-lock-banner">Chỉ Ban tuyển CLB &amp; Admin xem được nhận xét kín</span>
        </div>

        {error && <div className="cp-alert cp-alert-danger">{error}</div>}
        {loading ? (
          <div className="cp-card"><p className="muted">Đang tải đánh giá...</p></div>
        ) : rows.length === 0 ? (
          <div className="cp-card"><p className="muted">Chưa có phiếu chấm nào cho Vòng {round}.</p></div>
        ) : (
          <div className="cp-stack">
            {rows.map((row) => (
              <article key={row.applicationId} className="cp-card cp-stack">
                <div className="cp-between">
                  <div>
                    <strong>{row.applicantName}</strong>
                    <div className="muted xsmall">{row.applicantEmail}</div>
                  </div>
                  <div className="cp-row">
                    <span className="cp-badge mono">
                      TB: {row.averageTotalScore != null ? `${row.averageTotalScore}/10` : "—"} ({row.evaluationCount} phiếu)
                    </span>
                    <ApplicationStatusBadge status={row.applicationStatus} />
                  </div>
                </div>

                {row.evaluations.map((ev) => (
                  <div key={ev.id} className="cp-card-inner cp-stack" style={{ gap: "0.45rem" }}>
                    <div className="cp-between">
                      <strong className="small">{ev.interviewerName}</strong>
                      <div className="cp-row">
                        <span className="mono xsmall muted">
                          GT {ev.communicationScore} · CM {ev.technicalScore} · PH {ev.cultureFitScore} → <strong>{ev.totalScore}</strong>
                        </span>
                        <RecommendationBadge recommendation={ev.recommendation} />
                      </div>
                    </div>
                    <p className="small" style={{ margin: 0, whiteSpace: "pre-wrap" }}>
                      {ev.internalNotes || "(Không có ghi chú)"}
                    </p>
                  </div>
                ))}
              </article>
            ))}
          </div>
        )}
      </div>
    </RoleGuard>
  );
}
