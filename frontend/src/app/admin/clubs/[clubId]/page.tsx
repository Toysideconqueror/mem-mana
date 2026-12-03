"use client";

import { Skeleton } from "@/components/ui/Skeleton";
import Link from "next/link";
import { useParams, useRouter } from "next/navigation";
import { useEffect, useState } from "react";
import { RoleGuard } from "@/components/ui/RoleGuard";
import { ApiError, clubsApi } from "@/lib/api/client";

export default function AdminClubDetailPage() {
  const { clubId } = useParams<{ clubId: string }>();
  const router = useRouter();
  const [name, setName] = useState("");
  const [slug, setSlug] = useState("");
  const [description, setDescription] = useState("");
  const [isActive, setIsActive] = useState(true);
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    clubsApi
      .getById(clubId)
      .then((c) => {
        setName(c.name);
        setSlug(c.slug);
        setDescription(c.description);
        setIsActive(c.isActive);
      })
      .catch((err) => setError(err instanceof Error ? err.message : "Không tải được CLB."))
      .finally(() => setLoading(false));
  }, [clubId]);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setSaving(true);
    try {
      await clubsApi.update(clubId, { name, slug, description, isActive });
      router.push("/admin/clubs");
    } catch (err) {
      setError(err instanceof ApiError ? err.message : "Cập nhật CLB thất bại.");
    } finally {
      setSaving(false);
    }
  };

  return (
    <RoleGuard allowedRoles={["Admin"]}>
      {loading ? (
        <Skeleton lines={4} />
      ) : (
        <form onSubmit={(e) => void handleSubmit(e)} className="cp-card cp-stack" style={{ maxWidth: "620px" }}>
          <p className="cp-eyebrow">Admin · Chỉnh sửa CLB</p>
          <h1 style={{ margin: 0 }}>{name}</h1>
          {error && <div className="cp-alert cp-alert-danger">{error}</div>}

          <div className="cp-field">
            <label htmlFor="name">Tên CLB</label>
            <input id="name" className="cp-input" required value={name} onChange={(e) => setName(e.target.value)} />
          </div>
          <div className="cp-field">
            <label htmlFor="slug">Slug</label>
            <input id="slug" className="cp-input" required value={slug} onChange={(e) => setSlug(e.target.value)} />
          </div>
          <div className="cp-field">
            <label htmlFor="desc">Mô tả</label>
            <textarea id="desc" className="cp-textarea" required value={description} onChange={(e) => setDescription(e.target.value)} />
          </div>
          <label className="cp-row small">
            <input type="checkbox" checked={isActive} onChange={(e) => setIsActive(e.target.checked)} />
            CLB đang hoạt động
          </label>
          <div className="cp-row">
            <button type="submit" className="cp-btn cp-btn-primary" disabled={saving}>
              {saving ? "Đang lưu..." : "Lưu thay đổi"}
            </button>
            <Link href="/admin/clubs" className="cp-btn">Quay lại</Link>
          </div>
        </form>
      )}
    </RoleGuard>
  );
}
