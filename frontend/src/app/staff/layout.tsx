"use client";

import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { useEffect } from "react";
import { Skeleton } from "@/components/ui/Skeleton";
import { useAuth } from "@/providers/AuthProvider";

export default function StaffLayout({ children }: { children: React.ReactNode }) {
  const pathname = usePathname();
  const router = useRouter();
  const { me, isLoading } = useAuth();

  useEffect(() => {
    if (!isLoading && !me) router.replace(`/login?next=${encodeURIComponent(pathname)}`);
  }, [isLoading, me, pathname, router]);

  if (!me) return <Skeleton />;

  // Only an INTERVIEWER permission in a club gets interview slots (T13); SYSTEM_ADMIN never interviews.
  const interviews = me.clubs.some((club) => club.roles.includes("INTERVIEWER"));
  const item = (href: string, label: string, exact = false) => {
    const active = exact ? pathname === href : pathname.startsWith(href);
    return (
      <Link key={href} href={href} className={`cp-side-link ${active ? "active" : ""}`}>
        <span>{label}</span>
      </Link>
    );
  };

  return (
    <div className="cp-admin-shell">
      <aside className="cp-sidebar" aria-label="Menu nhân sự">
        <div style={{ padding: "0.25rem 0.5rem 0.65rem" }}>
          <p className="cp-eyebrow">Không gian nhân sự</p>
          <strong className="small">{me.email}</strong>
        </div>
        {item("/staff", "Tổng quan", true)}
        {interviews && item("/staff/schedule", "Lịch phỏng vấn của tôi")}
        {me.isSystemAdmin && item("/staff/admin", "Quản trị hệ thống")}
        {me.clubs.map((club) => item(`/staff/clubs/${club.clubId}`, club.name))}
      </aside>
      <section className="cp-stack">{children}</section>
    </div>
  );
}
