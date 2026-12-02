import React from "react";
import { act } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { AdminSidebar } from "@/components/layout/AdminSidebar";
import { EvaluationForm } from "@/features/evaluations/EvaluationForm";
import type { SubmitEvaluationRequest } from "@/types/api";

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
});
