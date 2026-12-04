"use client";

import Link from "next/link";
import { useParams, useSearchParams } from "next/navigation";
import { Suspense, useState } from "react";
import { CampaignStatusBadge } from "@/components/ui/Badges";
import { ErrorAlert } from "@/components/ui/Feedback";
import { Skeleton } from "@/components/ui/Skeleton";
import { Tabs } from "@/components/ui/Tabs";
import { ApplicationsTab } from "@/features/staff/ApplicationsTab";
import { CriteriaTab } from "@/features/staff/CriteriaTab";
import { OverviewTab } from "@/features/staff/OverviewTab";
import { RoundTwoTab } from "@/features/staff/RoundTwoTab";
import { ScreeningTab } from "@/features/staff/ScreeningTab";
import { SlotsTab } from "@/features/staff/SlotsTab";
import { staffApi } from "@/lib/api/client";
import { useApiQuery } from "@/lib/api/query";
import { useAuth } from "@/providers/AuthProvider";

type Tab = "overview" | "applications" | "screening" | "slots" | "criteria" | "round2";

export default function CampaignWorkspacePage() {
  return (
    <Suspense fallback={<Skeleton />}>
      <CampaignWorkspace />
    </Suspense>
  );
}

function CampaignWorkspace() {
  const { campaignId } = useParams<{ campaignId: string }>();
  const search = useSearchParams();
  const { rolesIn } = useAuth();
  const clubFromLink = search.get("club");
  const preRoles = clubFromLink ? rolesIn(clubFromLink) : [];
  // Interviewers may not read campaign settings (API rule); they only get the applicants of their slots.
  const canReadCampaign = !clubFromLink || preRoles.includes("CLUB_MANAGER") || preRoles.includes("RECRUITER");
  const campaign = useApiQuery(canReadCampaign ? `campaign:${campaignId}` : null, () => staffApi.campaign(campaignId));
  const clubId = campaign.data?.clubId ?? clubFromLink ?? "";
  const roles = rolesIn(clubId);
  const isManager = roles.includes("CLUB_MANAGER");
  const isStaffLead = isManager || roles.includes("RECRUITER");
  const [tab, setTab] = useState<Tab>(isStaffLead || canReadCampaign ? "overview" : "applications");

  if (canReadCampaign && campaign.error) return <ErrorAlert error={campaign.error} />;
  if (canReadCampaign && !campaign.data) return <Skeleton />;
  const activeTab = isStaffLead ? tab : "applications";

  return (
    <div className="cp-stack">
      <div className="cp-page-head">
        <div>
          {clubId && (
            <Link href={`/staff/clubs/${clubId}`} className="cp-eyebrow">
              {campaign.data?.clubName ?? "Về CLB"}
            </Link>
          )}
          <h1>{campaign.data?.title ?? "Ứng viên trong ca của tôi"}</h1>
        </div>
        {campaign.data && <CampaignStatusBadge status={campaign.data.status} />}
      </div>

      {isStaffLead && (
        <Tabs<Tab>
          active={activeTab}
          onChange={setTab}
          items={[
            { key: "overview", label: "Tổng quan & thống kê" },
            { key: "applications", label: "Hồ sơ" },
            { key: "screening", label: "Vòng 1: xét hồ sơ" },
            { key: "slots", label: "Ca phỏng vấn" },
            { key: "criteria", label: "Tiêu chí & quyền xem phiếu" },
            { key: "round2", label: "Vòng 2: kết quả" },
          ]}
        />
      )}

      {activeTab === "overview" && campaign.data && (
        <OverviewTab campaign={campaign.data} isManager={isManager} onChanged={campaign.reload} />
      )}
      {activeTab === "applications" && <ApplicationsTab campaignId={campaignId} clubId={clubId} />}
      {activeTab === "screening" && <ScreeningTab campaignId={campaignId} clubId={clubId} isManager={isManager} />}
      {activeTab === "slots" && <SlotsTab campaignId={campaignId} clubId={clubId} isManager={isManager} />}
      {activeTab === "criteria" && <CriteriaTab campaignId={campaignId} clubId={clubId} isManager={isManager} />}
      {activeTab === "round2" && <RoundTwoTab campaignId={campaignId} clubId={clubId} isManager={isManager} />}
    </div>
  );
}
