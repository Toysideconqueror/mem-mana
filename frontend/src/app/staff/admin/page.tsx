"use client";

import Link from "next/link";
import { useState } from "react";
import { ErrorAlert, InfoAlert, SuccessAlert } from "@/components/ui/Feedback";
import { SkeletonList } from "@/components/ui/Skeleton";
import { publicApi, staffApi } from "@/lib/api/client";
import { useApiQuery } from "@/lib/api/query";
import { useAuth } from "@/providers/AuthProvider";

const emptyClub = { name: "", slug: "", description: "" };

/**
 * The system admin creates clubs (POST /api/admin/clubs) and grants each one's CLUB_MANAGER by Gmail (T4);
 * managers then grant everyone else in their club.
 */
export default function AdminPage() {
  const { me } = useAuth();
  const clubs = useApiQuery("public:clubs", () => publicApi.clubs());
  const [emails, setEmails] = useState<Record<string, string>>({});
  const [error, setError] = useState<unknown>(null);
  const [done, setDone] = useState<string | null>(null);
  const [newClub, setNewClub] = useState(emptyClub);
  const [creating, setCreating] = useState(false);

  if (me && !me.isSystemAdmin) return <InfoAlert>Trang này chỉ dành cho quản trị hệ thống.</InfoAlert>;

  const grant = async (clubId: string, clubName: string) => {
    setError(null);
    setDone(null);
    try {
      const permission = await staffApi.grantManager(clubId, (emails[clubId] ?? "").trim());
      setDone(`Đã cấp quyền Quản lý ${clubName} cho ${permission.email}.`);
      setEmails((prev) => ({ ...prev, [clubId]: "" }));
    } catch (err) {
      setError(err);
    }
  };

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
      setDone(`Đã tạo ${club.name} (/clubs/${club.slug}). Cấp quyền Quản lý cho CLB này ở bên dưới.`);
      setNewClub(emptyClub);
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
          <h1>Câu lạc bộ & Quản lý CLB</h1>
        </div>
      </div>
      {done && <SuccessAlert>{done}</SuccessAlert>}
      <ErrorAlert error={error ?? clubs.error} />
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
        <div>
          <button type="submit" className="cp-btn cp-btn-primary cp-btn-sm" disabled={creating}>
            {creating ? "Đang tạo…" : "Tạo câu lạc bộ"}
          </button>
        </div>
      </form>
      {clubs.isLoading && <SkeletonList count={2} />}
      {clubs.data?.map((club) => (
        <div key={club.id} className="cp-card cp-stack">
          <div className="cp-between">
            <strong>{club.name}</strong>
            <Link href={`/staff/clubs/${club.id}`} className="cp-btn cp-btn-sm">
              Mở không gian CLB
            </Link>
          </div>
          <form
            className="cp-row"
            onSubmit={(e) => {
              e.preventDefault();
              void grant(club.id, club.name);
            }}
          >
            <input
              className="cp-input"
              style={{ flex: 1, minWidth: 220 }}
              type="email"
              placeholder="gmail.quan.ly@gmail.com"
              aria-label={`Gmail Quản lý ${club.name}`}
              value={emails[club.id] ?? ""}
              onChange={(e) => setEmails((prev) => ({ ...prev, [club.id]: e.target.value }))}
              required
            />
            <button type="submit" className="cp-btn cp-btn-primary cp-btn-sm">
              Cấp quyền Quản lý
            </button>
          </form>
        </div>
      ))}
    </div>
  );
}
