"use client";

import Link from "next/link";
import { RoleBadge } from "@/components/ui/StatusBadge";
import { useAuth } from "@/providers/AuthProvider";

export default function AdminDashboardPage() {
  const { user } = useAuth();
  if (!user) return null;

  return (
    <div className="cp-stack">
      <div className="cp-card cp-stack">
        <div className="cp-between">
          <div>
            <p className="cp-eyebrow">Bảng điều khiển</p>
            <h1 style={{ margin: "0.2rem 0 0" }}>Xin chào, {user.fullName}</h1>
          </div>
          <RoleBadge role={user.role} />
        </div>
        {user.clubName && (
          <p className="muted small" style={{ margin: 0 }}>
            Đơn vị trực thuộc: <strong>{user.clubName}</strong>
          </p>
        )}
      </div>

      <div className="cp-grid-3">
        {user.role === "Admin" && (
          <>
            <article className="cp-card cp-stack">
              <p className="cp-eyebrow">Admin</p>
              <h2 style={{ margin: 0, fontSize: "1.1rem" }}>Quản lý Câu lạc bộ</h2>
              <p className="muted small" style={{ margin: 0 }}>
                Tạo mới và quản lý danh sách các CLB tham gia ClubPass.
              </p>
              <Link href="/admin/clubs" className="cp-btn cp-btn-primary cp-btn-sm">
                Mở danh sách CLB
              </Link>
            </article>
            <article className="cp-card cp-stack">
              <p className="cp-eyebrow">Admin</p>
              <h2 style={{ margin: 0, fontSize: "1.1rem" }}>Người dùng &amp; Phân quyền</h2>
              <p className="muted small" style={{ margin: 0 }}>
                Gán vai trò Ban tuyển CLB / Người đánh giá và gắn CLB phụ trách.
              </p>
              <Link href="/admin/users" className="cp-btn cp-btn-primary cp-btn-sm">
                Quản lý quyền
              </Link>
            </article>
          </>
        )}

        {(user.role === "Admin" || user.role === "ClubManager") && (
          <article className="cp-card cp-stack">
            <p className="cp-eyebrow">Ban tuyển CLB</p>
            <h2 style={{ margin: 0, fontSize: "1.1rem" }}>Đợt tuyển 2 vòng PV</h2>
            <p className="muted small" style={{ margin: 0 }}>
              Mở đợt tuyển, duyệt Vòng 1, xếp ca PV, phân công người chấm và công bố kết quả.
            </p>
            <Link href="/admin/campaigns" className="cp-btn cp-btn-primary cp-btn-sm">
              Quản lý đợt tuyển
            </Link>
          </article>
        )}

        {user.role === "Interviewer" && (
          <article className="cp-card cp-stack">
            <p className="cp-eyebrow">Người đánh giá</p>
            <h2 style={{ margin: 0, fontSize: "1.1rem" }}>Ca phỏng vấn được giao</h2>
            <p className="muted small" style={{ margin: 0 }}>
              Xem lịch ca Vòng 1 &amp; Vòng 2 được phân công, chấm điểm và ghi nhận xét nội bộ kín.
            </p>
            <Link href="/admin/interviews" className="cp-btn cp-btn-primary cp-btn-sm">
              Xem lịch của tôi
            </Link>
          </article>
        )}
      </div>
    </div>
  );
}
