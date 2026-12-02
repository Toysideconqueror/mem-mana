"use client";

import Link from "next/link";
import { useParams } from "next/navigation";
import { useEffect, useState } from "react";
import { CampaignStatusBadge } from "@/components/ui/StatusBadge";
import { campaignsApi, clubsApi } from "@/lib/api/client";
import { formatDateTime } from "@/lib/date-time/format";
import type { CampaignDto, ClubDto } from "@/types/api";

export default function ClubDetailPage() {
  const { clubId } = useParams<{ clubId: string }>();
  const [club, setClub] = useState<ClubDto | null>(null);
  const [campaigns, setCampaigns] = useState<CampaignDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    Promise.all([clubsApi.getById(clubId), campaignsApi.list({ clubId })])
      .then(([c, list]) => {
        setClub(c);
        setCampaigns(list);
      })
      .catch((err) => setError(err instanceof Error ? err.message : "Không tìm thấy CLB."))
      .finally(() => setLoading(false));
  }, [clubId]);

  if (loading) return <div className="cp-card"><p className="muted">Đang tải...</p></div>;
  if (error || !club) return <div className="cp-alert cp-alert-danger">{error ?? "Không tìm thấy CLB."}</div>;

  return (
    <div className="cp-stack">
      <div className="cp-card cp-stack">
        <p className="cp-eyebrow">Câu lạc bộ · /{club.slug}</p>
        <h1 style={{ margin: 0 }}>{club.name}</h1>
        <p className="muted" style={{ margin: 0 }}>{club.description}</p>
      </div>

      <h2 style={{ margin: "0.5rem 0 0" }}>Các đợt tuyển ({campaigns.length})</h2>
      <div className="cp-grid-2">
        {campaigns.map((camp) => (
          <article key={camp.id} className="cp-card cp-stack">
            <div className="cp-between">
              <strong>{camp.title}</strong>
              <CampaignStatusBadge status={camp.status} />
            </div>
            <p className="muted small" style={{ margin: 0 }}>{camp.description}</p>
            <p className="muted xsmall" style={{ margin: 0 }}>
              Hạn nộp: {formatDateTime(camp.applicationDeadlineUtc)}
            </p>
            <div className="cp-row">
              <Link href={`/campaigns/${camp.id}`} className="cp-btn cp-btn-sm">Xem chi tiết</Link>
              {camp.status === "Open" && (
                <Link href={`/campaigns/${camp.id}/apply`} className="cp-btn cp-btn-primary cp-btn-sm">
                  Nộp đơn
                </Link>
              )}
            </div>
          </article>
        ))}
      </div>
    </div>
  );
}
