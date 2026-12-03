import React from "react";
import { act } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import ApplicationDetailPage from "@/app/(applicant)/my/applications/[applicationId]/page";
import {
  apiFetch,
  applicationsApi,
  clearStoredToken,
  getStoredToken,
  resultsApi,
  setStoredToken,
  UNAUTHORIZED_EVENT,
} from "@/lib/api/client";
import type { ApplicantResultDto, ApplicationDto } from "@/types/api";

vi.mock("next/navigation", () => ({
  useParams: () => ({ applicationId: "app-1" }),
}));

const mockApplicantUser = {
  id: "user-1",
  email: "applicant@clubpass.vn",
  fullName: "Trần Bảo Ngọc",
  role: "Applicant" as const,
  clubId: null,
};

vi.mock("@/providers/AuthProvider", () => ({
  useAuth: () => ({
    user: mockApplicantUser,
    token: "mock-token",
    isLoading: false,
    theme: "dark" as const,
    toggleTheme: vi.fn(),
    login: vi.fn(),
    register: vi.fn(),
    logout: vi.fn(),
    refreshMe: vi.fn(),
  }),
}));

const sampleApplication: ApplicationDto = {
  id: "app-1",
  campaignId: "camp-1",
  campaignTitle: "Đợt tuyển Thu 2026",
  clubId: "club-1",
  clubName: "CLB Truyền thông",
  applicantId: "user-1",
  applicantName: "Trần Bảo Ngọc",
  applicantEmail: "applicant@clubpass.vn",
  studentCode: "SE180123",
  motivation: "Đam mê truyền thông",
  portfolioUrl: null,
  status: "Accepted",
  createdAtUtc: "2026-12-01T08:00:00Z",
};

describe("Applicant public result localization", () => {
  let container: HTMLDivElement;
  let root: Root;

  beforeEach(() => {
    container = document.createElement("div");
    document.body.appendChild(container);
    root = createRoot(container);
  });

  afterEach(() => {
    act(() => {
      root.unmount();
    });
    container.remove();
    vi.restoreAllMocks();
  });

  it("renders localized Vietnamese labels for Accepted public results instead of raw English codes", async () => {
    const publicResult: ApplicantResultDto = {
      applicationId: "app-1",
      campaignId: "camp-1",
      campaignTitle: "Đợt tuyển Thu 2026",
      status: "Accepted",
      round1Outcome: "Passed",
      round2Outcome: "Passed",
      finalDecision: "Accepted",
    };

    vi.spyOn(applicationsApi, "getById").mockResolvedValue(sampleApplication);
    vi.spyOn(resultsApi, "getPublicResult").mockResolvedValue(publicResult);

    await act(async () => {
      root.render(<ApplicationDetailPage />);
    });
    await act(async () => {
      await Promise.resolve();
    });

    const resultCard = container.querySelector('[data-testid="public-result-card"]');
    const text = resultCard?.textContent ?? container.textContent ?? "";
    expect(text).toContain("Đạt");
    expect(text).toContain("Trúng tuyển");
    expect(text).not.toContain("Passed");
    expect(text).not.toContain("Accepted");
  });

  it("renders localized labels for Round1Failed (Failed / NotReached / Rejected)", async () => {
    const publicResult: ApplicantResultDto = {
      applicationId: "app-1",
      campaignId: "camp-1",
      campaignTitle: "Đợt tuyển Thu 2026",
      status: "Round1Failed",
      round1Outcome: "Failed",
      round2Outcome: "NotReached",
      finalDecision: "Rejected",
    };

    vi.spyOn(applicationsApi, "getById").mockResolvedValue({
      ...sampleApplication,
      status: "Round1Failed",
    });
    vi.spyOn(resultsApi, "getPublicResult").mockResolvedValue(publicResult);

    await act(async () => {
      root.render(<ApplicationDetailPage />);
    });
    await act(async () => {
      await Promise.resolve();
    });

    const text = container.textContent ?? "";
    expect(text).toContain("Không đạt");
    expect(text).toContain("Chưa tới vòng");
    expect(text).toContain("Không trúng tuyển");
    expect(text).not.toContain("NotReached");
    expect(text).not.toContain("Rejected");
  });
});

describe("apiFetch 401 session expiration handling", () => {
  afterEach(() => {
    clearStoredToken();
    vi.restoreAllMocks();
  });

  it("clears stored token and dispatches unauthorized event on 401 for authenticated endpoints", async () => {
    setStoredToken("expired-jwt");
    const onUnauthorized = vi.fn();
    window.addEventListener(UNAUTHORIZED_EVENT, onUnauthorized);

    vi.spyOn(globalThis, "fetch").mockResolvedValue(
      new Response(JSON.stringify({ detail: "Token expired" }), {
        status: 401,
        headers: { "Content-Type": "application/json" },
      })
    );

    await expect(apiFetch("/api/applications/mine")).rejects.toMatchObject({
      status: 401,
    });

    expect(getStoredToken()).toBeNull();
    expect(onUnauthorized).toHaveBeenCalledTimes(1);
    window.removeEventListener(UNAUTHORIZED_EVENT, onUnauthorized);
  });

  it("does not dispatch unauthorized redirect event on 401 from /api/auth/login", async () => {
    const onUnauthorized = vi.fn();
    window.addEventListener(UNAUTHORIZED_EVENT, onUnauthorized);

    vi.spyOn(globalThis, "fetch").mockResolvedValue(
      new Response(JSON.stringify({ detail: "Invalid credentials" }), {
        status: 401,
        headers: { "Content-Type": "application/json" },
      })
    );

    await expect(
      apiFetch("/api/auth/login", { method: "POST", body: "{}" })
    ).rejects.toMatchObject({ status: 401 });

    expect(onUnauthorized).not.toHaveBeenCalled();
    window.removeEventListener(UNAUTHORIZED_EVENT, onUnauthorized);
  });
});
