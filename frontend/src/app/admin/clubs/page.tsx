"use client";

import Link from "next/link";
import { RoleGuard } from "@/components/ui/RoleGuard";
import { SkeletonList } from "@/components/ui/Skeleton";
import { clubsApi } from "@/lib/api/client";
import { errorMessage, useApiQuery } from "@/lib/api/query";

export default function AdminClubsPage() {
  const query = useApiQuery("clubs:admin", () => clubsApi.list());
  const clubs = query.data ?? [];
  const loading = query.isLoading;
  const error = errorMessage(query.error, "Lỗi tải CLB.");

  return (
    <RoleGuard allowedRoles={["Admin"]}>
      <div className="cp-stack">
        <div className="cp-between">
          <div>
            <p className="cp-eyebrow">Admin · Câu lạc bộ</p>
            <h1 style={{ margin: "0.2rem 0 0" }}>Quản lý Câu lạc bộ</h1>
          </div>
          <Link href="/admin/clubs/create" className="cp-btn cp-btn-primary">
            + Tạo CLB mới
          </Link>
        </div>

        {error && <div className="cp-alert cp-alert-danger">{error}</div>}
        {loading ? (
          <SkeletonList count={2} />
        ) : (
          <div className="cp-card cp-table-wrap">
            <table className="cp-table">
              <thead>
                <tr>
                  <th>Tên CLB</th>
                  <th>Slug</th>
                  <th>Trạng thái</th>
                  <th>Thao tác</th>
                </tr>
              </thead>
              <tbody>
                {clubs.map((club) => (
                  <tr key={club.id}>
                    <td>
                      <strong>{club.name}</strong>
                      <div className="muted xsmall">{club.description}</div>
                    </td>
                    <td className="mono xsmall">{club.slug}</td>
                    <td>
                      <span className={`cp-badge ${club.isActive ? "cp-badge-ok" : "cp-badge-danger"}`}>
                        {club.isActive ? "Hoạt động" : "Tạm ngưng"}
                      </span>
                    </td>
                    <td>
                      <Link href={`/admin/clubs/${club.id}`} className="cp-btn cp-btn-sm">
                        Chỉnh sửa
                      </Link>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>
    </RoleGuard>
  );
}
