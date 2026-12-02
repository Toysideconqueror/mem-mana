"use client";

import { RoleGuard } from "@/components/ui/RoleGuard";
import { RoleBadge } from "@/components/ui/StatusBadge";
import { useAuth } from "@/providers/AuthProvider";

export default function MyProfilePage() {
  const { user } = useAuth();

  return (
    <RoleGuard allowedRoles={["Applicant", "Admin", "ClubManager", "Interviewer"]}>
      {user && (
        <div className="cp-card cp-stack" style={{ maxWidth: "600px" }}>
          <p className="cp-eyebrow">Hồ sơ tài khoản</p>
          <div className="cp-between">
            <h1 style={{ margin: 0 }}>{user.fullName}</h1>
            <RoleBadge role={user.role} />
          </div>
          <div className="cp-card-inner cp-stack small">
            <div><strong>Email:</strong> {user.email}</div>
            {user.studentCode && <div><strong>MSSV:</strong> {user.studentCode}</div>}
            {user.phone && <div><strong>Số điện thoại:</strong> {user.phone}</div>}
            {user.clubName && <div><strong>Câu lạc bộ:</strong> {user.clubName}</div>}
          </div>
        </div>
      )}
    </RoleGuard>
  );
}
