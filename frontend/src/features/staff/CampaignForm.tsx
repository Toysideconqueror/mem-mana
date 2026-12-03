"use client";

import { useState } from "react";
import { Field } from "@/components/forms/Field";
import { ErrorAlert } from "@/components/ui/Feedback";
import { ApiError } from "@/lib/api/client";
import type { Campaign, Schemas } from "@/lib/api/types";
import { localInputToUtcIso, utcIsoToLocalInput } from "@/lib/date-time/format";

/** T6 create / edit. Once published, only title and description may change (the API locks the schedule). */
export function CampaignForm({
  initial,
  scheduleLocked = false,
  submitLabel,
  onSubmit,
  onCancel,
}: {
  initial?: Campaign;
  scheduleLocked?: boolean;
  submitLabel: string;
  onSubmit: (body: Schemas["CampaignRequest"]) => Promise<void>;
  onCancel?: () => void;
}) {
  const [title, setTitle] = useState(initial?.title ?? "");
  const [description, setDescription] = useState(initial?.description ?? "");
  const [openAt, setOpenAt] = useState(utcIsoToLocalInput(initial?.openAt));
  const [closeAt, setCloseAt] = useState(utcIsoToLocalInput(initial?.closeAt));
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const fieldErrors = error instanceof ApiError ? error.fieldErrors : {};

  const submit = async (event: React.FormEvent) => {
    event.preventDefault();
    setBusy(true);
    setError(null);
    try {
      await onSubmit({
        title,
        description: description || null,
        openAt: scheduleLocked ? initial?.openAt ?? null : localInputToUtcIso(openAt),
        closeAt: scheduleLocked ? initial?.closeAt ?? null : localInputToUtcIso(closeAt),
      });
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  };

  return (
    <form className="cp-stack" onSubmit={(e) => void submit(e)}>
      <Field id="title" label="Tên đợt tuyển" error={fieldErrors.title}>
        <input id="title" className="cp-input" value={title} onChange={(e) => setTitle(e.target.value)} required />
      </Field>
      <Field id="description" label="Mô tả" error={fieldErrors.description}>
        <textarea id="description" className="cp-textarea" rows={3} value={description} onChange={(e) => setDescription(e.target.value)} />
      </Field>
      <div className="cp-grid-2">
        <Field id="openAt" label="Mở nhận hồ sơ" error={fieldErrors.openAt}>
          <input id="openAt" className="cp-input" type="datetime-local" value={openAt} disabled={scheduleLocked} onChange={(e) => setOpenAt(e.target.value)} required />
        </Field>
        <Field id="closeAt" label="Đóng nhận hồ sơ" error={fieldErrors.closeAt}>
          <input id="closeAt" className="cp-input" type="datetime-local" value={closeAt} disabled={scheduleLocked} onChange={(e) => setCloseAt(e.target.value)} required />
        </Field>
      </div>
      {scheduleLocked && <p className="xsmall muted" style={{ margin: 0 }}>Đợt tuyển đã công khai: chỉ sửa được tên và mô tả.</p>}
      <ErrorAlert error={Object.keys(fieldErrors).length === 0 ? error : null} />
      <div className="cp-row">
        <button type="submit" className="cp-btn cp-btn-primary cp-btn-sm" disabled={busy}>
          {busy ? "Đang lưu..." : submitLabel}
        </button>
        {onCancel && (
          <button type="button" className="cp-btn cp-btn-sm" onClick={onCancel}>
            Hủy
          </button>
        )}
      </div>
    </form>
  );
}
