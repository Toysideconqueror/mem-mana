"use client";

import { useState } from "react";
import { ApiError } from "@/lib/api/client";
import { formatTimeRange } from "@/lib/date-time/format";
import { canBookRound1, isRound2Unlocked } from "@/lib/permissions/roles";
import type { ApplicationDto, BookingDto, InterviewSlotDto } from "@/types/api";

interface ApplicantBookingPanelProps {
  application: ApplicationDto;
  slots: InterviewSlotDto[];
  activeBookings: BookingDto[];
  onBook: (slotId: string) => Promise<void>;
  onReschedule: (bookingId: string, newSlotId: string) => Promise<void>;
  onCancel: (bookingId: string) => Promise<void>;
}

export function ApplicantBookingPanel({
  application,
  slots,
  activeBookings,
  onBook,
  onReschedule,
  onCancel,
}: ApplicantBookingPanelProps) {
  const round1Allowed = canBookRound1(application.status);
  const round2Allowed = isRound2Unlocked(application.status);

  const [selectedRound, setSelectedRound] = useState<1 | 2>(
    round2Allowed ? 2 : 1
  );
  const [busySlotId, setBusySlotId] = useState<string | null>(null);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [successMessage, setSuccessMessage] = useState<string | null>(null);

  const roundSlots = slots.filter((s) => s.roundNumber === selectedRound);
  const currentRoundBooking = activeBookings.find(
    (b) =>
      b.applicationId === application.id &&
      b.roundNumber === selectedRound &&
      b.status === "Active"
  );

  const canActInCurrentRound =
    selectedRound === 1 ? round1Allowed : round2Allowed;

  const handleAction = async (slotId: string) => {
    setErrorMessage(null);
    setSuccessMessage(null);
    setBusySlotId(slotId);
    try {
      if (currentRoundBooking) {
        await onReschedule(currentRoundBooking.id, slotId);
        setSuccessMessage("Đã đổi sang ca phỏng vấn mới thành công.");
      } else {
        await onBook(slotId);
        setSuccessMessage("Đã đặt ca phỏng vấn thành công.");
      }
    } catch (err) {
      if (err instanceof ApiError) {
        setErrorMessage(err.message);
      } else {
        setErrorMessage("Không thể đặt ca phỏng vấn. Vui lòng thử lại.");
      }
    } finally {
      setBusySlotId(null);
    }
  };

  const handleCancel = async (bookingId: string) => {
    setErrorMessage(null);
    setSuccessMessage(null);
    setBusySlotId(bookingId);
    try {
      await onCancel(bookingId);
      setSuccessMessage("Đã hủy lịch phỏng vấn.");
    } catch (err) {
      setErrorMessage(
        err instanceof ApiError ? err.message : "Không thể hủy lịch."
      );
    } finally {
      setBusySlotId(null);
    }
  };

  return (
    <div className="cp-stack">
      <div className="cp-between">
        <div className="cp-tabs" role="tablist" aria-label="Chọn vòng phỏng vấn">
          <button
            type="button"
            role="tab"
            data-testid="tab-round-1"
            aria-selected={selectedRound === 1}
            className={`cp-tab ${selectedRound === 1 ? "active" : ""}`}
            onClick={() => setSelectedRound(1)}
          >
            Vòng 1
          </button>
          <button
            type="button"
            role="tab"
            data-testid="tab-round-2"
            aria-selected={selectedRound === 2}
            disabled={!round2Allowed}
            className={`cp-tab ${selectedRound === 2 ? "active" : ""}`}
            onClick={() => setSelectedRound(2)}
          >
            Vòng 2 {!round2Allowed ? "(Khóa)" : ""}
          </button>
        </div>

        {!round2Allowed && (
          <span className="muted small">
            Vòng 2 chỉ mở sau khi Ban tuyển chốt bạn Đạt Vòng 1.
          </span>
        )}
      </div>

      {errorMessage && (
        <div role="alert" className="cp-alert cp-alert-danger">
          <strong>Xung đột lịch / Đặt ca thất bại:</strong> {errorMessage}
        </div>
      )}

      {successMessage && (
        <div role="status" className="cp-alert cp-alert-ok">
          {successMessage}
        </div>
      )}

      {currentRoundBooking && (
        <div className="cp-card-inner cp-between">
          <div>
            <p className="cp-eyebrow">Ca hiện tại của bạn · Vòng {selectedRound}</p>
            <strong>
              {formatTimeRange(
                currentRoundBooking.startTimeUtc,
                currentRoundBooking.endTimeUtc
              )}
            </strong>
            <p className="muted small" style={{ margin: "0.2rem 0 0" }}>
              Địa điểm: {currentRoundBooking.location}
            </p>
          </div>
          <button
            type="button"
            className="cp-btn cp-btn-danger cp-btn-sm"
            disabled={busySlotId !== null}
            onClick={() => void handleCancel(currentRoundBooking.id)}
          >
            Hủy ca này
          </button>
        </div>
      )}

      {roundSlots.length === 0 ? (
        <div className="cp-card-inner">
          <p className="muted">Chưa có ca phỏng vấn nào mở cho Vòng {selectedRound}.</p>
        </div>
      ) : (
        <div className="cp-grid-2">
          {roundSlots.map((slot) => {
            const isCurrentSlot = currentRoundBooking?.interviewSlotId === slot.id;
            const isFull = slot.availableSeats <= 0;
            const isBusy = busySlotId === slot.id;

            return (
              <article key={slot.id} className="cp-card-inner cp-stack">
                <div className="cp-between">
                  <strong>{formatTimeRange(slot.startTimeUtc, slot.endTimeUtc)}</strong>
                  <span
                    className={`cp-badge ${
                      isCurrentSlot
                        ? "cp-badge-info"
                        : isFull
                          ? "cp-badge-danger"
                          : "cp-badge-ok"
                    }`}
                  >
                    {isCurrentSlot
                      ? "Ca bạn đang giữ"
                      : isFull
                        ? "Hết chỗ"
                        : `Còn ${slot.availableSeats}/${slot.capacity} chỗ`}
                  </span>
                </div>

                <p className="muted small" style={{ margin: 0 }}>
                  Địa điểm: {slot.location}
                </p>

                {slot.interviewers.length > 0 && (
                  <p className="muted xsmall" style={{ margin: 0 }}>
                    Người đánh giá:{" "}
                    {slot.interviewers.map((i) => i.fullName).join(", ")}
                  </p>
                )}

                <div>
                  <button
                    type="button"
                    data-testid={`book-slot-${slot.id}`}
                    className={`cp-btn cp-btn-sm ${
                      isCurrentSlot ? "" : "cp-btn-primary"
                    }`}
                    disabled={
                      !canActInCurrentRound ||
                      isCurrentSlot ||
                      isFull ||
                      busySlotId !== null
                    }
                    onClick={() => void handleAction(slot.id)}
                  >
                    {isBusy
                      ? "Đang xử lý..."
                      : isCurrentSlot
                        ? "Đang giữ ca này"
                        : currentRoundBooking
                          ? "Đổi sang ca này"
                          : "Chọn ca này"}
                  </button>
                </div>
              </article>
            );
          })}
        </div>
      )}
    </div>
  );
}
