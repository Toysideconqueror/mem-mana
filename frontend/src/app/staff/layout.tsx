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
        <p className="cp-side-label">Chung</p>
        {item("/staff", "Tổng quan", true)}
        {interviews && item("/staff/schedule", "Lịch phỏng vấn của tôi")}
        {me.isSystemAdmin && (
          <>
            <p className="cp-side-label">Quản trị</p>
            {item("/staff/admin", "Quản trị hệ thống")}
          </>
        )}
        {me.clubs.length > 0 && (
          <>
            <p className="cp-side-label">Câu lạc bộ của tôi</p>
            {me.clubs.map((club) => item(`/staff/clubs/${club.clubId}`, club.name))}
          </>
        )}
      </aside>
      <section className="cp-stack">{children}</section>
    </div>
  );
}
