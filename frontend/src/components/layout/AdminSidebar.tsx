"use client";

import Link from "next/link";
import { ROLE_LABELS } from "@/lib/permissions/roles";
import type { UserRole } from "@/types/api";

interface AdminSidebarProps {
  role: UserRole;
  currentPath: string;
}

interface NavItem {
  href: string;
  label: string;
  roles: UserRole[];
}

const NAV_ITEMS: NavItem[] = [
  { href: "/admin", label: "Tổng quan", roles: ["Admin", "ClubManager", "Interviewer"] },
  { href: "/admin/clubs", label: "Quản lý CLB", roles: ["Admin"] },
  { href: "/admin/users", label: "Người dùng & Quyền", roles: ["Admin"] },
  { href: "/admin/roles", label: "Phân quyền nhanh", roles: ["Admin"] },
  { href: "/admin/campaigns", label: "Đợt tuyển (2 vòng)", roles: ["Admin", "ClubManager"] },
  { href: "/admin/interviews", label: "Lịch phỏng vấn của tôi", roles: ["Interviewer"] },
];

export function AdminSidebar({ role, currentPath }: AdminSidebarProps) {
  const visibleItems = NAV_ITEMS.filter((item) => item.roles.includes(role));

  return (
    <aside className="cp-sidebar" aria-label="Menu quản trị và ban tuyển">
      <div style={{ padding: "0.25rem 0.5rem 0.65rem" }}>
        <p className="cp-eyebrow">Không gian làm việc</p>
        <strong className="small">{ROLE_LABELS[role]}</strong>
      </div>

      {visibleItems.map((item) => {
        const isActive =
          item.href === "/admin"
            ? currentPath === "/admin"
            : currentPath.startsWith(item.href);

        return (
          <Link
            key={item.href}
            href={item.href}
            className={`cp-side-link ${isActive ? "active" : ""}`}
          >
            <span>{item.label}</span>
          </Link>
        );
      })}
    </aside>
  );
}
