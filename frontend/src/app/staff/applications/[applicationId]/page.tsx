"use client";

import Link from "next/link";
import { useParams } from "next/navigation";
import { useState } from "react";
import { DecisionBadge } from "@/components/ui/Badges";
import { EmptyState, ErrorAlert, InfoAlert, SuccessAlert } from "@/components/ui/Feedback";
import { Skeleton } from "@/components/ui/Skeleton";
import { EvaluationEditor } from "@/features/staff/EvaluationEditor";
import { ApiError, staffApi } from "@/lib/api/client";
import { useApiQuery } from "@/lib/api/query";
import type { ApplicationDetail, RoundDecision } from "@/lib/api/types";
import { formatDateTime, formatTimeRange } from "@/lib/date-time/format";
import { BOOKING_ACTION_LABELS, DECISION_LABELS, SLOT_MODE_LABELS } from "@/lib/labels";
import { useAuth } from "@/providers/AuthProvider";

export default function ApplicationPage() {
  const { applicationId } = useParams<{ applicationId: string }>();
  const { me, rolesIn } = useAuth();
  const detail = useApiQuery(`application:${applicationId}`, () => staffApi.application(applicationId));

  if (detail.error) return <ErrorAlert error={detail.error} />;
  if (!detail.data) return <Skeleton lines={6} />;
  const a = detail.data;
  const roles = rolesIn(a.clubId);
  const isManager = roles.includes("CLUB_MANAGER");
  const isLead = isManager || roles.includes("RECRUITER");
  const isInterviewer = roles.includes("INTERVIEWER") && !me?.isSystemAdmin;

  return (
    <div className="cp-stack">
      <div className="cp-page-head">
        <div>
          <Link href={`/staff/campaigns/${a.campaignId}?club=${a.clubId}`} className="cp-eyebrow">
            {a.clubName} · {a.campaignTitle}
          </Link>
          <h1>{a.fullName}</h1>
          <span className="small muted">Nộp lúc {formatDateTime(a.submittedAt)}</span>
        </div>
      </div>

      <div className="cp-grid-2" style={{ alignItems: "start" }}>
        <section className="cp-card cp-stack">
          <strong>Thông tin ứng tuyển</strong>
          <dl className="cp-dl">
            <dt className="muted">MSSV</dt>
            <dd style={{ margin: 0 }}>{a.studentId}</dd>
            <dt className="muted">Ngành</dt>
            <dd style={{ margin: 0 }}>{a.major}</dd>
            <dt className="muted">Kì học</dt>
            <dd style={{ margin: 0 }}>{a.semester}</dd>
            <dt className="muted">Email</dt>
            <dd style={{ margin: 0 }}>{a.email}</dd>
            <dt className="muted">Điện thoại</dt>
            <dd style={{ margin: 0 }}>{a.phoneNumber}</dd>
            <dt className="muted">Facebook</dt>
            <dd style={{ margin: 0 }}>
              <a className="cp-link" href={a.facebookUrl} target="_blank" rel="noreferrer noopener">
                {a.facebookUrl}
              </a>
            </dd>
            <dt className="muted">Xác nhận</dt>
            <dd style={{ margin: 0 }}>
              {a.consentText} <span className="muted">({a.consentVersion}, {formatDateTime(a.consentedAt)})</span>
            </dd>
          </dl>
        </section>

        <section className="cp-card cp-stack">
          <div className="cp-between">
            <strong>Vòng 1: xét hồ sơ</strong>
            <DecisionBadge decision={a.screeningDecision} published={a.screeningPublished} />
          </div>
          {a.screeningNote && <p className="small" style={{ margin: 0 }}>Ghi chú: {a.screeningNote}</p>}
          {a.bookingDeadline && <p className="small muted" style={{ margin: 0 }}>Hạn chọn ca: {formatDateTime(a.bookingDeadline)}</p>}
          {a.booking ? (
            <p className="small" style={{ margin: 0 }}>
              Lịch phỏng vấn: <strong>{formatTimeRange(a.booking.startAt, a.booking.endAt)}</strong> · {SLOT_MODE_LABELS[a.booking.mode]}
              {a.booking.location && ` · ${a.booking.location}`}
              {a.booking.meetUrl && (
                <>
                  {" · "}
                  <a className="cp-link" href={a.booking.meetUrl} target="_blank" rel="noreferrer noopener">
                    Link Meet
                  </a>
                </>
              )}
            </p>
          ) : (
            a.bookingDeadline && <p className="small muted" style={{ margin: 0 }}>Chưa đặt lịch phỏng vấn.</p>
          )}
          <BookingHistory applicationId={applicationId} />
        </section>
      </div>

      {(a.bookingDeadline || a.booking) && (
        <EvaluationsSection application={a} isInterviewer={isInterviewer} myEmail={me?.email ?? ""} />
      )}
      {isLead && a.bookingDeadline !== null && <InterviewResultSection application={a} isManager={isManager} onSaved={detail.reload} />}
      {isLead && <ResultHistory applicationId={applicationId} />}
    </div>
  );
}

