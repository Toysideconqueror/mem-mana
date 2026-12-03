"use client";

import Link from "next/link";
import { useState } from "react";
import { DecisionBadge } from "@/components/ui/Badges";
import { EmptyState, ErrorAlert, SuccessAlert } from "@/components/ui/Feedback";
import { staffApi } from "@/lib/api/client";
import { useApiQuery } from "@/lib/api/query";
import type { ApplicationSummary, RoundDecision } from "@/lib/api/types";
import { localInputToUtcIso } from "@/lib/date-time/format";

/** T10 internal round-1 decisions (manager, recruiter) and T11 publish with a booking deadline (manager). */
export function ScreeningTab({ campaignId, isManager }: { campaignId: string; isManager: boolean }) {
  const list = useApiQuery(`campaign:${campaignId}:applications:`, () => staffApi.applications(campaignId));
  const [deadline, setDeadline] = useState("");
  const [error, setError] = useState<unknown>(null);
  const [done, setDone] = useState<string | null>(null);

  const publish = async () => {
    const iso = localInputToUtcIso(deadline);
    if (!iso) {
      setError(new Error("Chọn hạn chọn ca phỏng vấn trước khi công bố."));
      return;
    }
    if (!window.confirm("Công bố kết quả vòng hồ sơ? Ứng viên sẽ nhận email và không sửa được kết quả đã công bố.")) return;
    setError(null);
    setDone(null);
    try {
      const res = await staffApi.publishScreening(campaignId, iso);
      setDone(
        `Đã công bố ${res.publishedCount} kết quả (${res.passCount} đạt, ${res.failCount} không đạt), tạo ${res.invitationCount} lời mời chọn ca.`
      );
      await list.reload();
    } catch (err) {
      setError(err);
    }
  };

  const undecided = list.data?.filter((a) => !a.screeningDecision || a.screeningDecision === "PENDING").length ?? 0;

  return (
    <div className="cp-stack">
      {done && <SuccessAlert>{done}</SuccessAlert>}
      <ErrorAlert error={error ?? list.error} />
      {isManager && (
        <div className="cp-card cp-row">
          <label htmlFor="deadline" className="small">
            Hạn ứng viên chọn ca
          </label>
          <input id="deadline" type="datetime-local" className="cp-input" style={{ width: "auto" }} value={deadline} onChange={(e) => setDeadline(e.target.value)} />
          <button type="button" className="cp-btn cp-btn-primary cp-btn-sm" onClick={() => void publish()}>
            Công bố vòng 1
          </button>
          <span className="xsmall muted">{undecided > 0 ? `Còn ${undecided} hồ sơ chưa có kết quả.` : "Mọi hồ sơ đã có kết quả."}</span>
        </div>
      )}
      {list.data?.length === 0 && <EmptyState>Chưa có hồ sơ.</EmptyState>}
      {list.data?.map((application) => (
        <ScreeningRow key={application.id} application={application} onSaved={list.reload} />
      ))}
    </div>
  );
}

function ScreeningRow({ application, onSaved }: { application: ApplicationSummary; onSaved: () => Promise<void> }) {
  const [decision, setDecision] = useState<RoundDecision>(application.screeningDecision ?? "PENDING");
  const [note, setNote] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const locked = application.screeningPublished;

  const save = async () => {
    setBusy(true);
    setError(null);
    try {
      // The list has no notes: keep the saved one unless the reviewer typed a new note.
      const currentNote = note ?? (await staffApi.application(application.id)).screeningNote ?? "";
      await staffApi.saveScreening(application.id, decision, currentNote);
      await onSaved();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="cp-card cp-stack" style={{ gap: "0.6rem" }}>
      <div className="cp-between">
        <span>
          <Link href={`/staff/applications/${application.id}`}>
            <strong>{application.fullName}</strong>
          </Link>{" "}
          <span className="small muted">
            {application.studentId} · {application.major} · {application.semester} ·{" "}
            <a href={application.facebookUrl} target="_blank" rel="noreferrer noopener">
              Facebook
            </a>
          </span>
        </span>
        <DecisionBadge decision={application.screeningDecision} published={locked} />
      </div>
      {!locked && (
        <div className="cp-row">
          <select className="cp-select" aria-label="Kết quả vòng 1" value={decision} onChange={(e) => setDecision(e.target.value as RoundDecision)}>
            <option value="PENDING">Chưa quyết định</option>
            <option value="PASS">Đạt</option>
            <option value="FAIL">Không đạt</option>
          </select>
          <input
            className="cp-input"
            style={{ flex: 1, minWidth: 200 }}
            placeholder="Ghi chú nội bộ mới (để trống: giữ ghi chú cũ)"
            aria-label="Ghi chú nội bộ"
            value={note ?? ""}
            onChange={(e) => setNote(e.target.value)}
          />
          <button type="button" className="cp-btn cp-btn-sm" disabled={busy} onClick={() => void save()}>
            Lưu
          </button>
        </div>
      )}
      <ErrorAlert error={error} />
    </div>
  );
}
