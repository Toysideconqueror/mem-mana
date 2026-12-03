"use client";

import Link from "next/link";
import { useEffect, useMemo, useState } from "react";
import { CampaignStatusBadge } from "@/components/ui/StatusBadge";
import { campaignsApi } from "@/lib/api/client";
import { formatDateTime } from "@/lib/date-time/format";
import type { CampaignDto } from "@/types/api";

export default function PublicCampaignsPage() {
  const [campaigns, setCampaigns] = useState<CampaignDto[]>([]);
  const [search, setSearch] = useState("");
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    campaignsApi
      .list()
      .then(setCampaigns)
      .catch((err) => setError(err instanceof Error ? err.message : "Không thể tải đợt tuyển."))
      .finally(() => setLoading(false));
  }, []);

  const filtered = useMemo(() => {
    const q = search.trim().toLowerCase();
    if (!q) return campaigns;
    return campaigns.filter(
      (c) =>
        c.title.toLowerCase().includes(q) ||
        c.clubName.toLowerCase().includes(q) ||
        c.description.toLowerCase().includes(q)
    );
  }, [campaigns, search]);

  return (
    <div className="cp-stack">
      <div className="cp-page-head">
        <div>
          <p className="cp-eyebrow">Tuyển thành viên</p>
          <h1>Các đợt tuyển 2 vòng phỏng vấn</h1>
        </div>
        <input
          type="search"
          className="cp-input"
          style={{ maxWidth: "300px" }}
          placeholder="Tìm theo tên CLB hoặc đợt tuyển..."
          value={search}
          onChange={(e) => setSearch(e.target.value)}
        />
      </div>

      {error && <div className="cp-alert cp-alert-danger">{error}</div>}
      {loading ? (
        <div className="cp-card"><p className="muted">Đang tải danh sách đợt tuyển...</p></div>
      ) : filtered.length === 0 ? (
        <div className="cp-card"><p className="muted">Không tìm thấy đợt tuyển phù hợp.</p></div>
      ) : (
        <div className="cp-grid-2">
          {filtered.map((camp) => (
            <article key={camp.id} className="cp-card cp-stack">
              <div className="cp-between">
                <span className="cp-eyebrow">{camp.clubName}</span>
                <CampaignStatusBadge status={camp.status} />
              </div>
              <h2 style={{ margin: 0, fontSize: "1.2rem" }}>{camp.title}</h2>
              <p className="muted small" style={{ margin: 0 }}>{camp.description}</p>
              <div className="cp-card-inner small cp-stack" style={{ gap: "0.3rem" }}>
                <div><strong>Vòng 1:</strong> {camp.round1Title}</div>
                <div><strong>Vòng 2:</strong> {camp.round2Title}</div>
                <div className="muted xsmall">
                  Hạn nộp hồ sơ: {formatDateTime(camp.applicationDeadlineUtc)} · {camp.applicationCount} hồ sơ
                </div>
              </div>
              <div className="cp-row">
                <Link href={`/campaigns/${camp.id}`} className="cp-btn cp-btn-sm">
                  Xem chi tiết
                </Link>
                {camp.status === "Open" && (
                  <Link href={`/campaigns/${camp.id}/apply`} className="cp-btn cp-btn-primary cp-btn-sm">
                    Ứng tuyển ngay
                  </Link>
                )}
              </div>
            </article>
          ))}
        </div>
      )}
    </div>
  );
}
