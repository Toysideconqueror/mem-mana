"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { CampaignStatusBadge } from "@/components/ui/StatusBadge";
import { campaignsApi } from "@/lib/api/client";
import { formatDateTime } from "@/lib/date-time/format";
import { getHomePathForRole } from "@/lib/permissions/roles";
import { useAuth } from "@/providers/AuthProvider";
import type { CampaignDto } from "@/types/api";

export default function HomePage() {
  const { user } = useAuth();
  const [campaigns, setCampaigns] = useState<CampaignDto[]>([]);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    campaignsApi
      .list({ status: "Open" })
      .then((data) => setCampaigns(data.slice(0, 4)))
      .catch(() => setCampaigns([]))
      .finally(() => setLoading(false));
  }, []);

  return (
    <div className="cp-stack" style={{ gap: "2rem" }}>
      <section className="cp-card cp-stack" style={{ padding: "2.25rem" }}>
        <p className="cp-eyebrow">ClubPass · Tuyển thành viên CLB 2 vòng phỏng vấn</p>
        <h1 style={{ margin: 0, fontSize: "clamp(1.9rem, 3.6vw, 2.85rem)", letterSpacing: "-0.03em", lineHeight: 1.15 }}>
          Mùa tuyển 2 vòng phỏng vấn,
          <br />
          <span className="muted">không trùng lịch, không lộ nhận xét nội bộ.</span>
        </h1>
        <p className="muted" style={{ maxWidth: "660px", margin: 0 }}>
          Ứng viên tự chọn và đổi ca phỏng vấn ở cả Vòng 1 &amp; Vòng 2 với khóa giao dịch
          chống trùng chỗ cuối. Ban tuyển, Người đánh giá và Quản trị hệ thống làm việc
          tách quyền rõ ràng trên một nền tảng.
        </p>

        <div className="cp-row" style={{ marginTop: "0.5rem" }}>
          <Link href="/campaigns" className="cp-btn cp-btn-primary">
            Xem đợt tuyển đang mở
          </Link>
          {user ? (
            <Link href={getHomePathForRole(user.role)} className="cp-btn">
              Vào không gian của tôi
            </Link>
          ) : (
            <Link href="/login" className="cp-btn">
              Đăng nhập (4 vai trò demo)
            </Link>
          )}
        </div>
      </section>

      <section className="cp-grid-3">
        <article className="cp-card cp-stack">
          <p className="cp-eyebrow">01 / Vòng 1 &amp; Vòng 2</p>
          <h3 style={{ margin: 0 }}>Lộ trình phỏng vấn 2 vòng</h3>
          <p className="muted small" style={{ margin: 0 }}>
            Nộp hồ sơ → Duyệt Vòng 1 → Đặt ca PV Vòng 1 → Đạt Vòng 1 mới mở khóa đặt ca
            PV Vòng 2 → Công bố kết quả cuối.
          </p>
        </article>

        <article className="cp-card cp-stack">
          <p className="cp-eyebrow">02 / An toàn lịch &amp; chỗ</p>
          <h3 style={{ margin: 0 }}>Chống trùng giờ &amp; chỗ cuối</h3>
          <p className="muted small" style={{ margin: 0 }}>
            Khóa dòng PostgreSQL (`FOR UPDATE`) ngăn 2 ứng viên đặt cùng chỗ cuối và chặn
            phân công trùng giờ cho người đánh giá.
          </p>
        </article>

        <article className="cp-card cp-stack">
          <p className="cp-eyebrow">03 / Bảo mật 4 vai trò</p>
          <h3 style={{ margin: 0 }}>Nhận xét nội bộ tuyệt mật</h3>
          <p className="muted small" style={{ margin: 0 }}>
            Điểm rubric và nhận xét nội bộ chỉ hiển thị cho người đánh giá được phân công,
            Ban tuyển CLB đó và Admin — hoàn toàn ẩn với ứng viên.
          </p>
        </article>
      </section>

      <section className="cp-stack">
        <div className="cp-between">
          <div>
            <p className="cp-eyebrow">Đang mở đăng ký</p>
            <h2 style={{ margin: "0.2rem 0 0" }}>Các đợt tuyển nổi bật</h2>
          </div>
          <Link href="/campaigns" className="cp-btn cp-btn-sm">
            Xem tất cả
          </Link>
        </div>

        {loading ? (
          <div className="cp-card">
            <p className="muted">Đang tải danh sách đợt tuyển...</p>
          </div>
        ) : campaigns.length === 0 ? (
          <div className="cp-card">
            <p className="muted">
              Chưa có đợt tuyển đang mở (hoặc API backend chưa chạy). Bạn có thể đăng nhập
              bằng tài khoản <strong>Ban tuyển CLB</strong> để tạo đợt tuyển mới.
            </p>
          </div>
        ) : (
          <div className="cp-grid-2">
            {campaigns.map((camp) => (
              <article key={camp.id} className="cp-card cp-stack">
                <div className="cp-between">
                  <span className="cp-eyebrow">{camp.clubName}</span>
                  <CampaignStatusBadge status={camp.status} />
                </div>
                <h3 style={{ margin: 0 }}>{camp.title}</h3>
                <p className="muted small" style={{ margin: 0 }}>
                  {camp.description}
                </p>
                <div className="cp-card-inner small">
                  <div>Vòng 1: <strong>{camp.round1Title}</strong></div>
                  <div>Vòng 2: <strong>{camp.round2Title}</strong></div>
                  <div className="muted xsmall" style={{ marginTop: "0.35rem" }}>
                    Hạn nộp: {formatDateTime(camp.applicationDeadlineUtc)}
                  </div>
                </div>
                <div className="cp-row">
                  <Link href={`/campaigns/${camp.id}`} className="cp-btn cp-btn-sm">
                    Chi tiết
                  </Link>
                  <Link
                    href={`/campaigns/${camp.id}/apply`}
                    className="cp-btn cp-btn-primary cp-btn-sm"
                  >
                    Nộp hồ sơ
                  </Link>
                </div>
              </article>
            ))}
          </div>
        )}
      </section>
    </div>
  );
}
