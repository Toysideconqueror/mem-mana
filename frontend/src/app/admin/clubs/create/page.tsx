"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { RoleGuard } from "@/components/ui/RoleGuard";
import { ApiError, clubsApi } from "@/lib/api/client";

export default function AdminCreateClubPage() {
  const router = useRouter();
  const [name, setName] = useState("");
  const [slug, setSlug] = useState("");
  const [description, setDescription] = useState("");
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setSubmitting(true);
    try {
      await clubsApi.create({
        name,
        slug: slug.trim() || null,
        description,
      });
      router.push("/admin/clubs");
    } catch (err) {
      setError(err instanceof ApiError ? err.message : "Tạo CLB thất bại.");
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <RoleGuard allowedRoles={["Admin"]}>
      <form onSubmit={(e) => void handleSubmit(e)} className="cp-card cp-stack" style={{ maxWidth: "620px" }}>
        <p className="cp-eyebrow">Admin</p>
        <h1 style={{ margin: 0 }}>Tạo Câu lạc bộ mới</h1>

        {error && <div role="alert" className="cp-alert cp-alert-danger">{error}</div>}

        <div className="cp-field">
          <label htmlFor="name">Tên câu lạc bộ *</label>
          <input id="name" className="cp-input" required value={name} onChange={(e) => setName(e.target.value)} />
        </div>

        <div className="cp-field">
          <label htmlFor="slug">Slug URL (tùy chọn)</label>
          <input id="slug" className="cp-input" placeholder="clb-cong-nghe" value={slug} onChange={(e) => setSlug(e.target.value)} />
        </div>

        <div className="cp-field">
          <label htmlFor="desc">Mô tả *</label>
          <textarea id="desc" className="cp-textarea" required value={description} onChange={(e) => setDescription(e.target.value)} />
        </div>

        <div className="cp-row">
          <button type="submit" className="cp-btn cp-btn-primary" disabled={submitting}>
            {submitting ? "Đang tạo..." : "Tạo CLB"}
          </button>
          <Link href="/admin/clubs" className="cp-btn">Hủy</Link>
        </div>
      </form>
    </RoleGuard>
  );
}
