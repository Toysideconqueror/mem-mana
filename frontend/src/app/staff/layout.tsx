"use client";

import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { useEffect, useState } from "react";
import { ErrorAlert } from "@/components/ui/Feedback";
import { Skeleton } from "@/components/ui/Skeleton";
import { useAuth } from "@/providers/AuthProvider";

export default function StaffLayout({ children }: { children: React.ReactNode }) {
  const pathname = usePathname();
  const router = useRouter();
  const { me, isLoading, isConfirmed, sessionError, refreshMe, logout } = useAuth();
  const [retrying, setRetrying] = useState(false);
  // Campaign pages carry ?club=<id>; read it after render (useSearchParams would need a Suspense boundary here).
  const [clubFromQuery, setClubFromQuery] = useState<string | null>(null);

  useEffect(() => {
    if (!isLoading && !me) router.replace(`/login?next=${encodeURIComponent(pathname)}`);
  }, [isLoading, me, pathname, router]);

  useEffect(() => {
    setClubFromQuery(new URLSearchParams(window.location.search).get("club"));
  }, [pathname]);

  if (!me) return <Skeleton />;

  // The cached session could not be confirmed (API asleep, unreachable or failing): say so instead of showing
  // pages whose calls all fail, and always leave a way out.
  if (!isConfirmed && sessionError !== null) {
    const retry = async () => {
      setRetrying(true);
      await refreshMe();
      setRetrying(false);
    };
    return (
      <div className="cp-card cp-stack" style={{ maxWidth: 560, margin: "1rem auto" }}>
        <strong>Không tải được phiên đăng nhập</strong>
        <ErrorAlert error={sessionError} />
        <p className="small muted" style={{ margin: 0 }}>
          Máy chủ có thể đang khởi động lại (mất khoảng 1 phút). Hãy thử lại; nếu vẫn lỗi, đăng xuất rồi đăng nhập lại.
        </p>
        <div className="cp-row">
          <button type="button" className="cp-btn cp-btn-primary cp-btn-sm" disabled={retrying} onClick={() => void retry()}>
            {retrying ? "Đang thử lại..." : "Thử lại"}
          </button>
          <button
            type="button"
            className="cp-btn cp-btn-sm"
            onClick={() => {
              logout();
              router.replace(`/login?next=${encodeURIComponent(pathname)}`);
            }}
          >
            Đăng xuất
          </button>
        </div>
      </div>
    );
  }

  // Only an INTERVIEWER permission in a club gets interview slots (T13); SYSTEM_ADMIN never interviews.
  const interviews = me.clubs.some((club) => club.roles.includes("INTERVIEWER"));
  // Clubs with a workspace: an interviewer-only club has nothing there but a pointer to the schedule.
  const workspaces = me.clubs.filter((club) => club.roles.includes("CLUB_MANAGER") || club.roles.includes("RECRUITER"));

  const item = (href: string, label: string, active: boolean) => (
    <Link key={href} href={href} className={`cp-side-link ${active ? "active" : ""}`} aria-current={active ? "page" : undefined}>
      <span>{label}</span>
    </Link>
  );

  return (
    <div className="cp-admin-shell">
      <aside className="cp-sidebar" aria-label="Menu nhân sự">
        <div className="cp-side-group">
          {item("/staff", "Tổng quan", pathname === "/staff")}
          {interviews && item("/staff/schedule", "Lịch phỏng vấn của tôi", pathname.startsWith("/staff/schedule"))}
        </div>
        {me.isSystemAdmin && (
          <div className="cp-side-group">{item("/staff/admin", "Quản trị hệ thống", pathname.startsWith("/staff/admin"))}</div>
        )}
        {workspaces.length > 0 && (
          <div className="cp-side-group">
            <p className="cp-side-label">Câu lạc bộ của tôi</p>
            {workspaces.map((club) => {
              const href = `/staff/clubs/${club.clubId}`;
              return item(href, club.name, pathname.startsWith(href) || clubFromQuery === club.clubId);
            })}
          </div>
        )}
      </aside>
      <section className="cp-stack">{children}</section>
    </div>
  );
}
