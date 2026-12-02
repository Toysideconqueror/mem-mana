"use client";

import Link from "next/link";
import { getHomePathForRole, ROLE_LABELS } from "@/lib/permissions/roles";
import { useAuth } from "@/providers/AuthProvider";
import type { UserRole } from "@/types/api";

interface RoleGuardProps {
  allowedRoles: UserRole[];
  children: React.ReactNode;
}

export function RoleGuard({ allowedRoles, children }: RoleGuardProps) {
  const { user, isLoading } = useAuth();

  if (isLoading) {
    return (
      <div className="cp-card">
        <p className="muted">Đang kiểm tra phiên đăng nhập...</p>
      </div>
    );
  }

  if (!user) {
    return (
      <div className="cp-card cp-stack">
        <p className="cp-eyebrow">Yêu cầu đăng nhập</p>
        <h2>Bạn cần đăng nhập để truy cập trang này</h2>
        <div className="cp-row">
          <Link href="/login" className="cp-btn cp-btn-primary">
            Đi tới trang đăng nhập
          </Link>
          <Link href="/campaigns" className="cp-btn">
            Xem các đợt tuyển
          </Link>
        </div>
      </div>
    );
  }

  if (!allowedRoles.includes(user.role)) {
    return (
      <div className="cp-card cp-stack">
        <p className="cp-eyebrow">403 · Không đủ quyền</p>
        <h2>Tài khoản hiện tại ({ROLE_LABELS[user.role]}) không có quyền xem trang này</h2>
        <p className="muted">
          Quyền được phép: {allowedRoles.map((r) => ROLE_LABELS[r]).join(", ")}.
        </p>
        <div className="cp-row">
          <Link href={getHomePathForRole(user.role)} className="cp-btn cp-btn-primary">
            Quay về cổng của bạn
          </Link>
        </div>
      </div>
    );
  }

  return <>{children}</>;
}
