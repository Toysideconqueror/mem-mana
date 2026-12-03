"use client";

import { Skeleton } from "@/components/ui/Skeleton";
import Link from "next/link";
import { useParams, useRouter } from "next/navigation";
import { useEffect, useState } from "react";
import { RoleGuard } from "@/components/ui/RoleGuard";
import { ApiError, campaignsApi } from "@/lib/api/client";
import { localInputToUtcIso, utcIsoToLocalInput } from "@/lib/date-time/format";

export default function AdminEditCampaignPage() {
  const { campaignId } = useParams<{ campaignId: string }>();
  const router = useRouter();
  const [title, setTitle] = useState("");
  const [description, setDescription] = useState("");
  const [deadline, setDeadline] = useState("");
  const [round1Title, setRound1Title] = useState("");
  const [round2Title, setRound2Title] = useState("");
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    campaignsApi
      .getById(campaignId)
      .then((c) => {
        setTitle(c.title);
        setDescription(c.description);
        setDeadline(utcIsoToLocalInput(c.applicationDeadlineUtc));
        setRound1Title(c.round1Title);
        setRound2Title(c.round2Title);
      })
      .catch((err) => setError(err instanceof Error ? err.message : "Không tải được đợt tuyển."))
      .finally(() => setLoading(false));
  }, [campaignId]);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setSaving(true);
    try {
      await campaignsApi.update(campaignId, {
        title,
        description,
        applicationDeadlineUtc: localInputToUtcIso(deadline),
        round1Title,
        round2Title,
      });
      router.push(`/admin/campaigns/${campaignId}`);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : "Cập nhật thất bại.");
    } finally {
      setSaving(false);
    }
  };

  return (
    <RoleGuard allowedRoles={["Admin", "ClubManager"]}>
      {loading ? (
        <Skeleton lines={4} />
      ) : (
        <form onSubmit={(e) => void handleSubmit(e)} className="cp-card cp-stack" style={{ maxWidth: "680px" }}>
          <p className="cp-eyebrow">Chỉnh sửa đợt tuyển</p>
          <h1 style={{ margin: 0 }}>{title}</h1>
          {error && <div className="cp-alert cp-alert-danger">{error}</div>}

          <div className="cp-field">
            <label htmlFor="title">Tên đợt tuyển</label>
            <input id="title" className="cp-input" required value={title} onChange={(e) => setTitle(e.target.value)} />
          </div>
          <div className="cp-field">
            <label htmlFor="desc">Mô tả</label>
            <textarea id="desc" className="cp-textarea" required value={description} onChange={(e) => setDescription(e.target.value)} />
          </div>
          <div className="cp-field">
            <label htmlFor="deadline">Hạn nộp</label>
            <input id="deadline" type="datetime-local" className="cp-input" required value={deadline} onChange={(e) => setDeadline(e.target.value)} />
          </div>
          <div className="cp-grid-2">
            <div className="cp-field">
              <label htmlFor="r1">Tên Vòng 1</label>
              <input id="r1" className="cp-input" required value={round1Title} onChange={(e) => setRound1Title(e.target.value)} />
            </div>
            <div className="cp-field">
              <label htmlFor="r2">Tên Vòng 2</label>
              <input id="r2" className="cp-input" required value={round2Title} onChange={(e) => setRound2Title(e.target.value)} />
            </div>
          </div>
          <div className="cp-row">
            <button type="submit" className="cp-btn cp-btn-primary" disabled={saving}>
              {saving ? "Đang lưu..." : "Lưu thay đổi"}
            </button>
            <Link href={`/admin/campaigns/${campaignId}`} className="cp-btn">Quay lại</Link>
          </div>
        </form>
      )}
    </RoleGuard>
  );
}
