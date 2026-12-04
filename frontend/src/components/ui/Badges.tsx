import type { ApplicantStatus, CampaignStatus, RoundDecision, Schemas, StaffRole } from "@/lib/api/types";
import {
  APPLICANT_STATUS_LABELS,
  CAMPAIGN_STATUS_LABELS,
  DECISION_LABELS,
  EMAIL_STATUS_LABELS,
  ROLE_LABELS,
} from "@/lib/labels";

export function CampaignStatusBadge({ status }: { status: CampaignStatus }) {
  const tone = status === "PUBLISHED" ? "cp-badge-ok" : status === "CANCELLED" ? "cp-badge-danger" : status === "DRAFT" ? "cp-badge-warn" : "";
  return <span className={`cp-badge ${tone}`}>{CAMPAIGN_STATUS_LABELS[status]}</span>;
}

export function DecisionBadge({ decision, published }: { decision: RoundDecision | null | undefined; published?: boolean }) {
  if (!decision) return <span className="cp-badge">Chưa chấm</span>;
  const tone = decision === "PASS" ? "cp-badge-ok" : decision === "FAIL" ? "cp-badge-danger" : "cp-badge-warn";
  return (
    <span className={`cp-badge ${tone}`}>
      {DECISION_LABELS[decision]}
      {published ? " · đã công bố" : ""}
    </span>
  );
}

export function ApplicantStatusBadge({ status }: { status: ApplicantStatus }) {
  const tone =
    status === "ACCEPTED" || status === "INTERVIEW_INVITED"
      ? "cp-badge-ok"
      : status === "REJECTED" || status === "SCREENING_FAILED"
        ? "cp-badge-danger"
        : status === "INTERVIEW_BOOKED"
          ? "cp-badge-info"
          : "cp-badge-warn";
  return <span className={`cp-badge ${tone}`}>{APPLICANT_STATUS_LABELS[status]}</span>;
}

export function RoleBadge({ role }: { role: StaffRole }) {
  // Roles are not states: neutral chips, the manager one outlined so it stands out.
  const tone = role === "CLUB_MANAGER" ? "cp-badge-info" : "";
  return <span className={`cp-badge ${tone}`}>{ROLE_LABELS[role]}</span>;
}

export function EmailStatusBadge({ status }: { status: Schemas["EmailDeliveryStatus"] }) {
  const tone = status === "SENT" ? "cp-badge-ok" : status === "FAILED" ? "cp-badge-danger" : "cp-badge-warn";
  return <span className={`cp-badge ${tone}`}>{EMAIL_STATUS_LABELS[status]}</span>;
}
