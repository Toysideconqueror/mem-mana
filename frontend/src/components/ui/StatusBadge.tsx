"use client";

import {
  APPLICATION_STATUS_LABELS,
  CAMPAIGN_STATUS_LABELS,
  RECOMMENDATION_LABELS,
  ROLE_LABELS,
} from "@/lib/permissions/roles";
import type {
  ApplicationStatus,
  CampaignStatus,
  EvaluationRecommendation,
  UserRole,
} from "@/types/api";

export function ApplicationStatusBadge({ status }: { status: ApplicationStatus }) {
  let tone = "";
  if (status === "Accepted" || status === "Round1Passed") tone = "cp-badge-ok";
  else if (status === "Rejected" || status === "Round1Failed") tone = "cp-badge-danger";
  else if (status === "Round1Booked" || status === "Round2Booked") tone = "cp-badge-info";
  else if (status === "ApprovedForRound1") tone = "cp-badge-warn";

  return <span className={`cp-badge ${tone}`}>{APPLICATION_STATUS_LABELS[status]}</span>;
}

export function CampaignStatusBadge({ status }: { status: CampaignStatus }) {
  const tone =
    status === "Open"
      ? "cp-badge-ok"
      : status === "Closed"
        ? "cp-badge-danger"
        : "cp-badge-warn";
  return <span className={`cp-badge ${tone}`}>{CAMPAIGN_STATUS_LABELS[status]}</span>;
}

export function RoleBadge({ role }: { role: UserRole }) {
  const tone =
    role === "Admin"
      ? "cp-badge-danger"
      : role === "ClubManager"
        ? "cp-badge-info"
        : role === "Interviewer"
          ? "cp-badge-warn"
          : "";
  return <span className={`cp-badge ${tone}`}>{ROLE_LABELS[role]}</span>;
}

export function RecommendationBadge({
  recommendation,
}: {
  recommendation: EvaluationRecommendation;
}) {
  const tone =
    recommendation === "Pass"
      ? "cp-badge-ok"
      : recommendation === "Fail"
        ? "cp-badge-danger"
        : "cp-badge-warn";
  return <span className={`cp-badge ${tone}`}>{RECOMMENDATION_LABELS[recommendation]}</span>;
}