function BookingHistory({ applicationId }: { applicationId: string }) {
  const history = useApiQuery(`application:${applicationId}:booking-history`, () => staffApi.bookingHistory(applicationId));
  if (!history.data || history.data.length === 0) return null;
  return (
    <div className="cp-stack" style={{ gap: "0.3rem" }}>
      <span className="cp-eyebrow">Lịch sử đặt/đổi ca</span>
      {history.data.map((row) => (
        <span key={row.id} className="xsmall muted">
          {formatDateTime(row.createdAt)} · {BOOKING_ACTION_LABELS[row.action]}
          {row.oldSlotStartAt ? ` ca ${formatDateTime(row.oldSlotStartAt)}` : ""}
          {row.newSlotStartAt ? ` ${row.action === "CHANGED" ? "sang" : "vào"} ca ${formatDateTime(row.newSlotStartAt)}` : ""} · bởi {row.actor === "APPLICANT" ? "ứng viên" : row.actor}
        </span>
      ))}
    </div>
  );
}

function EvaluationsSection({
  application,
  isInterviewer,
  myEmail,
}: {
  application: ApplicationDetail;
  isInterviewer: boolean;
  myEmail: string;
}) {
  const evaluations = useApiQuery(`application:${application.id}:evaluations`, () => staffApi.evaluations(application.id));
  const criteria = useApiQuery(`campaign:${application.campaignId}:criteria`, () => staffApi.criteria(application.campaignId));
  const mine = evaluations.data?.find((e) => e.interviewerEmail === myEmail);
  const others = evaluations.data?.filter((e) => e !== mine) ?? [];
  const forbidden = evaluations.error instanceof ApiError && evaluations.error.code === "EVALUATION_FORBIDDEN";

  return (
    <section className="cp-card cp-stack">
      <strong>Phiếu đánh giá phỏng vấn</strong>
      {forbidden ? (
        <InfoAlert>Bạn chưa được cấp quyền xem phiếu đánh giá của đợt tuyển này.</InfoAlert>
      ) : (
        <ErrorAlert error={evaluations.error ?? criteria.error} />
      )}

      {isInterviewer && application.booking && !application.interviewPublished && criteria.data && evaluations.data && (
        mine?.status === "SUBMITTED" ? null : (
          <div className="cp-card-inner cp-stack">
            <span className="cp-eyebrow">Phiếu của tôi {mine ? "(nháp)" : ""}</span>
            <EvaluationEditor
              key={application.id}
              applicationId={application.id}
              criteria={criteria.data}
              existing={mine}
              onSaved={evaluations.reload}
            />
          </div>
        )
      )}

      {[...(mine?.status === "SUBMITTED" ? [mine] : []), ...others].map((evaluation) => (
        <div key={evaluation.id} className="cp-card-inner cp-stack" style={{ gap: "0.4rem" }}>
          <div className="cp-between">
            <span className="small">
              <strong>{evaluation.isMine ? "Phiếu của tôi" : evaluation.interviewerEmail}</strong>
            </span>
            <span className={`cp-badge ${evaluation.status === "SUBMITTED" ? "cp-badge-ok" : "cp-badge-warn"}`}>
              {evaluation.status === "SUBMITTED" ? `Đã gửi ${formatDateTime(evaluation.submittedAt)}` : "Nháp"}
            </span>
          </div>
          <div className="cp-row">
            {evaluation.scores.map((score) => (
              <span key={score.criterionId} className="cp-badge">
                {score.criterionName}: {score.score}
              </span>
            ))}
          </div>
          {evaluation.comment && <p className="small" style={{ margin: 0 }}>{evaluation.comment}</p>}
        </div>
      ))}
      {evaluations.data?.length === 0 && !isInterviewer && <EmptyState>Chưa có phiếu nào được gửi.</EmptyState>}
    </section>
  );
}

