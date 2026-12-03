"use client";

import Link from "next/link";
import { useState } from "react";
import { RoleGuard } from "@/components/ui/RoleGuard";
import { SkeletonList } from "@/components/ui/Skeleton";
import { CampaignStatusBadge } from "@/components/ui/StatusBadge";
import { campaignsApi } from "@/lib/api/client";
import { errorMessage, useApiQuery } from "@/lib/api/query";
import { formatDateTime } from "@/lib/date-time/format";
import { useAuth } from "@/providers/AuthProvider";
import type { CampaignStatus } from "@/types/api";

export default function AdminCampaignsPage() {
  const { user } = useAuth();
  const clubFilter = user?.role === "ClubManager" && user.clubId ? user.clubId : undefined;
  const query = useApiQuery(user ? `campaigns:admin:${clubFilter ?? "all"}` : null, () =>
    campaignsApi.list(clubFilter ? { clubId: clubFilter } : undefined)
  );
  const campaigns = query.data ?? [];
  const [actionError, setActionError] = useState<string | null>(null);
  const [busyId, setBusyId] = useState<string | null>(null);
  const error = actionError ?? errorMessage(query.error, "Không thể tải đợt tuyển.");

  const changeStatus = async (campaignId: string, status: CampaignStatus) => {
    setBusyId(campaignId);
    setActionError(null);
    try {
      await campaignsApi.updateStatus(campaignId, status);
      await query.reload();
    } catch (err) {
      setActionError(err instanceof Error ? err.message : "Không thể đổi trạng thái.");
    } finally {
      setBusyId(null);
    }
  };

  return (
    <RoleGuard allowedRoles={["Admin", "ClubManager"]}>
      <div className="cp-stack">
        <div className="cp-between">
          <div>
            <p className="cp-eyebrow">Ban tuyển CLB</p>
            <h1 style={{ margin: "0.2rem 0 0" }}>Quản lý Đợt tuyển (2 vòng PV)</h1>
          </div>
          <Link href="/admin/campaigns/create" className="cp-btn cp-btn-primary">
            + Tạo đợt tuyển mới
          </Link>
        </div>

        {error && <div className="cp-alert cp-alert-danger">{error}</div>}
        {query.isLoading ? (
          <SkeletonList count={3} />
        ) : campaigns.length === 0 ? (
          <div className="cp-card"><p className="muted">Chưa có đợt tuyển nào.</p></div>
        ) : (
          <div className="cp-stack">
            {campaigns.map((camp) => (
              <article key={camp.id} className="cp-card cp-stack">
                <div className="cp-between">
                  <div>
                    <span className="cp-eyebrow">{camp.clubName}</span>
                    <h2 style={{ margin: "0.15rem 0 0", fontSize: "1.15rem" }}>{camp.title}</h2>
                  </div>
                  <CampaignStatusBadge status={camp.status} />
                </div>

                <div className="muted xsmall">
                  Vòng 1: <strong>{camp.round1Title}</strong> · Vòng 2: <strong>{camp.round2Title}</strong> · Hạn nộp: {formatDateTime(camp.applicationDeadlineUtc)} ({camp.applicationCount} hồ sơ)
                </div>

                <div className="cp-row">
                  <Link href={`/admin/campaigns/${camp.id}`} className="cp-btn cp-btn-sm">
                    Tổng quan
                  </Link>
                  <Link href={`/admin/campaigns/${camp.id}/applications`} className="cp-btn cp-btn-sm">
                    Hồ sơ ({camp.applicationCount})
                  </Link>
                  <Link href={`/admin/campaigns/${camp.id}/interview-slots`} className="cp-btn cp-btn-sm">
                    Ca PV &amp; Phân công
                  </Link>
                  <Link href={`/admin/campaigns/${camp.id}/evaluations`} className="cp-btn cp-btn-sm">
                    Điểm &amp; Nhận xét kín
                  </Link>
                  <Link href={`/admin/campaigns/${camp.id}/results`} className="cp-btn cp-btn-primary cp-btn-sm">
                    Chốt V1 / Kết quả &amp; Phễu
                  </Link>
                  {camp.status !== "Open" && (
                    <button
                      type="button"
                      className="cp-btn cp-btn-ok cp-btn-sm"
                      disabled={busyId === camp.id}
                      onClick={() => void changeStatus(camp.id, "Open")}
                    >
                      Mở đợt
                    </button>
                  )}
                  {camp.status === "Open" && (
                    <button
                      type="button"
                      className="cp-btn cp-btn-danger cp-btn-sm"
                      disabled={busyId === camp.id}
                      onClick={() => void changeStatus(camp.id, "Closed")}
                    >
                      Đóng đợt
                    </button>
                  )}
                </div>
              </article>
            ))}
          </div>
        )}
      </div>
    </RoleGuard>
  );
}
