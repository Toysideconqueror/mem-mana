"use client";

import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { useAuth } from "@/providers/AuthProvider";

export function AppShell({ children }: { children: React.ReactNode }) {
  const pathname = usePathname();
  const router = useRouter();
  const { me, theme, toggleTheme, logout } = useAuth();

  const handleLogout = () => {
    logout();
    router.push("/");
  };

  const link = (href: string, label: string, active: boolean) => (
    <Link href={href} className={`cp-nav-link ${active ? "active" : ""}`}>
      {label}
    </Link>
  );

  return (
    <>
      <header className="cp-nav-wrap">
        <nav className="cp-nav" aria-label="Điều hướng chính">
          <Link href="/" className="cp-brand">
            <span className="cp-brand-dot" aria-hidden="true" />
            ClubPass
          </Link>

          <div className="cp-nav-links">
            {link("/", "Đợt tuyển", pathname === "/" || pathname.startsWith("/campaigns") || pathname.startsWith("/clubs"))}
            {link("/status", "Tra cứu hồ sơ", pathname.startsWith("/status"))}
            {me && link("/staff", "Không gian nhân sự", pathname.startsWith("/staff"))}
          </div>

          <div className="cp-nav-actions">
            <button type="button" className="cp-btn cp-btn-sm" onClick={toggleTheme} aria-label="Chuyển giao diện sáng tối">
              {theme === "dark" ? "Sáng" : "Tối"}
            </button>
            {me ? (
              <>
                <span className="cp-badge" title={me.email}>
                  {me.name || me.email}
                  {me.isSystemAdmin ? " · Admin" : ""}
                </span>
                <button type="button" className="cp-btn cp-btn-sm" onClick={handleLogout}>
                  Đăng xuất
                </button>
              </>
            ) : (
              <Link href="/login" className="cp-btn cp-btn-sm">
                Nhân sự đăng nhập
              </Link>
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
