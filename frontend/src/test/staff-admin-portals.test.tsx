import React from "react";
import { act } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { AdminSidebar } from "@/components/layout/AdminSidebar";
import { EvaluationForm } from "@/features/evaluations/EvaluationForm";
import InterviewerSlotDetailPage from "@/app/admin/interviews/[slotId]/page";
import { assignmentsApi, evaluationsApi } from "@/lib/api/client";
import type {
  AssignedSlotDto,
  EvaluationPrivateDto,
  SubmitEvaluationRequest,
} from "@/types/api";

vi.mock("next/navigation", () => ({
  useParams: () => ({ slotId: "slot-1" }),
}));

vi.mock("@/providers/AuthProvider", () => ({
  useAuth: () => ({
    user: {
      id: "int-1",
      email: "int1@clubpass.vn",
      fullName: "Trần Minh",
      role: "Interviewer" as const,
      clubId: "club-1",
    },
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

describe("Staff & Admin Portals", () => {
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
  });

  it("shows Clubs & Users navigation only for Admin and hides them for Interviewer and ClubManager", () => {
    act(() => {
      root.render(<AdminSidebar role="Interviewer" currentPath="/admin/interviews" />);
    });
    expect(container.querySelector('a[href="/admin/clubs"]')).toBeNull();
    expect(container.querySelector('a[href="/admin/users"]')).toBeNull();
    expect(container.querySelector('a[href="/admin/interviews"]')).not.toBeNull();

    act(() => {
      root.render(<AdminSidebar role="ClubManager" currentPath="/admin/campaigns" />);
    });
    expect(container.querySelector('a[href="/admin/clubs"]')).toBeNull();
    expect(container.querySelector('a[href="/admin/campaigns"]')).not.toBeNull();

    act(() => {
      root.render(<AdminSidebar role="Admin" currentPath="/admin/clubs" />);
    });
    expect(container.querySelector('a[href="/admin/clubs"]')).not.toBeNull();
    expect(container.querySelector('a[href="/admin/users"]')).not.toBeNull();
  });

  it("submits rubric scores and private internal notes with privacy lock badge", async () => {
    const onSubmit = vi
      .fn<(payload: SubmitEvaluationRequest) => Promise<void>>()
      .mockResolvedValue();

    act(() => {
      root.render(
        <EvaluationForm
          applicationId="app-1"
          interviewSlotId="slot-1"
          applicantName="Trần Bảo Ngọc"
          onSubmit={onSubmit}
        />
      );
    });

    expect(container.textContent).toContain("Nhận xét nội bộ — ẩn với ứng viên");

    const notesInput = container.querySelector(
      'textarea[name="internalNotes"]'
    ) as HTMLTextAreaElement;
    expect(notesInput).not.toBeNull();

    act(() => {
      const setter = Object.getOwnPropertyDescriptor(
        HTMLTextAreaElement.prototype,
        "value"
      )?.set;
      setter?.call(notesInput, "Tư duy phản biện tốt, phù hợp vòng 2.");
      notesInput.dispatchEvent(new Event("input", { bubbles: true }));
    });

    const form = container.querySelector("form") as HTMLFormElement;
    await act(async () => {
      form.dispatchEvent(new Event("submit", { bubbles: true, cancelable: true }));
    });

    expect(onSubmit).toHaveBeenCalledTimes(1);
    expect(onSubmit).toHaveBeenCalledWith(
      expect.objectContaining({
        applicationId: "app-1",
        interviewSlotId: "slot-1",
        internalNotes: "Tư duy phản biện tốt, phù hợp vòng 2.",
      })
    );
  });

  it("prefills existing interviewer evaluation on re-open so re-submitting does not overwrite with defaults", async () => {
    const slot: AssignedSlotDto = {
      slotId: "slot-1",
      campaignId: "camp-1",
      campaignTitle: "Đợt tuyển Thu 2026",
      roundNumber: 1,
      startTimeUtc: "2026-12-10T02:00:00Z",
      endTimeUtc: "2026-12-10T03:00:00Z",
      location: "Phòng 203",
      capacity: 2,
      bookedCount: 1,
      applicants: [
        {
          applicationId: "app-1",
          applicantId: "u-1",
          applicantName: "Trần Bảo Ngọc",
          applicantEmail: "ngoc@clubpass.vn",
          studentCode: "SE180123",
          motivation: "Yêu thích thiết kế",
          portfolioUrl: null,
          status: "Round1Booked",
          hasMyEvaluation: true,
        },
      ],
    };

    const evaluations: EvaluationPrivateDto[] = [
      {
        id: "eval-other",
        applicationId: "app-1",
        interviewSlotId: "slot-1",
        interviewerId: "int-2",
        interviewerName: "Người chấm khác",
        roundNumber: 1,
        communicationScore: 5,
        technicalScore: 5,
        cultureFitScore: 5,
        totalScore: 5,
        recommendation: "Fail",
        internalNotes: "Nhận xét của người khác",
        updatedAtUtc: "2026-12-10T03:00:00Z",
      },
      {
        id: "eval-mine",
        applicationId: "app-1",
        interviewSlotId: "slot-1",
        interviewerId: "int-1",
        interviewerName: "Trần Minh",
        roundNumber: 1,
        communicationScore: 9.5,
        technicalScore: 7.5,
        cultureFitScore: 8.5,
        totalScore: 8.5,
        recommendation: "Consider",
        internalNotes: "Điểm mạnh giao tiếp, cần kiểm tra thêm thực hành.",
        updatedAtUtc: "2026-12-10T03:10:00Z",
      },
    ];

    const listMineSpy = vi
      .spyOn(assignmentsApi, "listMine")
      .mockResolvedValue([slot]);
    const listByAppSpy = vi
      .spyOn(evaluationsApi, "listByApplication")
      .mockResolvedValue(evaluations);
    const submitSpy = vi
      .spyOn(evaluationsApi, "submit")
      .mockResolvedValue(evaluations[1]);

    await act(async () => {
      root.render(<InterviewerSlotDetailPage />);
    });
    await act(async () => {
      await Promise.resolve();
    });

    expect(listMineSpy).toHaveBeenCalledTimes(1);
    expect(listByAppSpy).toHaveBeenCalledWith("app-1", 1);

    const commInput = container.querySelector(
      'input[name="communicationScore"]'
    ) as HTMLInputElement;
    const techInput = container.querySelector(
      'input[name="technicalScore"]'
    ) as HTMLInputElement;
    const fitInput = container.querySelector(
      'input[name="cultureFitScore"]'
    ) as HTMLInputElement;
    const recSelect = container.querySelector(
      'select[name="recommendation"]'
    ) as HTMLSelectElement;
    const notesTextarea = container.querySelector(
      'textarea[name="internalNotes"]'
    ) as HTMLTextAreaElement;

    expect(commInput.value).toBe("9.5");
    expect(techInput.value).toBe("7.5");
    expect(fitInput.value).toBe("8.5");
    expect(recSelect.value).toBe("Consider");
    expect(notesTextarea.value).toBe(
      "Điểm mạnh giao tiếp, cần kiểm tra thêm thực hành."
    );

    const form = container.querySelector("form") as HTMLFormElement;
    await act(async () => {
      form.dispatchEvent(new Event("submit", { bubbles: true, cancelable: true }));
    });

    expect(submitSpy).toHaveBeenCalledWith(
      expect.objectContaining({
        applicationId: "app-1",
        interviewSlotId: "slot-1",
        communicationScore: 9.5,
        technicalScore: 7.5,
        cultureFitScore: 8.5,
        recommendation: "Consider",
        internalNotes: "Điểm mạnh giao tiếp, cần kiểm tra thêm thực hành.",
      })
    );

    listMineSpy.mockRestore();
    listByAppSpy.mockRestore();
    submitSpy.mockRestore();
  });
});
