"use client";

import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { useEffect, useRef, useState } from "react";
import { useAuth } from "@/providers/AuthProvider";

/**
 * Top bar. Public pages show the applicant links; inside /staff the left sidebar is the navigation, so the
 * bar only keeps the brand ("Nhân sự"), a way back to the public site and the account menu.
 */
export function AppShell({ children }: { children: React.ReactNode }) {
  const pathname = usePathname();
  const inStaff = pathname.startsWith("/staff");
  const { me, theme, toggleTheme } = useAuth();

  const link = (href: string, label: string, active: boolean) => (
    <Link href={href} className={`cp-nav-link ${active ? "active" : ""}`} aria-current={active ? "page" : undefined}>
      {label}
    </Link>
  );

  return (
    <>
      <header className="cp-nav-wrap">
        <nav className={`cp-nav ${inStaff ? "cp-nav-staff" : ""}`} aria-label="Điều hướng chính">
          <Link href={inStaff ? "/staff" : "/"} className="cp-brand">
            <span className="cp-brand-dot" aria-hidden="true" />
            ClubPass
            {inStaff && <span className="cp-brand-tag">Nhân sự</span>}
          </Link>

          {!inStaff && (
            <div className="cp-nav-links">
              {link("/", "Đợt tuyển", pathname === "/" || pathname.startsWith("/campaigns") || pathname.startsWith("/clubs"))}
              {link("/status", "Tra cứu hồ sơ", pathname.startsWith("/status"))}
            </div>
          )}

          <div className="cp-nav-actions">
            {inStaff && (
              <Link href="/" className="cp-nav-link cp-hide-sm">
                Trang công khai
              </Link>
            )}
            <button
              type="button"
              className="cp-icon-btn"
              onClick={toggleTheme}
              aria-label={theme === "dark" ? "Chuyển sang giao diện sáng" : "Chuyển sang giao diện tối"}
              title={theme === "dark" ? "Giao diện sáng" : "Giao diện tối"}
            >
              <span aria-hidden="true">{theme === "dark" ? "☀" : "☾"}</span>
            </button>
            {me ? (
              <>
                {!inStaff && (
                  <Link href="/staff" className="cp-btn cp-btn-sm cp-btn-primary">
                    Không gian nhân sự
                  </Link>
                )}
                <AccountMenu />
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

function AccountMenu() {
  const pathname = usePathname();
  const router = useRouter();
  const { me, logout } = useAuth();
  const [open, setOpen] = useState(false);
  const ref = useRef<HTMLDivElement>(null);

  useEffect(() => setOpen(false), [pathname]);

  useEffect(() => {
    if (!open) return;
    const onPointer = (event: PointerEvent) => {
      if (!ref.current?.contains(event.target as Node)) setOpen(false);
    };
    const onKey = (event: KeyboardEvent) => {
      if (event.key === "Escape") setOpen(false);
    };
    document.addEventListener("pointerdown", onPointer);
    document.addEventListener("keydown", onKey);
    return () => {
      document.removeEventListener("pointerdown", onPointer);
      document.removeEventListener("keydown", onKey);
    };
  }, [open]);

  if (!me) return null;

  const display = me.name || me.email;
  const role = me.isSystemAdmin ? "Admin hệ thống" : me.clubs.length > 0 ? `Nhân sự · ${me.clubs.length} CLB` : "Chưa có quyền CLB";

  const handleLogout = () => {
    setOpen(false);
    logout();
    router.push("/");
  };

  return (
    <div className="cp-account" ref={ref}>
      <button
        type="button"
        className="cp-account-btn"
        aria-haspopup="menu"
        aria-expanded={open}
        onClick={() => setOpen((value) => !value)}
        title={me.email}
      >
        <span className="cp-avatar" aria-hidden="true">
          {display.trim().charAt(0).toUpperCase()}
        </span>
        <span className="cp-account-text cp-hide-sm">
          <span className="cp-account-name">{display}</span>
          <span className="cp-account-role">{role}</span>
        </span>
        <span className="cp-caret" aria-hidden="true">
          ▾
        </span>
      </button>
      {open && (
        <div className="cp-menu" role="menu">
          <div className="cp-menu-head">
            <strong>{display}</strong>
            {me.name && <span className="xsmall muted">{me.email}</span>}
            <span className="xsmall muted">{role}</span>
          </div>
          <Link href="/staff" className="cp-menu-item" role="menuitem">
            Không gian nhân sự
          </Link>
          <Link href="/" className="cp-menu-item" role="menuitem">
            Trang công khai
          </Link>
          <button type="button" className="cp-menu-item cp-menu-danger" role="menuitem" onClick={handleLogout}>
            Đăng xuất
          </button>
        </div>
      )}
    </div>
  );
}
