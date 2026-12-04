import type { Schemas } from "./types";

const API_BASE_URL = (process.env.NEXT_PUBLIC_API_URL ?? "http://localhost:5000").replace(/\/+$/, "");

const TOKEN_STORAGE_KEY = "clubpass_access_token";

/** Header carrying the applicant's private status-link token (never stored server-side in clear). */
export const ACCESS_TOKEN_HEADER = "X-Access-Token";

/** Fired when a staff call gets 401: the AuthProvider signs out and sends the user to /login. */
export const UNAUTHORIZED_EVENT = "clubpass:unauthorized";

/** Error answer of the API: `{ code, message, details }` with a stable `code` the UI can switch on. */
export class ApiError extends Error {
  readonly status: number;
  readonly code: string;
  readonly details: unknown;

  constructor(status: number, code: string, message: string, details?: unknown) {
    super(message);
    this.name = "ApiError";
    this.status = status;
    this.code = code;
    this.details = details;
  }

  /** Field errors of a 400 answer, keyed in camelCase, e.g. `{ fullName: ["Bắt buộc"] }`. */
  get fieldErrors(): Record<string, string[]> {
    if (this.status !== 400 || !this.details || typeof this.details !== "object") {
      return {};
    }
    const result: Record<string, string[]> = {};
    for (const [key, value] of Object.entries(this.details as Record<string, unknown>)) {
      if (Array.isArray(value)) {
        const camel = key.length > 0 ? key[0].toLowerCase() + key.slice(1) : key;
        result[camel] = value.map(String);
      }
    }
    return result;
  }
}

export function getStoredToken(): string | null {
  if (typeof window === "undefined") {
    return null;
  }
  try {
    return window.localStorage.getItem(TOKEN_STORAGE_KEY);
  } catch {
    return null;
  }
}

/**
 * True when the staff JWT can no longer be used: past its `exp` (with a small margin for clock skew), or not a
 * readable JWT at all. Only the expiry is read here; the signature is the API's job.
 */
export function isTokenExpired(token: string, nowMs: number = Date.now()): boolean {
  try {
    const part = token.split(".")[1];
    if (!part) return true;
    const json = atob(part.replace(/-/g, "+").replace(/_/g, "/").padEnd(Math.ceil(part.length / 4) * 4, "="));
    const exp = (JSON.parse(json) as { exp?: unknown }).exp;
    return typeof exp !== "number" || exp * 1000 <= nowMs + 30_000;
  } catch {
    return true;
  }
}

export function setStoredToken(token: string | null): void {
  try {
    if (token) {
      window.localStorage.setItem(TOKEN_STORAGE_KEY, token);
    } else {
      window.localStorage.removeItem(TOKEN_STORAGE_KEY);
    }
  } catch {
    // storage unavailable (private mode): the session lives in memory only
  }
}

type Method = "GET" | "POST" | "PUT" | "DELETE";

interface RequestOptions {
  method?: Method;
  body?: unknown;
  /** Applicant status-link token: sent as X-Access-Token instead of the staff JWT. */
  accessToken?: string;
  /** Explicit staff JWT (defaults to the stored one). */
  token?: string | null;
  signal?: AbortSignal;
}

async function readError(response: Response): Promise<ApiError> {
  try {
    const body = (await response.json()) as { code?: string; message?: string; details?: unknown };
    return new ApiError(
      response.status,
      body.code ?? `HTTP_${response.status}`,
      body.message ?? "Có lỗi xảy ra, vui lòng thử lại.",
      body.details
    );
  } catch {
    return new ApiError(response.status, `HTTP_${response.status}`, "Có lỗi xảy ra, vui lòng thử lại.");
  }
}

export async function request<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const headers: Record<string, string> = { Accept: "application/json" };
  if (options.body !== undefined) {
    headers["Content-Type"] = "application/json";
  }
  if (options.accessToken) {
    headers[ACCESS_TOKEN_HEADER] = options.accessToken;
  } else {
    const token = options.token === undefined ? getStoredToken() : options.token;
    if (token) {
      headers.Authorization = `Bearer ${token}`;
    }
  }

  let response: Response;
  try {
    response = await fetch(`${API_BASE_URL}${path}`, {
      method: options.method ?? "GET",
      headers,
      body: options.body === undefined ? undefined : JSON.stringify(options.body),
      signal: options.signal,
      cache: "no-store",
    });
  } catch {
    throw new ApiError(0, "NETWORK_ERROR", "Không kết nối được máy chủ. Vui lòng thử lại sau ít phút.");
  }

  if (!response.ok) {
    const error = await readError(response);
    if (response.status === 401 && !options.accessToken && typeof window !== "undefined") {
      window.dispatchEvent(new Event(UNAUTHORIZED_EVENT));
    }
    throw error;
  }

  if (response.status === 204) {
    return undefined as T;
  }
  return (await response.json()) as T;
}

