"use client";

import Link from "next/link";
import { ErrorAlert, EmptyState } from "@/components/ui/Feedback";
import { SkeletonList } from "@/components/ui/Skeleton";
import { CampaignCard } from "@/features/public/CampaignCard";
import { publicApi } from "@/lib/api/client";
import { useApiQuery } from "@/lib/api/query";

export default function HomePage() {
  const campaigns = useApiQuery("public:campaigns", () => publicApi.campaigns());
  const clubs = useApiQuery("public:clubs", () => publicApi.clubs());

  return (
    <div className="cp-stack" style={{ gap: "2rem" }}>
      <section className="cp-page-head">
        <div>
          <p className="cp-eyebrow">ClubPass · Tuyển thành viên CLB</p>
          <h1>Ứng tuyển CLB qua 2 vòng: xét hồ sơ và phỏng vấn</h1>
          <p className="muted" style={{ maxWidth: 640 }}>
            Không cần tạo tài khoản. Sau khi nộp hồ sơ, bạn nhận email có liên kết tra cứu riêng để theo dõi kết
            quả và tự chọn ca phỏng vấn.
          </p>
        </div>
        <Link href="/status" className="cp-btn">
          Tôi đã nộp hồ sơ
        </Link>
      </section>

      <section className="cp-stack">
        <h2 style={{ margin: 0 }}>Đợt tuyển đang công khai</h2>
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
        <h2 style={{ margin: 0 }}>Câu lạc bộ</h2>
        <ErrorAlert error={clubs.error} />
        <div className="cp-grid-3">
          {clubs.data?.map((club) => (
            <Link key={club.id} href={`/clubs/${club.slug}`} className="cp-card cp-stack" style={{ textDecoration: "none" }}>
              <strong>{club.name}</strong>
              {club.description && <span className="muted small">{club.description}</span>}
            </Link>
          ))}
        </div>
      </section>
    </div>
  );
}
