"use client";

import Link from "next/link";
import { useParams } from "next/navigation";
import { useEffect, useState } from "react";
import { CampaignStatusBadge } from "@/components/ui/StatusBadge";
import { campaignsApi } from "@/lib/api/client";
import { formatDateTime } from "@/lib/date-time/format";
import type { CampaignDto } from "@/types/api";

export default function CampaignDetailPage() {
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

  if (loading) return <div className="cp-card"><p className="muted">Đang tải thông tin đợt tuyển...</p></div>;
  if (error || !campaign) return <div className="cp-alert cp-alert-danger">{error ?? "Không tìm thấy đợt tuyển."}</div>;

  return (
    <div className="cp-stack">
      <div className="cp-card cp-stack">
        <div className="cp-between">
          <span className="cp-eyebrow">{campaign.clubName}</span>
          <CampaignStatusBadge status={campaign.status} />
        </div>
        <h1 style={{ margin: 0 }}>{campaign.title}</h1>
        <p className="muted" style={{ margin: 0 }}>{campaign.description}</p>
        <p className="small muted" style={{ margin: 0 }}>
          Hạn nộp hồ sơ: <strong>{formatDateTime(campaign.applicationDeadlineUtc)}</strong> · Đã có {campaign.applicationCount} hồ sơ
        </p>

        <div className="cp-grid-2">
          <div className="cp-card-inner cp-stack">
            <span className="cp-eyebrow">Vòng 1</span>
            <strong>{campaign.round1Title}</strong>
            <p className="muted small" style={{ margin: 0 }}>
              Sau khi Ban tuyển duyệt hồ sơ, ứng viên tự chọn ca phỏng vấn Vòng 1 còn chỗ.
            </p>
          </div>
          <div className="cp-card-inner cp-stack">
            <span className="cp-eyebrow">Vòng 2</span>
            <strong>{campaign.round2Title}</strong>
            <p className="muted small" style={{ margin: 0 }}>
              Mở khóa sau khi Đạt Vòng 1. Ứng viên chọn ca phỏng vấn chuyên môn Vòng 2 trước khi công bố kết quả cuối.
            </p>
          </div>
        </div>

        <div className="cp-row">
          {campaign.status === "Open" && (
            <Link href={`/campaigns/${campaign.id}/apply`} className="cp-btn cp-btn-primary">
              Nộp hồ sơ ứng tuyển
            </Link>
          )}
          <Link href="/campaigns" className="cp-btn">
            Quay lại danh sách
          </Link>
        </div>
      </div>
    </div>
  );
}
