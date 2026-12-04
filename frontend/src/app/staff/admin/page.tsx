"use client";

import Link from "next/link";
import { useState } from "react";
import { EmptyState, ErrorAlert, InfoAlert, SuccessAlert } from "@/components/ui/Feedback";
import { SkeletonList } from "@/components/ui/Skeleton";
import { publicApi, staffApi } from "@/lib/api/client";
import { useApiQuery } from "@/lib/api/query";
import { useAuth } from "@/providers/AuthProvider";

const emptyClub = { name: "", slug: "", description: "" };

/**
 * System admin: the list of clubs and creating a club (POST /api/admin/clubs). Every permission, CLUB_MANAGER
 * included, is granted in one place: the club's "Nhân sự & phân quyền" tab.
 */
export default function AdminPage() {
  const { me } = useAuth();
  const clubs = useApiQuery("public:clubs", () => publicApi.clubs());
  const [adding, setAdding] = useState(false);
  const [newClub, setNewClub] = useState(emptyClub);
  const [creating, setCreating] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [done, setDone] = useState<{ id: string; name: string } | null>(null);

  if (me && !me.isSystemAdmin) return <InfoAlert>Trang này chỉ dành cho quản trị hệ thống.</InfoAlert>;

  const create = async () => {
    setError(null);
    setDone(null);
    setCreating(true);
    try {
      const club = await staffApi.createClub({
        name: newClub.name.trim(),
        slug: newClub.slug.trim() || null,
        description: newClub.description.trim() || null,
        logoUrl: null,
      });
      setDone({ id: club.id, name: club.name });
      setNewClub(emptyClub);
      setAdding(false);
      await clubs.reload();
    } catch (err) {
      setError(err);
    } finally {
      setCreating(false);
    }
  };

  return (
    <div className="cp-stack">
      <div className="cp-page-head">
        <div>
          <p className="cp-eyebrow">Quản trị hệ thống</p>
          <h1>Câu lạc bộ</h1>
          <p className="small muted" style={{ margin: 0 }}>
            Cấp quyền Quản lý CLB, Ban tuyển, Người phỏng vấn trong mục <strong>Nhân sự & phân quyền</strong> của từng CLB.
          </p>
        </div>
        {!adding && (
          <button type="button" className="cp-btn cp-btn-primary cp-btn-sm" onClick={() => setAdding(true)}>
            + Thêm CLB
          </button>
        )}
      </div>

      {done && (
        <SuccessAlert>
          Đã tạo {done.name}. <Link href={`/staff/clubs/${done.id}`}>Cấp quyền Quản lý cho CLB này</Link>.
        </SuccessAlert>
      )}
      <ErrorAlert error={error ?? clubs.error} />

      {adding && (
        <form
          className="cp-card cp-stack"
          onSubmit={(e) => {
            e.preventDefault();
            void create();
          }}
        >
          <strong>Thêm câu lạc bộ</strong>
          <div className="cp-row">
            <input
              className="cp-input"
              style={{ flex: 2, minWidth: 220 }}
              placeholder="Tên CLB, ví dụ CLB Nhiếp ảnh"
              aria-label="Tên câu lạc bộ"
              maxLength={150}
              value={newClub.name}
              onChange={(e) => setNewClub((prev) => ({ ...prev, name: e.target.value }))}
              required
              autoFocus
            />
            <input
              className="cp-input"
              style={{ flex: 1, minWidth: 180 }}
              placeholder="Slug (bỏ trống để tự tạo)"
              aria-label="Slug câu lạc bộ"
              maxLength={80}
              pattern="[a-z0-9]+(-[a-z0-9]+)*"
              title="Chữ thường không dấu, số và dấu gạch ngang"
              value={newClub.slug}
              onChange={(e) => setNewClub((prev) => ({ ...prev, slug: e.target.value }))}
            />
          </div>
          <textarea
            className="cp-textarea"
            rows={2}
            placeholder="Mô tả ngắn (không bắt buộc)"
            aria-label="Mô tả câu lạc bộ"
            maxLength={2000}
            value={newClub.description}
            onChange={(e) => setNewClub((prev) => ({ ...prev, description: e.target.value }))}
          />
          <div className="cp-row">
            <button type="submit" className="cp-btn cp-btn-primary cp-btn-sm" disabled={creating}>
              {creating ? "Đang tạo…" : "Tạo câu lạc bộ"}
            </button>
            <button type="button" className="cp-btn cp-btn-sm" onClick={() => setAdding(false)} disabled={creating}>
              Hủy
            </button>
          </div>
        </form>
      )}

      {clubs.isLoading && <SkeletonList count={2} />}
      {clubs.data?.length === 0 && <EmptyState>Chưa có câu lạc bộ nào. Bấm “+ Thêm CLB” để tạo.</EmptyState>}
      {!!clubs.data?.length && (
        <div className="cp-card cp-list">
          {clubs.data.map((club) => (
            <div key={club.id} className="cp-list-row">
              <span className="cp-stack" style={{ gap: "0.1rem", minWidth: 0 }}>
                <strong>{club.name}</strong>
                <span className="xsmall muted">/clubs/{club.slug}</span>
              </span>
              <Link href={`/staff/clubs/${club.id}`} className="cp-btn cp-btn-sm" aria-label={`Quản lý ${club.name}`}>
                Quản lý
              </Link>
            </div>
          ))}
        </div>
      )}
    </div>
  );
}
