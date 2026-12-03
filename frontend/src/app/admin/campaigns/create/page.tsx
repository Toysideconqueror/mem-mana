"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useState } from "react";
import { RoleGuard } from "@/components/ui/RoleGuard";
import { ApiError, campaignsApi, clubsApi } from "@/lib/api/client";
import { localInputToUtcIso } from "@/lib/date-time/format";
import { useAuth } from "@/providers/AuthProvider";
import type { ClubDto } from "@/types/api";

export default function AdminCreateCampaignPage() {
  const router = useRouter();
  const { user } = useAuth();
  const [clubs, setClubs] = useState<ClubDto[]>([]);
  const [clubId, setClubId] = useState("");
  const [title, setTitle] = useState("");
  const [description, setDescription] = useState("");
  const [deadline, setDeadline] = useState(() => {
    const d = new Date(Date.now() + 14 * 86_400_000);
    return new Date(d.getTime() - d.getTimezoneOffset() * 60_000)
      .toISOString()
      .slice(0, 16);
  });
  const [round1Title, setRound1Title] = useState("Phỏng vấn Vòng 1 — Làm quen & Tư duy");
  const [round2Title, setRound2Title] = useState("Phỏng vấn Vòng 2 — Chuyên môn");
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (user?.role === "Admin") {
      clubsApi.list().then((list) => {
        setClubs(list);
        if (list[0]) setClubId(list[0].id);
      }).catch(() => {});
    } else if (user?.clubId) {
      setClubId(user.clubId);
    }
  }, [user]);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setSubmitting(true);
    try {
      const created = await campaignsApi.create({
        clubId: user?.role === "Admin" ? clubId || null : null,
        title,
        description,
        applicationDeadlineUtc: localInputToUtcIso(deadline),
        round1Title,
        round2Title,
      });
      router.push(`/admin/campaigns/${created.id}`);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : "Tạo đợt tuyển thất bại.");
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <RoleGuard allowedRoles={["Admin", "ClubManager"]}>
      <form onSubmit={(e) => void handleSubmit(e)} className="cp-card cp-stack" style={{ maxWidth: "680px" }}>
        <p className="cp-eyebrow">Ban tuyển CLB</p>
        <h1 style={{ margin: 0 }}>Tạo đợt tuyển 2 vòng phỏng vấn</h1>

        {error && <div role="alert" className="cp-alert cp-alert-danger">{error}</div>}

        {user?.role === "Admin" && (
          <div className="cp-field">
            <label htmlFor="clubId">Câu lạc bộ *</label>
            <select
              id="clubId"
              className="cp-select"
              required
              value={clubId}
              onChange={(e) => setClubId(e.target.value)}
            >
              {clubs.map((c) => (
                <option key={c.id} value={c.id}>{c.name}</option>
              ))}
            </select>
          </div>
        )}

        <div className="cp-field">
          <label htmlFor="title">Tên đợt tuyển *</label>
          <input
            id="title"
            className="cp-input"
            required
            placeholder="VD: Đợt tuyển thành viên Thu 2026"
            value={title}
            onChange={(e) => setTitle(e.target.value)}
          />
        </div>

        <div className="cp-field">
          <label htmlFor="description">Mô tả *</label>
          <textarea
            id="description"
            className="cp-textarea"
            required
            value={description}
            onChange={(e) => setDescription(e.target.value)}
          />
        </div>

        <div className="cp-field">
          <label htmlFor="deadline">Hạn nộp hồ sơ *</label>
          <input
            id="deadline"
            type="datetime-local"
            className="cp-input"
            required
            value={deadline}
            onChange={(e) => setDeadline(e.target.value)}
          />
        </div>

        <div className="cp-grid-2">
          <div className="cp-field">
            <label htmlFor="r1">Tên Vòng 1 *</label>
            <input
              id="r1"
              className="cp-input"
              required
              value={round1Title}
              onChange={(e) => setRound1Title(e.target.value)}
            />
          </div>
          <div className="cp-field">
            <label htmlFor="r2">Tên Vòng 2 *</label>
            <input
              id="r2"
              className="cp-input"
              required
              value={round2Title}
              onChange={(e) => setRound2Title(e.target.value)}
            />
          </div>
        </div>

        <div className="cp-row">
          <button type="submit" className="cp-btn cp-btn-primary" disabled={submitting}>
            {submitting ? "Đang tạo..." : "Tạo đợt tuyển"}
          </button>
          <Link href="/admin/campaigns" className="cp-btn">Hủy</Link>
        </div>
      </form>
    </RoleGuard>
  );
}
