import type { Metadata, Viewport } from "next";
import { Be_Vietnam_Pro, JetBrains_Mono } from "next/font/google";
import { AppShell } from "@/components/layout/AppShell";
import { AuthProvider } from "@/providers/AuthProvider";
import "./globals.css";

// Self-hosted by Next.js at build time: no render-blocking request to Google, and a size-adjusted
// fallback so text does not jump when the web font arrives. Only the weights the UI uses (400 body,
// 600 labels, 700 headings/strong, 800 brand) so fonts do not steal bandwidth from the page's JS.
const sans = Be_Vietnam_Pro({
  subsets: ["latin", "vietnamese"],
  weight: ["400", "600", "700", "800"],
  display: "swap",
  variable: "--font-sans",
});

// Small labels only: not preloaded, so it never competes with the critical path.
const mono = JetBrains_Mono({
  subsets: ["latin", "vietnamese"],
  weight: ["400"],
  display: "swap",
  preload: false,
  variable: "--font-mono",
});

export const metadata: Metadata = {
  title: "ClubPass · Tuyển thành viên CLB 2 vòng phỏng vấn",
  description:
    "Nền tảng quản lý tuyển thành viên câu lạc bộ với 2 vòng phỏng vấn, chống trùng lịch và phân quyền 4 vai trò.",
};

export const viewport: Viewport = {
  themeColor: [
    { media: "(prefers-color-scheme: dark)", color: "#050506" },
    { media: "(prefers-color-scheme: light)", color: "#ececee" },
  ],
};

// Runs before first paint so a saved light theme never flashes dark.
const themeScript = `try{var t=localStorage.getItem("cp-theme");if(t==="light"||t==="dark")document.documentElement.setAttribute("data-theme",t)}catch(e){}`;

export default function RootLayout({
  children,
}: Readonly<{
  children: React.ReactNode;
}>) {
  return (
    <html lang="vi" data-theme="dark" className={`${sans.variable} ${mono.variable}`} suppressHydrationWarning>
      <head>
        <script dangerouslySetInnerHTML={{ __html: themeScript }} />
      </head>
      <body>
        <div className="cp-backdrop" aria-hidden="true">
          <span className="cp-blob cp-blob-1" />
          <span className="cp-blob cp-blob-2" />
          <span className="cp-blob cp-blob-3" />
        </div>
        <AuthProvider>
          <AppShell>{children}</AppShell>
        </AuthProvider>
      </body>
    </html>
  );
}
