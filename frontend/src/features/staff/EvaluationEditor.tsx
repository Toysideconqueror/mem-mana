"use client";

import { useState } from "react";
import { ErrorAlert, SuccessAlert } from "@/components/ui/Feedback";
import { ApiError, staffApi } from "@/lib/api/client";
import type { Criterion, Evaluation } from "@/lib/api/types";

/**
 * T16: the interviewer's own evaluation. Saving keeps it a private DRAFT; "Gửi phiếu" makes it final and
 * visible to the manager (and recruiters with a read grant). The API re-checks author and assignment.
 */
export function EvaluationEditor({
  applicationId,
  criteria,
  existing,
  onSaved,
}: {
  applicationId: string;
  criteria: Criterion[];
  existing: Evaluation | undefined;
  onSaved: () => Promise<void>;
}) {
  const initialScores = Object.fromEntries((existing?.scores ?? []).map((s) => [s.criterionId, String(s.score)]));
  const [scores, setScores] = useState<Record<string, string>>(initialScores);
  const [comment, setComment] = useState(existing?.comment ?? "");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [done, setDone] = useState<string | null>(null);
  const fieldErrors = error instanceof ApiError ? error.fieldErrors : {};
  const active = criteria.filter((c) => c.isActive);

  const body = () => ({
    comment: comment || null,
    scores: active
      .filter((c) => scores[c.id] !== undefined && scores[c.id] !== "")
      .map((c) => ({ criterionId: c.id, score: Number(scores[c.id]), comment: null })),
  });

  const save = async (submit: boolean) => {
    if (submit && !window.confirm("Gửi phiếu? Sau khi gửi bạn không sửa được nữa.")) return;
    setBusy(true);
    setError(null);
    setDone(null);
    try {
      const saved = existing
        ? await staffApi.updateEvaluation(existing.id, body())
        : await staffApi.createEvaluation(applicationId, body());
      if (submit) await staffApi.submitEvaluation(saved.id);
      setDone(submit ? "Đã gửi phiếu đánh giá." : "Đã lưu nháp.");
      await onSaved();
    } catch (err) {
      setError(err);
      await onSaved();
    } finally {
      setBusy(false);
    }
  };

  if (active.length === 0) {
    return <p className="small muted">Ban tuyển chưa cấu hình tiêu chí chấm cho đợt tuyển này.</p>;
  }

  return (
    <div className="cp-stack">
      {active.map((criterion, index) => {
        const sentIndex = body().scores.findIndex((s) => s.criterionId === criterion.id);
        const fieldError = sentIndex >= 0 ? fieldErrors[`scores[${sentIndex}].score`] : undefined;
        return (
          <div key={criterion.id} className="cp-row">
            <label htmlFor={`score-${criterion.id}`} className="small" style={{ minWidth: 160 }}>
              {index + 1}. {criterion.name}{" "}
              <span className="muted">
                ({criterion.minScore}–{criterion.maxScore})
              </span>
            </label>
            <input
              id={`score-${criterion.id}`}
              type="number"
              className="cp-input"
              style={{ width: 90 }}
              min={criterion.minScore}
              max={criterion.maxScore}
              value={scores[criterion.id] ?? ""}
              onChange={(e) => setScores((prev) => ({ ...prev, [criterion.id]: e.target.value }))}
            />
            {fieldError && <span className="xsmall" style={{ color: "var(--danger-fg)" }}>{fieldError.join(" ")}</span>}
          </div>
        );
      })}
      <textarea
        className="cp-textarea"
        rows={3}
        aria-label="Nhận xét chung"
        placeholder="Nhận xét chung (nội bộ, ứng viên không bao giờ thấy)"
        value={comment}
        onChange={(e) => setComment(e.target.value)}
      />
      {done && <SuccessAlert>{done}</SuccessAlert>}
      <ErrorAlert error={Object.keys(fieldErrors).length === 0 ? error : null} />
      <div className="cp-row">
        <button type="button" className="cp-btn cp-btn-sm" disabled={busy} onClick={() => void save(false)}>
          Lưu nháp
        </button>
        <button type="button" className="cp-btn cp-btn-primary cp-btn-sm" disabled={busy} onClick={() => void save(true)}>
          Gửi phiếu
        </button>
      </div>
    </div>
  );
}
