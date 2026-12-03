"use client";

import Link from "next/link";
import { useParams } from "next/navigation";
import { useCallback, useEffect, useState } from "react";
import { RoleGuard } from "@/components/ui/RoleGuard";
import { ApplicationStatusBadge } from "@/components/ui/StatusBadge";
import { ApiError, applicationsApi, resultsApi } from "@/lib/api/client";
import type { ApplicationDto, CampaignFunnelDto } from "@/types/api";

export default function AdminCampaignResultsPage() {
  const { campaignId } = useParams<{ campaignId: string }>();
  const [applications, setApplications] = useState<ApplicationDto[]>([]);
  const [funnel, setFunnel] = useState<CampaignFunnelDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [busyId, setBusyId] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const load = useCallback(async () => {
    try {
      const [apps, report] = await Promise.all([
        applicationsApi.listByCampaign(campaignId),
        resultsApi.getFunnel(campaignId).catch(() => null),
      ]);
      setApplications(apps);
      setFunnel(report);
      setError(null);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Không tải được dữ liệu kết quả.");
    } finally {
      setLoading(false);
    }
  }, [campaignId]);

  useEffect(() => {
    void load();
  }, [load]);

  const decideRound1 = async (appId: string, passed: boolean) => {
    setBusyId(appId);
    setError(null);
    try {
      await resultsApi.decideRound1(appId, passed);
      await load();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : "Không thể chốt Vòng 1.");
    } finally {
      setBusyId(null);
    }
  };

  const decideFinal = async (appId: string, accepted: boolean) => {
    setBusyId(appId);
    setError(null);
    try {
      await resultsApi.decideFinal(appId, accepted);
      await load();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : "Không thể công bố kết quả cuối.");
    } finally {
      setBusyId(null);
    }
  };

  const maxFunnel = Math.max(funnel?.totalSubmitted ?? 1, 1);

  return (
    <RoleGuard allowedRoles={["Admin", "ClubManager"]}>
      <div className="cp-stack">
        <div className="cp-between">
          <div>
            <p className="cp-eyebrow">Ban tuyển · Chốt kết quả &amp; Phễu 2 vòng</p>
            <h1 style={{ margin: "0.2rem 0 0" }}>
              {funnel?.campaignTitle ?? "Tổng hợp & Công bố kết quả"}
            </h1>
          </div>
          <Link href={`/admin/campaigns/${campaignId}`} className="cp-btn cp-btn-sm">
            ← Tổng quan đợt tuyển
          </Link>
        </div>

        {error && <div role="alert" className="cp-alert cp-alert-danger">{error}</div>}

        {funnel && (
          <section className="cp-card cp-stack">
            <p className="cp-eyebrow">Báo cáo tỷ lệ qua từng vòng</p>
            {[
              { label: "1. Nộp hồ sơ", value: funnel.totalSubmitted, danger: false },
              { label: "2. Duyệt vào Vòng 1", value: funnel.approvedForRound1, danger: false },
              { label: "3. Đã đặt ca Vòng 1", value: funnel.round1Booked, danger: false },
              { label: "4. Đạt Vòng 1 (Mở V2)", value: funnel.round1Passed, danger: false },
              { label: "5. Đã đặt ca Vòng 2", value: funnel.round2Booked, danger: false },
              { label: "6. Trúng tuyển chính thức", value: funnel.accepted, danger: false },
              { label: "• Không đạt Vòng 1", value: funnel.round1Failed, danger: true },
              { label: "• Từ chối / Không đạt", value: funnel.rejected, danger: true },
            ].map((row) => (
              <div key={row.label} className="cp-funnel-row small">
                <span className={row.danger ? "muted" : undefined}>{row.label}</span>
                <div className="cp-funnel-track">
                  <div
                    className="cp-funnel-fill"
                    style={{
                      width: `${Math.round((row.value / maxFunnel) * 100)}%`,
                      ...(row.danger ? { background: "var(--danger-fg)" } : {}),
                    }}
                  />
                </div>
                <strong className="mono">{row.value}</strong>
              </div>
            ))}
          </section>
        )}

        {loading ? (
          <div className="cp-card"><p className="muted">Đang tải danh sách ứng viên...</p></div>
        ) : (
          <div className="cp-card cp-table-wrap">
            <table className="cp-table">
              <thead>
                <tr>
                  <th>Ứng viên</th>
                  <th>Trạng thái hiện tại</th>
                  <th>Chốt kết quả Vòng 1</th>
                  <th>Công bố Kết quả cuối (Vòng 2)</th>
                </tr>
              </thead>
              <tbody>
                {applications.map((app) => (
                  <tr key={app.id}>
                    <td>
                      <strong>{app.applicantName}</strong>
                      <div className="muted xsmall">{app.applicantEmail}</div>
                    </td>
                    <td><ApplicationStatusBadge status={app.status} /></td>
                    <td>
                      {app.status === "Round1Booked" ? (
                        <div className="cp-row">
                          <button
                            type="button"
                            className="cp-btn cp-btn-ok cp-btn-sm"
                            disabled={busyId === app.id}
                            onClick={() => void decideRound1(app.id, true)}
                          >
                            Đạt V1 (Mở V2)
                          </button>
                          <button
                            type="button"
                            className="cp-btn cp-btn-danger cp-btn-sm"
                            disabled={busyId === app.id}
                            onClick={() => void decideRound1(app.id, false)}
                          >
                            Trượt V1
                          </button>
                        </div>
                      ) : (
                        <span className="muted xsmall">—</span>
                      )}
                    </td>
                    <td>
                      {app.status === "Round2Booked" ? (
                        <div className="cp-row">
                          <button
                            type="button"
                            className="cp-btn cp-btn-ok cp-btn-sm"
                            disabled={busyId === app.id}
                            onClick={() => void decideFinal(app.id, true)}
                          >
                            Trúng tuyển
                          </button>
                          <button
                            type="button"
                            className="cp-btn cp-btn-danger cp-btn-sm"
                            disabled={busyId === app.id}
                            onClick={() => void decideFinal(app.id, false)}
                          >
                            Không đạt
                          </button>
                        </div>
                      ) : (
                        <span className="muted xsmall">—</span>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>
    </RoleGuard>
  );
}