const get = <T>(path: string) => request<T>(path);
const post = <T>(path: string, body?: unknown) => request<T>(path, { method: "POST", body: body ?? {} });
const put = <T>(path: string, body: unknown) => request<T>(path, { method: "PUT", body });
const del = (path: string) => request<void>(path, { method: "DELETE" });
const qs = (params: Record<string, string | undefined>) => {
  const search = new URLSearchParams();
  Object.entries(params).forEach(([key, value]) => {
    if (value) search.set(key, value);
  });
  const text = search.toString();
  return text ? `?${text}` : "";
};

type S = Schemas;

/** Anonymous pages: clubs, open campaigns, applying. */
export const publicApi = {
  clubs: () => get<S["PublicClubResponse"][]>("/api/public/clubs"),
  club: (slug: string) => get<S["PublicClubResponse"]>(`/api/public/clubs/${encodeURIComponent(slug)}`),
  campaigns: (clubId?: string) => get<S["PublicCampaignResponse"][]>(`/api/public/campaigns${qs({ clubId })}`),
  campaign: (id: string) => get<S["PublicCampaignResponse"]>(`/api/public/campaigns/${id}`),
  apply: (campaignId: string, body: S["SubmitApplicationRequest"]) =>
    post<S["ApplicationSubmittedResponse"]>(`/api/public/campaigns/${campaignId}/applications`, body),
};

/** Applicant status page: every call carries the private token from the status link. */
export const applicantApi = {
  me: (accessToken: string) =>
    request<S["MyApplicationResponse"]>("/api/public/my-application", { accessToken }),
  slots: (accessToken: string) =>
    request<S["MySlotsResponse"]>("/api/public/my-application/slots", { accessToken }),
  book: (accessToken: string, slotId: string, idempotencyKey: string) =>
    request<S["MyBookingResponse"]>("/api/public/my-application/booking", {
      method: "POST",
      accessToken,
      body: { slotId, idempotencyKey },
    }),
  change: (accessToken: string, newSlotId: string, idempotencyKey: string) =>
    request<S["MyBookingResponse"]>("/api/public/my-application/booking/change", {
      method: "POST",
      accessToken,
      body: { newSlotId, idempotencyKey },
    }),
};

export const authApi = {
  google: (idToken: string) => post<S["SignInResponse"]>("/api/auth/google", { idToken }),
  devLogin: (email: string) => post<S["DevLoginResponse"]>("/api/dev/login", { email }),
  me: (token?: string) => request<S["MeResponse"]>("/api/me", { token }),
  schedule: () => get<S["ScheduleItemResponse"][]>("/api/me/schedule"),
};

