import Link from "next/link";
import type { PublicCampaign } from "@/lib/api/types";
import { formatDateTime } from "@/lib/date-time/format";

export function CampaignCard({ campaign }: { campaign: PublicCampaign }) {
  return (
    <article className="cp-card cp-stack">
      <div className="cp-between">
        <p className="cp-eyebrow">{campaign.clubName}</p>
        <span className={`cp-badge ${campaign.isAcceptingApplications ? "cp-badge-ok" : ""}`}>
          {campaign.isAcceptingApplications ? "Đang nhận hồ sơ" : "Chưa / hết hạn nhận hồ sơ"}
        </span>
      </div>
      <h3 style={{ margin: 0, fontSize: "1.25rem" }}>{campaign.title}</h3>
      {campaign.description && <p className="muted small" style={{ margin: 0 }}>{campaign.description}</p>}
      <p className="small" style={{ margin: 0 }}>
        <span className="muted">Nhận hồ sơ</span> {formatDateTime(campaign.openAt)} → {formatDateTime(campaign.closeAt)}
      </p>
      <div className="cp-row" style={{ marginTop: "auto" }}>
        <Link href={`/campaigns/${campaign.id}`} className="cp-btn cp-btn-primary cp-btn-sm">
          Xem & ứng tuyển
        </Link>
        <Link href={`/clubs/${campaign.clubSlug}`} className="cp-btn cp-btn-sm">
          Về CLB
        </Link>
      </div>
    </article>
  );
}
