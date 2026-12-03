"use client";

import Link from "next/link";
import { SkeletonList } from "@/components/ui/Skeleton";
import { clubsApi } from "@/lib/api/client";
import { errorMessage, useApiQuery } from "@/lib/api/query";

export default function PublicClubsPage() {
  const query = useApiQuery("clubs:public", () => clubsApi.list());
  const clubs = query.data ?? [];
  const loading = query.isLoading;
  const error = errorMessage(query.error, "Không thể tải danh sách CLB.");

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
        <SkeletonList count={2} />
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
