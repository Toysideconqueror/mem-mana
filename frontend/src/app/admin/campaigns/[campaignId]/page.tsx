"use client";

import Link from "next/link";
import { useParams } from "next/navigation";
import { useEffect, useState } from "react";
import { RoleGuard } from "@/components/ui/RoleGuard";
import { CampaignStatusBadge } from "@/components/ui/StatusBadge";
import { campaignsApi } from "@/lib/api/client";
import { formatDateTime } from "@/lib/date-time/format";
import type { CampaignDto } from "@/types/api";

export default function AdminCampaignDetailPage() {
  const { campaignId } = useParams<{ campaignId: string }>();
  const [campaign, setCampaign] = useState<CampaignDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    campaignsApi
      .getById(campaignId)
      .then(setCampaign)
      .catch((err) => setError(err instanceof Error ? err.message : "Không tìm thấy đợt tuyển."))
      .finally(() => setLoading(false));
  }, [campaignId]);

  return (
    <RoleGuard allowedRoles={["Admin", "ClubManager"]}>
      {loading ? (
        <div className="cp-card"><p className="muted">Đang tải...</p></div>
      ) : error || !campaign ? (
        <div className="cp-alert cp-alert-danger">{error ?? "Không tìm thấy đợt tuyển."}</div>
      ) : (
        <div className="cp-stack">
          <div className="cp-card cp-stack">
            <div className="cp-between">
              <div>
                <p className="cp-eyebrow">{campaign.clubName}</p>
                <h1 style={{ margin: "0.2rem 0 0" }}>{campaign.title}</h1>
              </div>
              <CampaignStatusBadge status={campaign.status} />
            </div>
            <p className="muted" style={{ margin: 0 }}>{campaign.description}</p>
            <div className="cp-grid-2 small">
              <div className="cp-card-inner">
                <p className="cp-eyebrow">Vòng 1</p>
                <strong>{campaign.round1Title}</strong>
              </div>
              <div className="cp-card-inner">
                <p className="cp-eyebrow">Vòng 2</p>
                <strong>{campaign.round2Title}</strong>
              </div>
            </div>
            <p className="muted xsmall" style={{ margin: 0 }}>
              Hạn nộp: {formatDateTime(campaign.applicationDeadlineUtc)} · Tổng hồ sơ: {campaign.applicationCount}
            </p>
            <div className="cp-row">
              <Link href={`/admin/campaigns/${campaign.id}/edit`} className="cp-btn cp-btn-sm">
                Chỉnh sửa thông tin
              </Link>
              <Link href={`/admin/campaigns/${campaign.id}/applications`} className="cp-btn cp-btn-sm">
                1. Duyệt hồ sơ vào V1
              </Link>
              <Link href={`/admin/campaigns/${campaign.id}/interview-slots`} className="cp-btn cp-btn-sm">
                2. Ca PV &amp; Phân công
              </Link>
              <Link href={`/admin/campaigns/${campaign.id}/evaluations`} className="cp-btn cp-btn-sm">
                3. Xem điểm &amp; Nhận xét kín
              </Link>
              <Link href={`/admin/campaigns/${campaign.id}/results`} className="cp-btn cp-btn-primary cp-btn-sm">
                4. Chốt V1 / Kết quả cuối &amp; Phễu
              </Link>
            </div>
          </div>
        </div>
      )}
    </RoleGuard>
  );
}
