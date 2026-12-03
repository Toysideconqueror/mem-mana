"use client";

import Link from "next/link";
import { useState } from "react";
import { ErrorAlert, InfoAlert, SuccessAlert } from "@/components/ui/Feedback";
import { SkeletonList } from "@/components/ui/Skeleton";
import { publicApi, staffApi } from "@/lib/api/client";
import { useApiQuery } from "@/lib/api/query";
import { useAuth } from "@/providers/AuthProvider";

/** T4: the system admin grants CLUB_MANAGER by Gmail; managers then grant everyone else in their club. */
export default function AdminPage() {
  const { me } = useAuth();
  const clubs = useApiQuery("public:clubs", () => publicApi.clubs());
  const [emails, setEmails] = useState<Record<string, string>>({});
  const [error, setError] = useState<unknown>(null);
  const [done, setDone] = useState<string | null>(null);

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

  return (
    <div className="cp-stack">
      <div className="cp-page-head">
        <div>
          <p className="cp-eyebrow">Quản trị hệ thống</p>
          <h1>Cấp quyền Quản lý CLB</h1>
        </div>
      </div>
      {done && <SuccessAlert>{done}</SuccessAlert>}
      <ErrorAlert error={error ?? clubs.error} />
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