function InterviewResultSection({
  application,
  isManager,
  onSaved,
}: {
  application: ApplicationDetail;
  isManager: boolean;
  onSaved: () => Promise<void>;
}) {
  const [decision, setDecision] = useState<RoundDecision>(application.interviewDecision ?? "PENDING");
  const [note, setNote] = useState(application.interviewNote ?? "");
  const [reason, setReason] = useState("");
  const [error, setError] = useState<unknown>(null);
  const [done, setDone] = useState<string | null>(null);
  const published = application.interviewPublished;
  const canEdit = !published || isManager;
  const fieldErrors = error instanceof ApiError ? error.fieldErrors : {};

  const save = async () => {
    setError(null);
    setDone(null);
    try {
      await staffApi.saveInterviewResult(application.id, { decision, note: note || null, reason: reason || null });
      setDone(published ? "Đã sửa kết quả và ghi lịch sử. Ứng viên nhận email cập nhật." : "Đã lưu kết quả (chưa công bố).");
      setReason("");
      await onSaved();
    } catch (err) {
      setError(err);
    }
  };

  return (
    <section className="cp-card cp-stack">
      <div className="cp-between">
        <strong>Vòng 2: kết quả phỏng vấn</strong>
        <DecisionBadge decision={application.interviewDecision} published={published} />
      </div>
      {canEdit ? (
        <>
          <div className="cp-row">
            <select className="cp-select" aria-label="Kết quả vòng 2" value={decision} onChange={(e) => setDecision(e.target.value as RoundDecision)}>
              {(published ? (["PASS", "FAIL"] as RoundDecision[]) : (["PENDING", "PASS", "FAIL"] as RoundDecision[])).map((d) => (
                <option key={d} value={d}>
                  {DECISION_LABELS[d]}
                </option>
              ))}
            </select>
            <input className="cp-input" style={{ flex: 1, minWidth: 200 }} placeholder="Ghi chú nội bộ" aria-label="Ghi chú vòng 2" value={note} onChange={(e) => setNote(e.target.value)} />
          </div>
          {published && (
            <div className="cp-field">
              <label htmlFor="reason">Lý do sửa kết quả đã công bố (bắt buộc)</label>
              <input id="reason" className="cp-input" value={reason} onChange={(e) => setReason(e.target.value)} />
              {fieldErrors.reason?.map((m) => (
                <span key={m} className="cp-field-error">
                  {m}
                </span>
              ))}
            </div>
          )}
          {done && <SuccessAlert>{done}</SuccessAlert>}
          <ErrorAlert error={fieldErrors.reason ? null : error} />
          <div>
            <button type="button" className="cp-btn cp-btn-primary cp-btn-sm" onClick={() => void save()}>
              {published ? "Sửa kết quả" : "Lưu kết quả"}
            </button>
          </div>
        </>
      ) : (
        <p className="small muted" style={{ margin: 0 }}>Kết quả đã công bố. Chỉ Quản lý CLB được sửa (kèm lý do).</p>
      )}
    </section>
  );
}

function ResultHistory({ applicationId }: { applicationId: string }) {
  const history = useApiQuery(`application:${applicationId}:result-history`, () => staffApi.resultHistory(applicationId));
  if (!history.data || history.data.length === 0) return null;
  return (
    <section className="cp-card cp-stack">
      <strong>Lịch sử sửa kết quả sau công bố</strong>
      {history.data.map((row) => (
        <span key={row.id} className="small">
          {formatDateTime(row.changedAt)} · {row.roundType === "SCREENING" ? "Vòng 1" : "Vòng 2"}: {DECISION_LABELS[row.oldDecision]} →{" "}
          {DECISION_LABELS[row.newDecision]} · {row.changedBy} · lý do: {row.reason}
        </span>
      ))}
    </section>
  );
}
