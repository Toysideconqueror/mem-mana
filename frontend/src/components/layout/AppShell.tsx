"use client";

import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { getHomePathForRole, ROLE_LABELS } from "@/lib/permissions/roles";
import { useAuth } from "@/providers/AuthProvider";

export function AppShell({ children }: { children: React.ReactNode }) {
  const pathname = usePathname();
  const router = useRouter();
  const { user, theme, toggleTheme, logout } = useAuth();

  const handleLogout = () => {
    logout();
    router.push("/login");
  };

  return (
    <>
      <header className="cp-nav-wrap">
        <nav className="cp-nav" aria-label="Điều hướng chính">
          <Link href="/" className="cp-brand">
            <span className="cp-brand-dot" aria-hidden="true" />
            ClubPass
          </Link>

          <div className="cp-nav-links">
            <Link
              href="/campaigns"
              className={`cp-nav-link ${pathname.startsWith("/campaigns") ? "active" : ""}`}
            >
              Đợt tuyển
            </Link>
            <Link
              href="/clubs"
              className={`cp-nav-link ${pathname.startsWith("/clubs") ? "active" : ""}`}
            >
              Câu lạc bộ
            </Link>

            {user?.role === "Applicant" && (
              <>
                <Link
                  href="/my/applications"
                  className={`cp-nav-link ${pathname.startsWith("/my/applications") ? "active" : ""}`}
                >
                  Hồ sơ của tôi
                </Link>
                <Link
                  href="/my/interviews"
                  className={`cp-nav-link ${pathname.startsWith("/my/interviews") ? "active" : ""}`}
                >
                  Lịch phỏng vấn
                </Link>
              </>
            )}

            {user && user.role !== "Applicant" && (
              <Link
                href={getHomePathForRole(user.role)}
                className={`cp-nav-link ${pathname.startsWith("/admin") ? "active" : ""}`}
              >
                Cổng {ROLE_LABELS[user.role]}
              </Link>
            )}
          </div>

          <div className="cp-nav-actions">
            <button
              type="button"
              className="cp-btn cp-btn-sm"
              onClick={toggleTheme}
              aria-label="Chuyển giao diện sáng tối"
            >
              {theme === "dark" ? "Sáng" : "Tối"}
            </button>

            {user ? (
              <>
                <span className="cp-badge" title={user.email}>
                  {user.fullName} · {ROLE_LABELS[user.role]}
                </span>
                <button
                  type="button"
                  className="cp-btn cp-btn-sm"
                  onClick={handleLogout}
                >
                  Đăng xuất
                </button>
              </>
            ) : (
              <>
                <Link href="/login" className="cp-btn cp-btn-sm">
                  Đăng nhập
                </Link>
                <Link href="/register" className="cp-btn cp-btn-primary cp-btn-sm">
                  Đăng ký
                </Link>
              </>
            )}
          </div>
        </nav>
      </header>

      <main className="cp-main">
        <div className="container">{children}</div>
      </main>
    </>
  );
}
