import type {
  ApplicantStatus,
  CampaignStatus,
  RoundDecision,
  Schemas,
  StaffRole,
} from "@/lib/api/types";

export const ROLE_LABELS: Record<StaffRole, string> = {
  CLUB_MANAGER: "Quản lý CLB",
  RECRUITER: "Ban tuyển",
  INTERVIEWER: "Người phỏng vấn",
};

export const CAMPAIGN_STATUS_LABELS: Record<CampaignStatus, string> = {
  DRAFT: "Nháp",
  PUBLISHED: "Đang công khai",
  CLOSED: "Đã đóng",
  CANCELLED: "Đã hủy",
};

export const DECISION_LABELS: Record<RoundDecision, string> = {
  PENDING: "Chưa quyết định",
  PASS: "Đạt",
  FAIL: "Không đạt",
};

export const APPLICANT_STATUS_LABELS: Record<ApplicantStatus, string> = {
  SUBMITTED: "Đã nộp, chờ xét hồ sơ",
  SCREENING_FAILED: "Chưa qua vòng hồ sơ",
  INTERVIEW_INVITED: "Đã qua vòng hồ sơ, mời chọn ca phỏng vấn",
  INTERVIEW_BOOKED: "Đã đặt lịch phỏng vấn",
  ACCEPTED: "Trúng tuyển",
  REJECTED: "Chưa trúng tuyển",
};

export const SLOT_MODE_LABELS: Record<Schemas["SlotMode"], string> = {
  IN_PERSON: "Trực tiếp",
  ONLINE: "Trực tuyến",
};

export const EMAIL_TYPE_LABELS: Record<Schemas["EmailType"], string> = {
  APPLICATION_RECEIVED: "#1 Xác nhận nộp hồ sơ",
  INTERVIEW_INVITATION: "#2 Mời chọn ca",
  SCREENING_FAILED: "#3 Không qua vòng hồ sơ",
  BOOKING_CONFIRMED: "#4 Xác nhận / đổi ca",
  FINAL_RESULT: "#5 Kết quả cuối",
};

export const EMAIL_STATUS_LABELS: Record<Schemas["EmailDeliveryStatus"], string> = {
  SENDING: "Đang gửi",
  SENT: "Đã gửi",
  FAILED: "Lỗi",
};

export const BOOKING_ACTION_LABELS: Record<Schemas["BookingAction"], string> = {
  BOOKED: "Đặt ca",
  CHANGED: "Đổi ca",
  CANCELLED: "Ca bị hủy",
};

/** Friendly Vietnamese text for the API's stable error codes; falls back to the server message. */
const ERROR_TEXT: Record<string, string> = {
  SLOT_FULL: "Ca này vừa hết chỗ. Vui lòng chọn ca khác.",
  BOOKING_DEADLINE_PASSED: "Đã hết hạn chọn hoặc đổi ca phỏng vấn.",
  NOT_INVITED: "Hồ sơ chưa được mời phỏng vấn.",
  ALREADY_BOOKED: "Bạn đã có lịch phỏng vấn. Hãy dùng chức năng đổi ca.",
  PERMISSION_REVOKED: "Quyền truy cập của bạn ở CLB này đã bị thu hồi.",
  NETWORK_ERROR: "Không kết nối được máy chủ. Vui lòng thử lại sau ít phút.",
};

export function errorText(error: unknown, fallback = "Có lỗi xảy ra, vui lòng thử lại."): string {
  if (error && typeof error === "object" && "code" in error) {
    const code = String((error as { code: unknown }).code);
    if (ERROR_TEXT[code]) return ERROR_TEXT[code];
  }
  return error instanceof Error && error.message ? error.message : fallback;
}
