"use client";

import { useRef, useState } from "react";
import { ErrorAlert, InfoAlert, SuccessAlert } from "@/components/ui/Feedback";
import { ApiError, applicantApi } from "@/lib/api/client";
import type { MySlots } from "@/lib/api/types";
import { formatDateTime, formatTimeRange } from "@/lib/date-time/format";
import { SLOT_MODE_LABELS } from "@/lib/labels";
import { newIdempotencyKey } from "@/lib/utils/idempotency";

/**
 * T14/T15 on the applicant side. One idempotency key per intended action (book slot X / change to slot X): a
 * retry after a lost answer reuses it, so the server books once; any definitive answer starts a fresh key.
 */
export function BookingPanel({
  accessToken,
  slots,
  onChanged,
}: {
  accessToken: string;
  slots: MySlots;
  onChanged: () => Promise<void>;
}) {
  const [selected, setSelected] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [done, setDone] = useState<string | null>(null);
  const pending = useRef<{ action: string; key: string } | null>(null);

  const isChange = slots.currentSlotId !== null;

  const submit = async () => {
    if (!selected) return;
    const action = `${isChange ? "change" : "book"}:${selected}`;
    if (pending.current?.action !== action) {
      pending.current = { action, key: newIdempotencyKey() };
    }
    setBusy(true);
    setError(null);
    setDone(null);
    try {
      const res = isChange
        ? await applicantApi.change(accessToken, selected, pending.current.key)
        : await applicantApi.book(accessToken, selected, pending.current.key);
      pending.current = null;
      setDone(
        `${isChange ? "Đã đổi sang" : "Đã đặt"} ca ${formatTimeRange(res.booking.startAt, res.booking.endAt)}. ` +
          "Email xác nhận đang được gửi tới bạn."
      );
      setSelected(null);
      await onChanged();
    } catch (err) {
      // A network error keeps the key so pressing again is a safe retry; a real answer does not.
      if (!(err instanceof ApiError && err.code === "NETWORK_ERROR")) pending.current = null;
      setError(err);
      if (err instanceof ApiError && err.code === "SLOT_FULL") await onChanged();
    } finally {
      setBusy(false);
    }
  };

  return (
    <section className="cp-card cp-stack">
      <div className="cp-between">
        <h2 style={{ margin: 0, fontSize: "1.15rem" }}>{isChange ? "Đổi ca phỏng vấn" : "Chọn ca phỏng vấn"}</h2>
        <span className="cp-badge">Hạn chọn/đổi: {formatDateTime(slots.bookingDeadline)}</span>
      </div>

      {done && <SuccessAlert>{done}</SuccessAlert>}
      <ErrorAlert error={error} />

      {!slots.canBook ? (
        <InfoAlert>Đã hết hạn chọn hoặc đổi ca. Nếu cần hỗ trợ, vui lòng liên hệ CLB.</InfoAlert>
      ) : slots.slots.length === 0 ? (
        <InfoAlert>CLB chưa mở ca phỏng vấn. Vui lòng quay lại sau.</InfoAlert>
      ) : (
        <>
          <div className="cp-stack" role="radiogroup" aria-label="Danh sách ca phỏng vấn">
            {slots.slots.map((slot) => {
              const current = slot.id === slots.currentSlotId;
              const disabled = current || slot.isFull;
              return (
                <label
                  key={slot.id}
                  className="cp-card-inner cp-between"
                  style={{
                    cursor: disabled ? "default" : "pointer",
                    opacity: slot.isFull && !current ? 0.55 : 1,
                    borderColor: selected === slot.id || current ? "var(--border-strong)" : undefined,
                  }}
                >
                  <span className="cp-row">
                    <input
                      type="radio"
                      name="slot"
                      value={slot.id}
                      disabled={disabled}
                      checked={selected === slot.id}
                      onChange={() => setSelected(slot.id)}
                    />
                    <span className="cp-stack" style={{ gap: "0.15rem" }}>
                      <strong>{formatTimeRange(slot.startAt, slot.endAt)}</strong>
                      <span className="small muted">
                        {SLOT_MODE_LABELS[slot.mode]}
                        {slot.location ? ` · ${slot.location}` : ""}
                      </span>
                    </span>
                  </span>
                  {current ? (
                    <span className="cp-badge cp-badge-info">Ca hiện tại</span>
                  ) : slot.isFull ? (
                    <span className="cp-badge cp-badge-danger">Hết chỗ</span>
                  ) : (
                    <span className="cp-badge cp-badge-ok">Còn {slot.remainingSeats} chỗ</span>
                  )}
                </label>
              );
            })}
          </div>
          <button
            type="button"
            className="cp-btn cp-btn-primary"
            disabled={!selected || busy}
            onClick={() => void submit()}
          >
            {busy ? "Đang xử lý..." : isChange ? "Đổi sang ca đã chọn" : "Đặt ca đã chọn"}
          </button>
          {isChange && (
            <p className="xsmall muted" style={{ margin: 0 }}>
              Nếu ca mới vừa hết chỗ, lịch cũ của bạn được giữ nguyên.
            </p>
          )}
        </>
      )}
    </section>
  );
}
