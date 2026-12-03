import type {
  ApplicantResultDto,
  ApplicationDto,
  AssignedSlotDto,
  AssignmentDto,
  AssignUserRoleRequest,
  AuthResponse,
  BookingDto,
  CampaignDto,
  CampaignFunnelDto,
  CampaignStatus,
  ClubDto,
  CreateApplicationRequest,
  CreateCampaignRequest,
  CreateClubRequest,
  CreateInterviewSlotRequest,
  EvaluationPrivateDto,
  EvaluationSummaryRowDto,
  InterviewSlotDto,
  LoginRequest,
  RegisterRequest,
  SubmitEvaluationRequest,
  UpdateCampaignRequest,
  UpdateClubRequest,
  UserAdminDto,
  UserSummaryDto,
} from "@/types/api";

const API_BASE_URL = (
  process.env.NEXT_PUBLIC_API_URL ?? "http://localhost:5000"
).replace(/\/+$/, "");

const TOKEN_STORAGE_KEY = "clubpass_access_token";

export const UNAUTHORIZED_EVENT = "clubpass:unauthorized";

export class ApiError extends Error {
  status: number;

  constructor(status: number, message: string) {
    super(message);
    this.name = "ApiError";
    this.status = status;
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

export function setStoredToken(token: string): void {
  if (typeof window === "undefined") {
    return;
  }
  try {
    window.localStorage.setItem(TOKEN_STORAGE_KEY, token);
  } catch {
    // ignore storage errors in restricted browsing contexts
  }
}

export function clearStoredToken(): void {
  if (typeof window === "undefined") {
    return;
  }
  try {
    window.localStorage.removeItem(TOKEN_STORAGE_KEY);
  } catch {
    // ignore storage errors
  }
}

export async function apiFetch<T>(
  path: string,
  init?: RequestInit & { token?: string | null }
): Promise<T> {
  const token = init?.token !== undefined ? init.token : getStoredToken();
  const headers: Record<string, string> = {
    // Only requests with a body need a JSON content type. Leaving it off GETs keeps anonymous
    // GETs "simple" CORS requests, so the browser skips the extra OPTIONS round trip.
    ...(init?.body !== undefined ? { "Content-Type": "application/json" } : {}),
    ...(init?.headers as Record<string, string> | undefined),
  };

  if (token) {
    headers.Authorization = `Bearer ${token}`;
  }

  const response = await fetch(`${API_BASE_URL}${path}`, {
    ...init,
    headers,
  });

  if (!response.ok) {
    if (response.status === 401 && token && !path.startsWith("/api/auth/")) {
      clearStoredToken();
      if (typeof window !== "undefined") {
        window.dispatchEvent(new Event(UNAUTHORIZED_EVENT));
      }
    }

    let message = `Yêu cầu thất bại (${response.status}).`;
    try {
      const body = (await response.json()) as {
        detail?: string;
        title?: string;
        message?: string;
      };
      message = body.detail ?? body.message ?? body.title ?? message;
    } catch {
      // non-JSON error body
    }
    throw new ApiError(response.status, message);
  }

  if (response.status === 204) {
    return undefined as T;
  }

  return (await response.json()) as T;
}

export const authApi = {
  register: (payload: RegisterRequest) =>
    apiFetch<AuthResponse>("/api/auth/register", {
      method: "POST",
      body: JSON.stringify(payload),
    }),
  login: (payload: LoginRequest) =>
    apiFetch<AuthResponse>("/api/auth/login", {
      method: "POST",
      body: JSON.stringify(payload),
    }),
  me: (token?: string) => apiFetch<UserSummaryDto>("/api/auth/me", { token }),
};

export const clubsApi = {
  list: () => apiFetch<ClubDto[]>("/api/clubs"),
  getById: (clubId: string) => apiFetch<ClubDto>(`/api/clubs/${clubId}`),
  create: (payload: CreateClubRequest) =>
    apiFetch<ClubDto>("/api/clubs", {
      method: "POST",
      body: JSON.stringify(payload),
    }),
  update: (clubId: string, payload: UpdateClubRequest) =>
    apiFetch<ClubDto>(`/api/clubs/${clubId}`, {
      method: "PUT",
      body: JSON.stringify(payload),
    }),
};

export const accessControlApi = {
  listUsers: () => apiFetch<UserAdminDto[]>("/api/access-control/users"),
  assignRole: (userId: string, payload: AssignUserRoleRequest) =>
    apiFetch<UserAdminDto>(`/api/access-control/users/${userId}/role`, {
      method: "PUT",
      body: JSON.stringify(payload),
    }),
};

export const campaignsApi = {
  list: (params?: { clubId?: string; status?: CampaignStatus }) => {
    const query = new URLSearchParams();
    if (params?.clubId) query.set("clubId", params.clubId);
    if (params?.status) query.set("status", params.status);
    const qs = query.toString();
    return apiFetch<CampaignDto[]>(`/api/campaigns${qs ? `?${qs}` : ""}`);
  },
  getById: (campaignId: string) =>
    apiFetch<CampaignDto>(`/api/campaigns/${campaignId}`),
  create: (payload: CreateCampaignRequest) =>
    apiFetch<CampaignDto>("/api/campaigns", {
      method: "POST",
      body: JSON.stringify(payload),
    }),
  update: (campaignId: string, payload: UpdateCampaignRequest) =>
    apiFetch<CampaignDto>(`/api/campaigns/${campaignId}`, {
      method: "PUT",
      body: JSON.stringify(payload),
    }),
  updateStatus: (campaignId: string, status: CampaignStatus) =>
    apiFetch<CampaignDto>(`/api/campaigns/${campaignId}/status`, {
      method: "PATCH",
      body: JSON.stringify({ status }),
    }),
};

export const applicationsApi = {
  create: (payload: CreateApplicationRequest) =>
    apiFetch<ApplicationDto>("/api/applications", {
      method: "POST",
      body: JSON.stringify(payload),
    }),
  listMine: () => apiFetch<ApplicationDto[]>("/api/applications/mine"),
  getById: (applicationId: string) =>
    apiFetch<ApplicationDto>(`/api/applications/${applicationId}`),
  listByCampaign: (campaignId: string) =>
    apiFetch<ApplicationDto[]>(`/api/campaigns/${campaignId}/applications`),
  setRound1Eligibility: (applicationId: string, approve: boolean) =>
    apiFetch<ApplicationDto>(
      `/api/applications/${applicationId}/round1-eligibility`,
      {
        method: "PATCH",
        body: JSON.stringify({ approve }),
      }
    ),
};

export const slotsApi = {
  listByCampaign: (campaignId: string, roundNumber?: 1 | 2) => {
    const qs = roundNumber ? `?roundNumber=${roundNumber}` : "";
    return apiFetch<InterviewSlotDto[]>(
      `/api/campaigns/${campaignId}/interview-slots${qs}`
    );
  },
  create: (campaignId: string, payload: CreateInterviewSlotRequest) =>
    apiFetch<InterviewSlotDto>(
      `/api/campaigns/${campaignId}/interview-slots`,
      {
        method: "POST",
        body: JSON.stringify(payload),
      }
    ),
  remove: (slotId: string) =>
    apiFetch<void>(`/api/interview-slots/${slotId}`, {
      method: "DELETE",
    }),
};

export const assignmentsApi = {
  assign: (slotId: string, interviewerId: string) =>
    apiFetch<AssignmentDto>(`/api/interview-slots/${slotId}/interviewers`, {
      method: "POST",
      body: JSON.stringify({ interviewerId }),
    }),
  remove: (slotId: string, interviewerId: string) =>
    apiFetch<void>(
      `/api/interview-slots/${slotId}/interviewers/${interviewerId}`,
      {
        method: "DELETE",
      }
    ),
  listMine: () =>
    apiFetch<AssignedSlotDto[]>("/api/interviewer-assignments/mine"),
};

export const bookingsApi = {
  book: (applicationId: string, interviewSlotId: string) =>
    apiFetch<BookingDto>("/api/bookings", {
      method: "POST",
      body: JSON.stringify({ applicationId, interviewSlotId }),
    }),
  reschedule: (bookingId: string, newInterviewSlotId: string) =>
    apiFetch<BookingDto>(`/api/bookings/${bookingId}/reschedule`, {
      method: "PUT",
      body: JSON.stringify({ newInterviewSlotId }),
    }),
  cancel: (bookingId: string) =>
    apiFetch<void>(`/api/bookings/${bookingId}`, {
      method: "DELETE",
    }),
  listMine: () => apiFetch<BookingDto[]>("/api/bookings/mine"),
};

export const evaluationsApi = {
  submit: (payload: SubmitEvaluationRequest) =>
    apiFetch<EvaluationPrivateDto>("/api/evaluations", {
      method: "POST",
      body: JSON.stringify(payload),
    }),
  listByApplication: (applicationId: string, roundNumber?: 1 | 2) => {
    const qs = roundNumber ? `?roundNumber=${roundNumber}` : "";
    return apiFetch<EvaluationPrivateDto[]>(
      `/api/evaluations/application/${applicationId}${qs}`
    );
  },
  listByCampaign: (campaignId: string, roundNumber?: 1 | 2) => {
    const qs = roundNumber ? `?roundNumber=${roundNumber}` : "";
    return apiFetch<EvaluationSummaryRowDto[]>(
      `/api/campaigns/${campaignId}/evaluations${qs}`
    );
  },
};

export const resultsApi = {
  decideRound1: (applicationId: string, passed: boolean) =>
    apiFetch<ApplicationDto>(`/api/results/round1/${applicationId}`, {
      method: "POST",
      body: JSON.stringify({ passed }),
    }),
  decideFinal: (applicationId: string, accepted: boolean) =>
    apiFetch<ApplicationDto>(`/api/results/final/${applicationId}`, {
      method: "POST",
      body: JSON.stringify({ accepted }),
    }),
  getFunnel: (campaignId: string) =>
    apiFetch<CampaignFunnelDto>(`/api/results/campaign/${campaignId}/funnel`),
  getPublicResult: (applicationId: string) =>
    apiFetch<ApplicantResultDto>(
      `/api/results/application/${applicationId}/public`
    ),
};