export const staffApi = {
  // T4 permissions
  createClub: (body: S["CreateClubRequest"]) => post<S["PublicClubResponse"]>("/api/admin/clubs", body),
  grantManager: (clubId: string, email: string) =>
    post<S["StaffPermissionResponse"]>(`/api/admin/clubs/${clubId}/managers`, { email }),
  staff: (clubId: string) => get<S["StaffPermissionResponse"][]>(`/api/clubs/${clubId}/staff`),
  grantStaff: (clubId: string, email: string, role: "RECRUITER" | "INTERVIEWER") =>
    post<S["StaffPermissionResponse"]>(`/api/clubs/${clubId}/staff`, { email, role }),
  revokePermission: (permissionId: string) => post<void>(`/api/staff-permissions/${permissionId}/revoke`),

  // T6 campaigns
  campaigns: (clubId: string) => get<S["CampaignResponse"][]>(`/api/clubs/${clubId}/campaigns`),
  createCampaign: (clubId: string, body: S["CampaignRequest"]) =>
    post<S["CampaignResponse"]>(`/api/clubs/${clubId}/campaigns`, body),
  campaign: (id: string) => get<S["CampaignResponse"]>(`/api/campaigns/${id}`),
  updateCampaign: (id: string, body: S["CampaignRequest"]) => put<S["CampaignResponse"]>(`/api/campaigns/${id}`, body),
  campaignAction: (id: string, action: "publish" | "close" | "cancel") =>
    post<S["CampaignResponse"]>(`/api/campaigns/${id}/${action}`),

  // T8 applications
  applications: (campaignId: string, search?: string) =>
    get<S["ApplicationSummaryResponse"][]>(`/api/campaigns/${campaignId}/applications${qs({ search })}`),
  application: (id: string) => get<S["ApplicationDetailResponse"]>(`/api/applications/${id}`),

  // T10/T11 screening
  saveScreening: (applicationId: string, decision: S["RoundDecision"], note: string) =>
    put<S["ScreeningResultResponse"]>(`/api/applications/${applicationId}/screening-result`, { decision, note }),
  publishScreening: (campaignId: string, bookingDeadline: string) =>
    post<S["ScreeningPublishResponse"]>(`/api/campaigns/${campaignId}/screening/publish`, { bookingDeadline }),

  // T12/T13 slots and assignments
  slots: (campaignId: string) => get<S["SlotResponse"][]>(`/api/campaigns/${campaignId}/slots`),
  createSlot: (campaignId: string, body: S["SlotRequest"]) =>
    post<S["SlotResponse"]>(`/api/campaigns/${campaignId}/slots`, body),
  updateSlot: (slotId: string, body: S["SlotRequest"]) => put<S["SlotResponse"]>(`/api/slots/${slotId}`, body),
  cancelSlot: (slotId: string) => post<void>(`/api/slots/${slotId}/cancel`),
  assignments: (slotId: string) => get<S["AssignmentResponse"][]>(`/api/slots/${slotId}/assignments`),
  assign: (slotId: string, permissionId: string) =>
    post<S["AssignmentResponse"]>(`/api/slots/${slotId}/assignments`, { permissionId }),
  cancelAssignment: (assignmentId: string) => post<void>(`/api/assignments/${assignmentId}/cancel`),

  // T15 booking history
  bookingHistory: (applicationId: string) =>
    get<S["BookingHistoryResponse"][]>(`/api/applications/${applicationId}/booking-history`),

  // T16/T17 criteria, evaluations, view grants
  criteria: (campaignId: string) => get<S["CriterionResponse"][]>(`/api/campaigns/${campaignId}/criteria`),
  createCriterion: (campaignId: string, body: S["CreateCriterionRequest"]) =>
    post<S["CriterionResponse"]>(`/api/campaigns/${campaignId}/criteria`, body),
  updateCriterion: (campaignId: string, criterionId: string, body: S["UpdateCriterionRequest"]) =>
    put<S["CriterionResponse"]>(`/api/campaigns/${campaignId}/criteria/${criterionId}`, body),
  evaluations: (applicationId: string) =>
    get<S["EvaluationResponse"][]>(`/api/applications/${applicationId}/evaluations`),
  createEvaluation: (applicationId: string, body: S["SaveEvaluationRequest"]) =>
    post<S["EvaluationResponse"]>(`/api/applications/${applicationId}/evaluations`, body),
  updateEvaluation: (evaluationId: string, body: S["SaveEvaluationRequest"]) =>
    put<S["EvaluationResponse"]>(`/api/evaluations/${evaluationId}`, body),
  submitEvaluation: (evaluationId: string) => post<S["EvaluationResponse"]>(`/api/evaluations/${evaluationId}/submit`),
  viewers: (campaignId: string) => get<S["EvaluationViewerResponse"][]>(`/api/campaigns/${campaignId}/evaluation-viewers`),
  grantViewer: (campaignId: string, permissionId: string) =>
    post<S["EvaluationViewerResponse"]>(`/api/campaigns/${campaignId}/evaluation-viewers`, { permissionId }),
  revokeViewer: (campaignId: string, grantId: string) =>
    del(`/api/campaigns/${campaignId}/evaluation-viewers/${grantId}`),

  // T18 round 2
  interviewSummary: (campaignId: string) =>
    get<S["InterviewSummaryResponse"]>(`/api/campaigns/${campaignId}/interview-summary`),
  saveInterviewResult: (applicationId: string, body: S["SaveInterviewResultRequest"]) =>
    put<S["InterviewResultResponse"]>(`/api/applications/${applicationId}/interview-result`, body),
  publishInterview: (campaignId: string) =>
    post<S["InterviewPublishResponse"]>(`/api/campaigns/${campaignId}/interview/publish`),
  resultHistory: (applicationId: string) =>
    get<S["ResultHistoryResponse"][]>(`/api/applications/${applicationId}/result-history`),

  // T19 email log, T21 stats
  emailDeliveries: (clubId: string) => get<S["EmailDeliveryResponse"][]>(`/api/clubs/${clubId}/email-deliveries`),
  retryEmail: (deliveryId: string) => post<S["EmailDeliveryResponse"]>(`/api/email-deliveries/${deliveryId}/retry`),
  stats: (campaignId: string) => get<S["CampaignStatsResponse"]>(`/api/campaigns/${campaignId}/stats`),
};
