import React from "react";
import { act } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { ApplicantBookingPanel } from "@/features/bookings/ApplicantBookingPanel";
import { ApiError } from "@/lib/api/client";
import type { ApplicationDto, BookingDto, InterviewSlotDto } from "@/types/api";

const baseApp: ApplicationDto = {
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
  status: "ApprovedForRound1",
  createdAtUtc: "2026-12-01T08:00:00Z",
};

const sampleSlots: InterviewSlotDto[] = [
  {
    id: "slot-r1",
    campaignId: "camp-1",
    roundNumber: 1,
    startTimeUtc: "2026-12-10T02:00:00Z",
    endTimeUtc: "2026-12-10T03:00:00Z",
    location: "Phòng 203",
    capacity: 2,
    bookedCount: 1,
    availableSeats: 1,
    interviewers: [{ id: "int-1", fullName: "Trần Minh", email: "int@clubpass.vn" }],
  },
  {
    id: "slot-r2",
    campaignId: "camp-1",
    roundNumber: 2,
    startTimeUtc: "2026-12-14T03:00:00Z",
    endTimeUtc: "2026-12-14T04:00:00Z",
    location: "Phòng 305",
    capacity: 1,
    bookedCount: 0,
    availableSeats: 1,
    interviewers: [{ id: "int-1", fullName: "Trần Minh", email: "int@clubpass.vn" }],
  },
];

describe("ApplicantBookingPanel", () => {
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

  it("locks Round 2 tab when status is ApprovedForRound1 and unlocks it when Round1Passed", () => {
    act(() => {
      root.render(
        <ApplicantBookingPanel
          application={baseApp}
          slots={sampleSlots}
          activeBookings={[]}
          onBook={vi.fn()}
          onReschedule={vi.fn()}
          onCancel={vi.fn()}
        />
      );
    });

    const round2Btn = container.querySelector(
      '[data-testid="tab-round-2"]'
    ) as HTMLButtonElement;
    expect(round2Btn).not.toBeNull();
    expect(round2Btn.disabled).toBe(true);

    act(() => {
      root.render(
        <ApplicantBookingPanel
          application={{ ...baseApp, status: "Round1Passed" }}
          slots={sampleSlots}
          activeBookings={[]}
          onBook={vi.fn()}
          onReschedule={vi.fn()}
          onCancel={vi.fn()}
        />
      );
    });

    const round2UnlockedBtn = container.querySelector(
      '[data-testid="tab-round-2"]'
    ) as HTMLButtonElement;
    expect(round2UnlockedBtn.disabled).toBe(false);
  });

  it("displays exact 409 Conflict message when last seat is already taken", async () => {
    const onBook = vi
      .fn<(slotId: string) => Promise<void>>()
      .mockRejectedValue(new ApiError(409, "Ca phỏng vấn đã hết chỗ."));

    act(() => {
      root.render(
        <ApplicantBookingPanel
          application={baseApp}
          slots={sampleSlots}
          activeBookings={[] as BookingDto[]}
          onBook={onBook}
          onReschedule={vi.fn()}
          onCancel={vi.fn()}
        />
      );
    });

    const bookBtn = container.querySelector(
      '[data-testid="book-slot-slot-r1"]'
    ) as HTMLButtonElement;
    expect(bookBtn).not.toBeNull();

    await act(async () => {
      bookBtn.click();
    });

    const alert = container.querySelector('[role="alert"]');
    expect(alert?.textContent).toContain("Ca phỏng vấn đã hết chỗ.");
  });
});
