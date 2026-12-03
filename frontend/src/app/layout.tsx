import type { Metadata } from "next";
import { AppShell } from "@/components/layout/AppShell";
import { AuthProvider } from "@/providers/AuthProvider";
import "./globals.css";

export const metadata: Metadata = {
  title: "ClubPass · Tuyển thành viên CLB 2 vòng phỏng vấn",
  description:
    "Nền tảng quản lý tuyển thành viên câu lạc bộ với 2 vòng phỏng vấn, chống trùng lịch và phân quyền 4 vai trò.",
};

export default function RootLayout({
  children,
}: Readonly<{
  children: React.ReactNode;
}>) {
  return (
    <html lang="vi" data-theme="dark">
      <body>
        <AuthProvider>
          <AppShell>{children}</AppShell>
        </AuthProvider>
      </body>
    </html>
  );
}
