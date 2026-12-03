"use client";

import { useParams } from "next/navigation";
import { ErrorAlert, EmptyState } from "@/components/ui/Feedback";
import { Skeleton } from "@/components/ui/Skeleton";
import { CampaignCard } from "@/features/public/CampaignCard";
import { publicApi } from "@/lib/api/client";
import { useApiQuery } from "@/lib/api/query";

export default function ClubPage() {
  const { slug } = useParams<{ slug: string }>();
  const club = useApiQuery(`public:club:${slug}`, () => publicApi.club(slug));
  const clubId = club.data?.id;
  const campaigns = useApiQuery(clubId ? `public:campaigns:${clubId}` : null, () => publicApi.campaigns(clubId));

  if (club.error) return <ErrorAlert error={club.error} />;
  if (!club.data) return <Skeleton />;

  return (
    <div className="cp-stack">
      <section className="cp-page-head">
        <div>
          <p className="cp-eyebrow">Câu lạc bộ</p>
          <h1>{club.data.name}</h1>
          {club.data.description && <p className="muted">{club.data.description}</p>}
        </div>
      </section>
      <ErrorAlert error={campaigns.error} />
      {campaigns.data && campaigns.data.length === 0 && <EmptyState>CLB chưa có đợt tuyển công khai.</EmptyState>}
      <div className="cp-grid-2">
        {campaigns.data?.map((campaign) => <CampaignCard key={campaign.id} campaign={campaign} />)}
      </div>
    </div>
  );
}
