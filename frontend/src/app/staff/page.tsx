"use client";

import Link from "next/link";
import { RoleBadge } from "@/components/ui/Badges";
import { InfoAlert } from "@/components/ui/Feedback";
import { useAuth } from "@/providers/AuthProvider";

export default function StaffHome() {
  const { me } = useAuth();
  if (!me) return null;

  return (
    <div className="cp-stack">
      <div className="cp-page-head">
        <div>
          <p className="cp-eyebrow">Xin chào</p>
          <h1>{me.name || me.email}</h1>
        </div>
      </div>
      {me.isSystemAdmin && (
        <InfoAlert>
          Bạn là quản trị hệ thống: tạo câu lạc bộ và cấp quyền Quản lý CLB tại <Link href="/staff/admin">Quản trị hệ thống</Link>.
        </InfoAlert>
      )}
      {me.clubs.length === 0 && !me.isSystemAdmin && (
        <InfoAlert>Tài khoản chưa có quyền ở CLB nào. Hãy liên hệ Quản lý CLB để được cấp quyền.</InfoAlert>
      )}
      <div className="cp-grid-2">
        {me.clubs.map((club) => (
          <Link
            key={club.clubId}
            // An interviewer-only club has no workspace: its work is the interview schedule.
            href={
              club.roles.includes("CLUB_MANAGER") || club.roles.includes("RECRUITER") ? `/staff/clubs/${club.clubId}` : "/staff/schedule"
            }
            className="cp-card cp-stack"
            style={{ textDecoration: "none" }}
          >
            <strong>{club.name}</strong>
            <span className="cp-row">
              {club.roles.map((role) => (
                <RoleBadge key={role} role={role} />
              ))}
            </span>
          </Link>
        ))}
      </div>
    </div>
  );
}
