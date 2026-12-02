"use client";

import { usePathname } from "next/navigation";
import { AdminSidebar } from "@/components/layout/AdminSidebar";
import { RoleGuard } from "@/components/ui/RoleGuard";
import { useAuth } from "@/providers/AuthProvider";

export default function AdminLayout({
  children,
}: Readonly<{
  children: React.ReactNode;
}>) {
  const pathname = usePathname();
  const { user } = useAuth();

  return (
    <RoleGuard allowedRoles={["Admin", "ClubManager", "Interviewer"]}>
      <div className="cp-admin-shell">
        {user && <AdminSidebar role={user.role} currentPath={pathname} />}
        <section className="cp-stack">{children}</section>
      </div>
    </RoleGuard>
  );
}
