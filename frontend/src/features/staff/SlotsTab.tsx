"use client";

import { useState } from "react";
import { Field } from "@/components/forms/Field";
import { EmptyState, ErrorAlert, SuccessAlert } from "@/components/ui/Feedback";
import { ApiError, staffApi } from "@/lib/api/client";
import { useApiQuery } from "@/lib/api/query";
import type { Schemas, Slot, StaffPermission } from "@/lib/api/types";
import { formatTimeRange, localInputToUtcIso } from "@/lib/date-time/format";
import { SLOT_MODE_LABELS } from "@/lib/labels";

/** T12 slots (manager edits, recruiter reads) and T13 interviewer assignments with the time-conflict check. */
export function SlotsTab({ campaignId, clubId, isManager }: { campaignId: string; clubId: string; isManager: boolean }) {
  const slots = useApiQuery(`campaign:${campaignId}:slots`, () => staffApi.slots(campaignId));
  const staff = useApiQuery(isManager && clubId ? `club:${clubId}:staff` : null, () => staffApi.staff(clubId));
  const interviewers = (staff.data ?? []).filter((p) => p.role === "INTERVIEWER" && p.status === "ACTIVE");

  return (
    <div className="cp-stack">
      {isManager && <SlotForm campaignId={campaignId} onCreated={slots.reload} />}
      <ErrorAlert error={slots.error} />
      {slots.data?.length === 0 && <EmptyState>Chưa có ca phỏng vấn.</EmptyState>}
      {slots.data
        ?.slice()
        .sort((a, b) => a.startAt.localeCompare(b.startAt))
        .map((slot) => (
          <SlotCard key={slot.id} slot={slot} isManager={isManager} interviewers={interviewers} onChanged={slots.reload} />
        ))}
    </div>
  );
}

function SlotForm({ campaignId, onCreated }: { campaignId: string; onCreated: () => Promise<void> }) {
  const [start, setStart] = useState("");
  const [minutes, setMinutes] = useState(60);
  const [capacity, setCapacity] = useState(3);
  const [mode, setMode] = useState<Schemas["SlotMode"]>("IN_PERSON");
  const [place, setPlace] = useState("");
  const [error, setError] = useState<unknown>(null);
  const [done, setDone] = useState<string | null>(null);
  const fieldErrors = error instanceof ApiError ? error.fieldErrors : {};

  const submit = async (event: React.FormEvent) => {
    event.preventDefault();
    setError(null);
    setDone(null);
    const startAt = localInputToUtcIso(start);
    const endAt = startAt ? new Date(new Date(startAt).getTime() + minutes * 60_000).toISOString() : null;
    try {
      const slot = await staffApi.createSlot(campaignId, {
        startAt,
        endAt,
        capacity,
        mode,
        location: mode === "IN_PERSON" ? place : null,
        meetUrl: mode === "ONLINE" ? place : null,
        note: null,
      });
      setDone(`Đã tạo ca ${formatTimeRange(slot.startAt, slot.endAt)}.`);
      await onCreated();
    } catch (err) {
      setError(err);
    }
  };

  return (
    <form className="cp-card cp-stack" onSubmit={(e) => void submit(e)}>
      <strong>Tạo ca phỏng vấn</strong>
      <div className="cp-grid-3">
        <Field id="slot-start" label="Bắt đầu" error={fieldErrors.startAt}>
          <input id="slot-start" type="datetime-local" className="cp-input" value={start} onChange={(e) => setStart(e.target.value)} required />
        </Field>
        <Field id="slot-minutes" label="Thời lượng (phút)" error={fieldErrors.endAt}>
          <input id="slot-minutes" type="number" min={10} max={480} className="cp-input" value={minutes} onChange={(e) => setMinutes(Number(e.target.value))} />
        </Field>
        <Field id="slot-capacity" label="Sức chứa" error={fieldErrors.capacity}>
          <input id="slot-capacity" type="number" min={1} max={100} className="cp-input" value={capacity} onChange={(e) => setCapacity(Number(e.target.value))} />
        </Field>
        <Field id="slot-mode" label="Hình thức" error={fieldErrors.mode}>
          <select id="slot-mode" className="cp-select" value={mode} onChange={(e) => setMode(e.target.value as Schemas["SlotMode"])}>
            <option value="IN_PERSON">Trực tiếp</option>
            <option value="ONLINE">Trực tuyến (Google Meet)</option>
          </select>
        </Field>
        <Field
          id="slot-place"
          label={mode === "IN_PERSON" ? "Địa điểm" : "Link Google Meet"}
          error={mode === "IN_PERSON" ? fieldErrors.location : fieldErrors.meetUrl}
        >
          <input
            id="slot-place"
            className="cp-input"
            placeholder={mode === "IN_PERSON" ? "Phòng A101" : "https://meet.google.com/abc-defg-hij"}
            value={place}
            onChange={(e) => setPlace(e.target.value)}
            required
          />
        </Field>
      </div>
      {done && <SuccessAlert>{done}</SuccessAlert>}
      <ErrorAlert error={Object.keys(fieldErrors).length === 0 ? error : null} />
      <div>
        <button type="submit" className="cp-btn cp-btn-primary cp-btn-sm">
          Tạo ca
        </button>
      </div>
    </form>
  );
}

