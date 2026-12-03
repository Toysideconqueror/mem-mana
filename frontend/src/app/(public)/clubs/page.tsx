"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { clubsApi } from "@/lib/api/client";
import type { ClubDto } from "@/types/api";

export default function PublicClubsPage() {
  const [clubs, setClubs] = useState<ClubDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    clubsApi
      .list()
      .then(setClubs)
      .catch((err) => setError(err instanceof Error ? err.message : "Không thể tải danh sách CLB."))
      .finally(() => setLoading(false));
  }, []);

  return (
    <div className="cp-stack">
      <div className="cp-page-head">
        <div>
          <p className="cp-eyebrow">Danh bạ câu lạc bộ</p>
          <h1>Các câu lạc bộ trên ClubPass</h1>
        </div>
        <Link href="/campaigns" className="cp-btn">
          Xem đợt tuyển mở
        </Link>
      </div>

      {error && <div className="cp-alert cp-alert-danger">{error}</div>}
      {loading ? (
        <div className="cp-card"><p className="muted">Đang tải câu lạc bộ...</p></div>
      ) : clubs.length === 0 ? (
        <div className="cp-card"><p className="muted">Chưa có câu lạc bộ nào.</p></div>
      ) : (
        <div className="cp-grid-2">
          {clubs.map((club) => (
            <article key={club.id} className="cp-card cp-stack">
              <div className="cp-between">
                <h2 style={{ margin: 0, fontSize: "1.2rem" }}>{club.name}</h2>
                <span className={`cp-badge ${club.isActive ? "cp-badge-ok" : "cp-badge-danger"}`}>
                  {club.isActive ? "Đang hoạt động" : "Tạm ngưng"}
                </span>
              </div>
              <p className="muted small" style={{ margin: 0 }}>{club.description}</p>
              <div>
                <Link href={`/clubs/${club.id}`} className="cp-btn cp-btn-sm">
                  Xem đợt tuyển của CLB
                </Link>
              </div>
            </article>
          ))}
        </div>
      )}
    </div>
  );
}
