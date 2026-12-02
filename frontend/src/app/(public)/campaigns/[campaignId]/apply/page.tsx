"use client";

import Link from "next/link";
import { useParams, useRouter } from "next/navigation";
import { useEffect, useState } from "react";
import { RoleGuard } from "@/components/ui/RoleGuard";
import { ApiError, applicationsApi, campaignsApi } from "@/lib/api/client";
import type { CampaignDto } from "@/types/api";

export default function ApplyCampaignPage() {
  const { campaignId } = useParams<{ campaignId: string }>();
  const router = useRouter();
  const [campaign, setCampaign] = useState<CampaignDto | null>(null);
  const [motivation, setMotivation] = useState("");
  const [portfolioUrl, setPortfolioUrl] = useState("");
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    campaignsApi.getById(campaignId).then(setCampaign).catch(() => {});
  }, [campaignId]);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setSubmitting(true);
    try {
      const app = await applicationsApi.create({
        campaignId,
        motivation,
        portfolioUrl: portfolioUrl.trim() || null,
      });
      router.push(`/my/applications/${app.id}`);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : "Nộp hồ sơ thất bại.");
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <RoleGuard allowedRoles={["Applicant"]}>
      <div className="cp-card cp-stack" style={{ maxWidth: "680px", margin: "0 auto" }}>
        <p className="cp-eyebrow">Nộp hồ sơ ứng tuyển</p>
        <h1 style={{ margin: 0 }}>{campaign?.title ?? "Đợt tuyển thành viên"}</h1>
        {campaign && <p className="muted small" style={{ margin: 0 }}>{campaign.clubName}</p>}

        {error && <div role="alert" className="cp-alert cp-alert-danger">{error}</div>}

        <form onSubmit={(e) => void handleSubmit(e)} className="cp-stack">
          <div className="cp-field">
            <label htmlFor="motivation">Động lực &amp; giới thiệu bản thân *</label>
            <textarea
              id="motivation"
              className="cp-textarea"
              required
              minLength={10}
              placeholder="Chia sẻ lý do bạn muốn gia nhập CLB và kinh nghiệm nổi bật..."
              value={motivation}
              onChange={(e) => setMotivation(e.target.value)}
            />
          </div>

          <div className="cp-field">
            <label htmlFor="portfolioUrl">Link Portfolio / CV / GitHub (tùy chọn)</label>
            <input
              id="portfolioUrl"
              type="url"
              className="cp-input"
              placeholder="https://..."
              value={portfolioUrl}
              onChange={(e) => setPortfolioUrl(e.target.value)}
            />
          </div>

          <div className="cp-row">
            <button type="submit" className="cp-btn cp-btn-primary" disabled={submitting}>
              {submitting ? "Đang gửi hồ sơ..." : "Gửi hồ sơ"}
            </button>
            <Link href={`/campaigns/${campaignId}`} className="cp-btn">
              Hủy
            </Link>
          </div>
        </form>
      </div>
    </RoleGuard>
  );
}
