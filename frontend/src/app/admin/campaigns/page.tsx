"use client";

import Link from "next/link";
import { useCallback, useEffect, useState } from "react";
import { RoleGuard } from "@/components/ui/RoleGuard";
import { CampaignStatusBadge } from "@/components/ui/StatusBadge";
import { campaignsApi } from "@/lib/api/client";
import { formatDateTime } from "@/lib/date-time/format";
import { useAuth } from "@/providers/AuthProvider";
import type { CampaignDto, CampaignStatus } from "@/types/api";

export default function AdminCampaignsPage() {
  const { user } = useAuth();
  const [campaigns, setCampaigns] = useState<CampaignDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const load = useCallback(async () => {
    try {
      const list = await campaignsApi.list(
        user?.role === "ClubManager" && user.clubId ? { clubId: user.clubId } : undefined
      );
      setCampaigns(list);
      setError(null);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Không thể tải đợt tuyển.");
    } finally {
      setLoading(false);
    }
  }, [user]);

  useEffect(() => {
    void load();
  }, [load]);

  const changeStatus = async (campaignId: string, status: CampaignStatus) => {
    try {
      await campaignsApi.updateStatus(campaignId, status);
      await load();
    } catch (err) {
      setError(err instanceof Error ? err.message : "Không thể đổi trạng thái.");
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
        {loading ? (
          <div className="cp-card"><p className="muted">Đang tải...</p></div>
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
                      onClick={() => void changeStatus(camp.id, "Open")}
                    >
                      Mở đợt
                    </button>
                  )}
                  {camp.status === "Open" && (
                    <button
                      type="button"
                      className="cp-btn cp-btn-danger cp-btn-sm"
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
