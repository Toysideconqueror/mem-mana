import React, { act } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { BookingPanel } from "@/features/applicant/BookingPanel";
import { stepsFor } from "@/features/applicant/StatusStepper";
import { ApiError, applicantApi } from "@/lib/api/client";
import type { MySlots } from "@/lib/api/types";

describe("applicant progress", () => {
  it("marks the failed step for each final status", () => {
    expect(stepsFor("SCREENING_FAILED")[1].state).toBe("failed");
    expect(stepsFor("INTERVIEW_BOOKED").map((s) => s.state)).toEqual(["done", "done", "done", "active", "pending"]);
    expect(stepsFor("ACCEPTED").every((s) => s.state === "done")).toBe(true);
    expect(stepsFor("REJECTED")[4].state).toBe("failed");
  });
});

const SLOTS: MySlots = {
  bookingDeadline: "2030-01-01T00:00:00Z",
  canBook: true,
  currentSlotId: null,
  slots: [
    { id: "s1", startAt: "2030-01-02T02:00:00Z", endAt: "2030-01-02T03:00:00Z", mode: "IN_PERSON", location: "A101", remainingSeats: 1, isFull: false },
    { id: "s2", startAt: "2030-01-02T04:00:00Z", endAt: "2030-01-02T05:00:00Z", mode: "IN_PERSON", location: "A102", remainingSeats: 0, isFull: true },
  ],
};

describe("BookingPanel", () => {
  let container: HTMLDivElement;
  let root: Root;

  beforeEach(() => {
    container = document.createElement("div");
    document.body.appendChild(container);
    root = createRoot(container);
  });

  afterEach(() => {
    act(() => root.unmount());
    container.remove();
    vi.restoreAllMocks();
  });

  const click = async (el: Element | null) => {
    await act(async () => {
      (el as HTMLElement).click();
    });
  };

  it("disables full slots and retries a lost booking with the same idempotency key", async () => {
    const book = vi
      .spyOn(applicantApi, "book")
      .mockRejectedValueOnce(new ApiError(0, "NETWORK_ERROR", "offline"))
      .mockResolvedValueOnce({
        replayed: true,
        booking: { bookingId: "b1", slotId: "s1", startAt: SLOTS.slots[0].startAt, endAt: SLOTS.slots[0].endAt, mode: "IN_PERSON", location: "A101", meetUrl: null },
      });
    const onChanged = vi.fn().mockResolvedValue(undefined);
    await act(async () => {
      root.render(<BookingPanel accessToken="t" slots={SLOTS} onChanged={onChanged} />);
    });

    const radios = container.querySelectorAll<HTMLInputElement>("input[type=radio]");
    expect(radios[1].disabled).toBe(true);
    await click(radios[0]);
    const button = [...container.querySelectorAll("button")].find((b) => b.textContent?.includes("Đặt ca"));
    await click(button!);
    expect(container.textContent).toContain("Không kết nối được");
    await click(button!);

    expect(book).toHaveBeenCalledTimes(2);
    expect(book.mock.calls[0][2]).toBe(book.mock.calls[1][2]);
    expect(container.textContent).toContain("Đã đặt");
    expect(onChanged).toHaveBeenCalled();
  });

  it("uses a new key after a definitive answer such as SLOT_FULL", async () => {
    const book = vi.spyOn(applicantApi, "book").mockRejectedValue(new ApiError(409, "SLOT_FULL", "full"));
    await act(async () => {
      root.render(<BookingPanel accessToken="t" slots={SLOTS} onChanged={() => Promise.resolve()} />);
    });
    await click(container.querySelector("input[type=radio]"));
    const button = [...container.querySelectorAll("button")].find((b) => b.textContent?.includes("Đặt ca"));
    await click(button!);
    await click(container.querySelector("input[type=radio]"));
    await click(button!);

    expect(container.textContent).toContain("hết chỗ");
    expect(book.mock.calls[0][2]).not.toBe(book.mock.calls[1][2]);
  });
});
