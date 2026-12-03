"use client";

import { useState } from "react";
import { ApiError } from "@/lib/api/client";
import type {
  EvaluationPrivateDto,
  EvaluationRecommendation,
  SubmitEvaluationRequest,
} from "@/types/api";

interface EvaluationFormProps {
  applicationId: string;
  interviewSlotId: string;
  applicantName: string;
  initialEvaluation?: EvaluationPrivateDto | null;
  defaultSaved?: boolean;
  onSubmit: (payload: SubmitEvaluationRequest) => Promise<void>;
}

export function EvaluationForm({
  applicationId,
  interviewSlotId,
  applicantName,
  initialEvaluation,
  defaultSaved = false,
  onSubmit,
}: EvaluationFormProps) {
  const [communicationScore, setCommunicationScore] = useState(
    initialEvaluation?.communicationScore ?? 8
  );
  const [technicalScore, setTechnicalScore] = useState(
    initialEvaluation?.technicalScore ?? 8
  );
  const [cultureFitScore, setCultureFitScore] = useState(
    initialEvaluation?.cultureFitScore ?? 8
  );
  const [recommendation, setRecommendation] = useState<EvaluationRecommendation>(
    initialEvaluation?.recommendation ?? "Pass"
  );
  const [internalNotes, setInternalNotes] = useState(
    initialEvaluation?.internalNotes ?? ""
  );
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [saved, setSaved] = useState(defaultSaved);

  const avg = ((communicationScore + technicalScore + cultureFitScore) / 3).toFixed(2);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setSaved(false);
    setSubmitting(true);
    try {
      await onSubmit({
        applicationId,
        interviewSlotId,
        communicationScore,
        technicalScore,
        cultureFitScore,
        recommendation,
        internalNotes,
      });
      setSaved(true);
    } catch (err) {
      setError(
        err instanceof ApiError
          ? err.message
          : "Không thể lưu phiếu đánh giá. Vui lòng thử lại."
      );
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <form onSubmit={(e) => void handleSubmit(e)} className="cp-card-inner cp-stack">
      <div className="cp-between">
        <div>
          <strong>Phiếu đánh giá: {applicantName}</strong>
          <p className="muted xsmall" style={{ margin: "0.2rem 0 0" }}>
            Điểm trung bình dự kiến: <span className="mono">{avg}/10</span>
          </p>
        </div>
        <span className="cp-lock-banner">Nhận xét nội bộ — ẩn với ứng viên</span>
      </div>

      {error && (
        <div role="alert" className="cp-alert cp-alert-danger">
          {error}
        </div>
      )}
      {saved && (
        <div role="status" className="cp-alert cp-alert-ok">
          Đã lưu điểm và nhận xét nội bộ thành công.
        </div>
      )}

      <div className="cp-grid-3">
        <div className="cp-field">
          <label htmlFor={`comm-${applicationId}`}>Giao tiếp (0–10)</label>
          <input
            id={`comm-${applicationId}`}
            name="communicationScore"
            type="number"
            min={0}
            max={10}
            step={0.5}
            className="cp-input"
            value={communicationScore}
            onChange={(e) => setCommunicationScore(Number(e.target.value))}
            required
          />
        </div>

        <div className="cp-field">
          <label htmlFor={`tech-${applicationId}`}>Chuyên môn (0–10)</label>
          <input
            id={`tech-${applicationId}`}
            name="technicalScore"
            type="number"
            min={0}
            max={10}
            step={0.5}
            className="cp-input"
            value={technicalScore}
            onChange={(e) => setTechnicalScore(Number(e.target.value))}
            required
          />
        </div>

        <div className="cp-field">
          <label htmlFor={`fit-${applicationId}`}>Phù hợp CLB (0–10)</label>
          <input
            id={`fit-${applicationId}`}
            name="cultureFitScore"
            type="number"
            min={0}
            max={10}
            step={0.5}
            className="cp-input"
            value={cultureFitScore}
            onChange={(e) => setCultureFitScore(Number(e.target.value))}
            required
          />
        </div>
      </div>

      <div className="cp-field">
        <label htmlFor={`rec-${applicationId}`}>Đề xuất của người đánh giá</label>
        <select
          id={`rec-${applicationId}`}
          name="recommendation"
          className="cp-select"
          value={recommendation}
          onChange={(e) =>
            setRecommendation(e.target.value as EvaluationRecommendation)
          }
        >
          <option value="Pass">Đề xuất Đạt</option>
          <option value="Consider">Cân nhắc thêm</option>
          <option value="Fail">Không đạt</option>
        </select>
      </div>

      <div className="cp-field">
        <label htmlFor={`notes-${applicationId}`}>Nhận xét nội bộ (kín)</label>
        <textarea
          id={`notes-${applicationId}`}
          name="internalNotes"
          className="cp-textarea"
          placeholder="Ghi nhận điểm mạnh, điểm cần hỏi thêm ở vòng sau..."
          value={internalNotes}
          onChange={(e) => setInternalNotes(e.target.value)}
        />
      </div>

      <div>
        <button
          type="submit"
          className="cp-btn cp-btn-primary"
          disabled={submitting}
        >
          {submitting ? "Đang lưu..." : "Lưu đánh giá"}
        </button>
      </div>
    </form>
  );
}
