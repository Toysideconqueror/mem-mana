import type {
  ApplicationStatus,
  CampaignStatus,
  EvaluationRecommendation,
  UserRole,
} from "@/types/api";

export const ROLE_LABELS: Record<UserRole, string> = {
  Admin: "Quản trị hệ thống",
  ClubManager: "Ban tuyển CLB",
  Interviewer: "Người đánh giá",
  Applicant: "Ứng viên",
};

export const CAMPAIGN_STATUS_LABELS: Record<CampaignStatus, string> = {
  Draft: "Bản nháp",
  Open: "Đang mở tuyển",
  Closed: "Đã đóng",
};

export const APPLICATION_STATUS_LABELS: Record<ApplicationStatus, string> = {
  Submitted: "Đã nộp hồ sơ",
  ApprovedForRound1: "Đủ điều kiện PV Vòng 1",
  Round1Booked: "Đã chọn ca Vòng 1",
  Round1Passed: "Đạt Vòng 1 · Mở Vòng 2",
  Round1Failed: "Không đạt Vòng 1",
  Round2Booked: "Đã chọn ca Vòng 2",
  Accepted: "Trúng tuyển",
  Rejected: "Không đạt",
};

export const RECOMMENDATION_LABELS: Record<EvaluationRecommendation, string> = {
  Pass: "Đề xuất Đạt",
  Consider: "Cân nhắc",
  Fail: "Không đạt",
};

export const ROUND_OUTCOME_LABELS: Record<string, string> = {
  Pending: "Đang chờ",
  Passed: "Đạt",
  Failed: "Không đạt",
  NotReached: "Chưa tới vòng",
};

export const FINAL_DECISION_LABELS: Record<string, string> = {
  Pending: "Đang chờ",
  Accepted: "Trúng tuyển",
  Rejected: "Không trúng tuyển",
};

export function formatRoundOutcome(outcome: string): string {
  return ROUND_OUTCOME_LABELS[outcome] ?? outcome;
}

export function formatFinalDecision(decision: string): string {
  return FINAL_DECISION_LABELS[decision] ?? decision;
}

export function getHomePathForRole(role: UserRole): string {
  switch (role) {
    case "Admin":
      return "/admin";
    case "ClubManager":
      return "/admin/campaigns";
    case "Interviewer":
      return "/admin/interviews";
    case "Applicant":
    default:
      return "/my/applications";
  }
}

export function canBookRound1(status: ApplicationStatus): boolean {
  return status === "ApprovedForRound1" || status === "Round1Booked";
}

export function isRound2Unlocked(status: ApplicationStatus): boolean {
  return status === "Round1Passed" || status === "Round2Booked";
}