function SlotCard({
  slot,
  isManager,
  interviewers,
  onChanged,
}: {
  slot: Slot;
  isManager: boolean;
  interviewers: StaffPermission[];
  onChanged: () => Promise<void>;
}) {
  const assignments = useApiQuery(`slot:${slot.id}:assignments`, () => staffApi.assignments(slot.id));
  const [permissionId, setPermissionId] = useState("");
  const [capacity, setCapacity] = useState(slot.capacity);
  const [error, setError] = useState<unknown>(null);
  const cancelled = slot.status === "CANCELLED";
  const active = (assignments.data ?? []).filter((a) => a.status === "ACTIVE");

  const run = async (action: () => Promise<unknown>, reloadSlots = false) => {
    setError(null);
    try {
      await action();
      await assignments.reload();
      if (reloadSlots) await onChanged();
    } catch (err) {
      setError(err);
    }
  };

  return (
    <div className="cp-card cp-stack" style={{ opacity: cancelled ? 0.6 : 1 }}>
      <div className="cp-between">
        <span className="cp-stack" style={{ gap: "0.15rem" }}>
          <strong>{formatTimeRange(slot.startAt, slot.endAt)}</strong>
          <span className="small muted">
            {SLOT_MODE_LABELS[slot.mode]} · {slot.location ?? slot.meetUrl} · sức chứa {slot.capacity}
          </span>
        </span>
        {cancelled ? (
          <span className="cp-badge cp-badge-danger">Đã hủy</span>
        ) : (
          isManager && (
            <span className="cp-row">
              <input
                type="number"
                min={1}
                className="cp-input"
                style={{ width: 80 }}
                aria-label="Sức chứa mới"
                value={capacity}
                onChange={(e) => setCapacity(Number(e.target.value))}
              />
              <button
                type="button"
                className="cp-btn cp-btn-sm"
                onClick={() =>
                  void run(
                    () =>
                      staffApi.updateSlot(slot.id, {
                        startAt: slot.startAt,
                        endAt: slot.endAt,
                        capacity,
                        mode: slot.mode,
                        location: slot.location,
                        meetUrl: slot.meetUrl,
                        note: slot.note,
                      }),
                    true
                  )
                }
              >
                Lưu sức chứa
              </button>
              <button
                type="button"
                className="cp-btn cp-btn-danger cp-btn-sm"
                onClick={() => {
                  if (window.confirm("Hủy ca này? Các ứng viên đã đặt sẽ phải chọn ca khác.")) {
                    void run(() => staffApi.cancelSlot(slot.id), true);
                  }
                }}
              >
                Hủy ca
              </button>
            </span>
          )
        )}
      </div>
      <div className="cp-row">
        <span className="small">Người phỏng vấn:</span>
        {active.length === 0 && <span className="small muted">chưa phân công</span>}
        {active.map((a) => (
          <span key={a.id} className="cp-badge">
            {a.interviewerEmail}
            {isManager && !cancelled && (
              <button
                type="button"
                className="cp-btn cp-btn-sm"
                style={{ marginLeft: "0.4rem", padding: "0 0.4rem" }}
                aria-label={`Bỏ phân công ${a.interviewerEmail}`}
                onClick={() => void run(() => staffApi.cancelAssignment(a.id))}
              >
                ×
              </button>
            )}
          </span>
        ))}
      </div>
      {isManager && !cancelled && (
        <div className="cp-row">
          <select className="cp-select" aria-label="Chọn người phỏng vấn" value={permissionId} onChange={(e) => setPermissionId(e.target.value)}>
            <option value="">— Chọn người phỏng vấn —</option>
            {interviewers
              .filter((p) => !active.some((a) => a.permissionId === p.id))
              .map((p) => (
                <option key={p.id} value={p.id}>
                  {p.email}
                </option>
              ))}
          </select>
          <button
            type="button"
            className="cp-btn cp-btn-sm"
            disabled={!permissionId}
            onClick={() =>
              void run(async () => {
                await staffApi.assign(slot.id, permissionId);
                setPermissionId("");
              })
            }
          >
            Phân công
          </button>
        </div>
      )}
      <ErrorAlert error={error ?? assignments.error} />
    </div>
  );
}
