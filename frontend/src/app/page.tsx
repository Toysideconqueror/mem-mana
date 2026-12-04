"use client";

import Link from "next/link";
import { ErrorAlert, EmptyState } from "@/components/ui/Feedback";
import { SkeletonList } from "@/components/ui/Skeleton";
import { CampaignCard } from "@/features/public/CampaignCard";
import { publicApi } from "@/lib/api/client";
import { useApiQuery } from "@/lib/api/query";

const STEPS = [
  "Chọn đợt tuyển và nộp hồ sơ 7 trường, không cần tài khoản.",
  "Nhận email có liên kết tra cứu riêng để theo dõi hồ sơ.",
  "Qua vòng 1 thì tự chọn ca phỏng vấn còn chỗ.",
  "Xem kết quả vòng 2 ngay trên trang tra cứu.",
];

export default function HomePage() {
  const campaigns = useApiQuery("public:campaigns", () => publicApi.campaigns());
  const clubs = useApiQuery("public:clubs", () => publicApi.clubs());
  const open = campaigns.data?.filter((c) => c.isAcceptingApplications).length ?? 0;

  return (
    <div className="cp-stack" style={{ gap: "2.75rem" }}>
      <section className="cp-hero cp-glass">
        <p className="cp-eyebrow">ClubPass · Tuyển thành viên CLB</p>
        <h1>Ứng tuyển CLB qua 2 vòng</h1>
        <p className="muted">
          Vòng 1 xét hồ sơ, vòng 2 phỏng vấn. Sau khi nộp, bạn nhận email có liên kết tra cứu riêng để theo dõi kết quả
          và tự chọn ca phỏng vấn.
        </p>
        <div className="cp-hero-actions">
          <a href="#dot-tuyen" className="cp-btn cp-btn-primary">
            Xem đợt tuyển{open > 0 ? ` (${open} đang mở)` : ""}
          </a>
          <Link href="/status" className="cp-btn">
            Tôi đã nộp hồ sơ
          </Link>
        </div>
        <ol className="cp-steps">
          {STEPS.map((step, i) => (
            <li key={step}>
              <b>{i + 1}</b>
              <span>{step}</span>
            </li>
          ))}
        </ol>
      </section>

      <section className="cp-stack" id="dot-tuyen" style={{ scrollMarginTop: "6rem" }}>
        <div className="cp-section-head">
          <h2>Đợt tuyển đang công khai</h2>
          {campaigns.data && campaigns.data.length > 0 && <span className="small muted">{campaigns.data.length} đợt</span>}
        </div>
        <ErrorAlert error={campaigns.error} />
        {campaigns.isLoading ? (
          <SkeletonList count={2} />
        ) : campaigns.data && campaigns.data.length > 0 ? (
          <div className="cp-grid-2">
            {campaigns.data.map((campaign) => (
              <CampaignCard key={campaign.id} campaign={campaign} />
            ))}
          </div>
        ) : (
          !campaigns.error && <EmptyState>Hiện chưa có đợt tuyển nào được công khai.</EmptyState>
        )}
      </section>

      <section className="cp-stack">
        <div className="cp-section-head">
          <h2>Câu lạc bộ</h2>
          {clubs.data && clubs.data.length > 0 && <span className="small muted">{clubs.data.length} CLB</span>}
        </div>
        <ErrorAlert error={clubs.error} />
        {clubs.isLoading && <SkeletonList count={1} />}
        {clubs.data?.length === 0 && <EmptyState>Chưa có câu lạc bộ nào.</EmptyState>}
        {!!clubs.data?.length && (
          <div className="cp-grid-3">
            {clubs.data.map((club) => (
              <Link key={club.id} href={`/clubs/${club.slug}`} className="cp-card cp-stack" style={{ gap: "0.4rem" }}>
                <span className="cp-between">
                  <strong>{club.name}</strong>
                  <span aria-hidden="true" className="muted">
                    →
                  </span>
                </span>
                {club.description && <span className="muted small">{club.description}</span>}
              </Link>
            ))}
          </div>
        )}
      </section>
    </div>
  );
}
