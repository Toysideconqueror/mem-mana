"use client";

import Link from "next/link";
import { useParams } from "next/navigation";
import { useCallback, useEffect, useState } from "react";
import { RoleGuard } from "@/components/ui/RoleGuard";
import { ApplicationStatusBadge } from "@/components/ui/StatusBadge";
import { ApiError, applicationsApi } from "@/lib/api/client";
import { formatDateTime } from "@/lib/date-time/format";
import type { ApplicationDto } from "@/types/api";

export default function AdminCampaignApplicationsPage() {
  const { campaignId } = useParams<{ campaignId: string }>();
  const [applications, setApplications] = useState<ApplicationDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [busyId, setBusyId] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const load = useCallback(async () => {
    try {
      const list = await applicationsApi.listByCampaign(campaignId);
      setApplications(list);
      setError(null);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Không tải được danh sách hồ sơ.");
    } finally {
      setLoading(false);
    }
  }, [campaignId]);

  useEffect(() => {
    void load();
  }, [load]);

  const handleDecision = async (applicationId: string, approve: boolean) => {
    setBusyId(applicationId);
    setError(null);
    try {
      await applicationsApi.setRound1Eligibility(applicationId, approve);
      await load();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : "Cập nhật hồ sơ thất bại.");
    } finally {
      setBusyId(null);
    }
  };

  return (
    <RoleGuard allowedRoles={["Admin", "ClubManager"]}>
      <div className="cp-stack">
        <div className="cp-between">
          <div>
            <p className="cp-eyebrow">Ban tuyển · Duyệt vào Vòng 1</p>
            <h1 style={{ margin: "0.2rem 0 0" }}>Danh sách hồ sơ ({applications.length})</h1>
          </div>
          <Link href={`/admin/campaigns/${campaignId}`} className="cp-btn cp-btn-sm">
            ← Tổng quan đợt tuyển
          </Link>
        </div>

        {error && <div role="alert" className="cp-alert cp-alert-danger">{error}</div>}
        {loading ? (
          <div className="cp-card"><p className="muted">Đang tải hồ sơ...</p></div>
        ) : applications.length === 0 ? (
          <div className="cp-card"><p className="muted">Chưa có ứng viên nào nộp đơn.</p></div>
        ) : (
          <div className="cp-card cp-table-wrap">
            <table className="cp-table">
              <thead>
                <tr>
                  <th>Ứng viên</th>
                  <th>Động lực &amp; Portfolio</th>
                  <th>Trạng thái</th>
                  <th>Duyệt vào PV Vòng 1</th>
                </tr>
              </thead>
              <tbody>
                {applications.map((app) => (
                  <tr key={app.id}>
                    <td>
                      <strong>{app.applicantName}</strong>
                      <div className="muted xsmall">{app.applicantEmail}</div>
                      {app.studentCode && <div className="mono xsmall muted">{app.studentCode}</div>}
                      <div className="muted xsmall">{formatDateTime(app.createdAtUtc)}</div>
                    </td>
                    <td style={{ maxWidth: "340px" }}>
                      <p className="small" style={{ margin: 0 }}>{app.motivation}</p>
                      {app.portfolioUrl && (
                        <a
                          href={app.portfolioUrl}
                          target="_blank"
                          rel="noreferrer"
                          className="xsmall"
                          style={{ textDecoration: "underline" }}
                        >
                          {app.portfolioUrl}
                        </a>
                      )}
                    </td>
                    <td><ApplicationStatusBadge status={app.status} /></td>
                    <td>
                      {app.status === "Submitted" ? (
                        <div className="cp-row">
                          <button
                            type="button"
                            className="cp-btn cp-btn-ok cp-btn-sm"
                            disabled={busyId === app.id}
                            onClick={() => void handleDecision(app.id, true)}
                          >
                            Mời PV Vòng 1
                          </button>
                          <button
                            type="button"
                            className="cp-btn cp-btn-danger cp-btn-sm"
                            disabled={busyId === app.id}
                            onClick={() => void handleDecision(app.id, false)}
                          >
                            Từ chối
                          </button>
                        </div>
                      ) : (
                        <span className="muted xsmall">Đã xử lý</span>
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
