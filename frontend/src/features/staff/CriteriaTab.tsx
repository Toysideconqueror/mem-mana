"use client";

import { useState } from "react";
import { EmptyState, ErrorAlert, InfoAlert, SuccessAlert } from "@/components/ui/Feedback";
import { staffApi } from "@/lib/api/client";
import { useApiQuery } from "@/lib/api/query";
import type { Criterion } from "@/lib/api/types";
import { formatDateTime } from "@/lib/date-time/format";

/** T16 criteria (manager, recruiter) and T17 recruiter read grants (manager). */
export function CriteriaTab({ campaignId, clubId, isManager }: { campaignId: string; clubId: string; isManager: boolean }) {
  const criteria = useApiQuery(`campaign:${campaignId}:criteria`, () => staffApi.criteria(campaignId));
  const [name, setName] = useState("");
  const [min, setMin] = useState(1);
  const [max, setMax] = useState(5);
  const [error, setError] = useState<unknown>(null);

  const create = async (event: React.FormEvent) => {
    event.preventDefault();
    setError(null);
    try {
      await staffApi.createCriterion(campaignId, { name, description: null, minScore: min, maxScore: max, order: null });
      setName("");
      await criteria.reload();
    } catch (err) {
      setError(err);
    }
  };

  return (
    <div className="cp-stack">
      <div className="cp-card cp-stack">
        <strong>Tiêu chí chấm phỏng vấn</strong>
        <ErrorAlert error={error ?? criteria.error} />
        {criteria.data?.length === 0 && <EmptyState>Chưa có tiêu chí. Người phỏng vấn cần ít nhất 1 tiêu chí để gửi phiếu.</EmptyState>}
        {criteria.data?.map((criterion) => (
          <CriterionRow key={criterion.id} campaignId={campaignId} criterion={criterion} onChanged={criteria.reload} />
        ))}
        <form className="cp-row" onSubmit={(e) => void create(e)}>
          <input className="cp-input" style={{ flex: 1, minWidth: 200 }} placeholder="Tên tiêu chí, ví dụ Giao tiếp" aria-label="Tên tiêu chí" value={name} onChange={(e) => setName(e.target.value)} required />
          <input className="cp-input" style={{ width: 80 }} type="number" min={0} max={99} aria-label="Điểm tối thiểu" value={min} onChange={(e) => setMin(Number(e.target.value))} />
          <span className="small">→</span>
          <input className="cp-input" style={{ width: 80 }} type="number" min={1} max={100} aria-label="Điểm tối đa" value={max} onChange={(e) => setMax(Number(e.target.value))} />
          <button type="submit" className="cp-btn cp-btn-sm cp-btn-primary">
            Thêm tiêu chí
          </button>
        </form>
      </div>
      {isManager && <ViewersCard campaignId={campaignId} clubId={clubId} />}
    </div>
  );
}

function CriterionRow({ campaignId, criterion, onChanged }: { campaignId: string; criterion: Criterion; onChanged: () => Promise<void> }) {
  const [error, setError] = useState<unknown>(null);
  const toggle = async () => {
    setError(null);
    try {
      await staffApi.updateCriterion(campaignId, criterion.id, {
        name: criterion.name,
        description: criterion.description,
        minScore: criterion.minScore,
        maxScore: criterion.maxScore,
        order: criterion.order,
        isActive: !criterion.isActive,
      });
      await onChanged();
    } catch (err) {
      setError(err);
    }
  };
  return (
    <div className="cp-card-inner cp-stack" style={{ gap: "0.6rem", opacity: criterion.isActive ? 1 : 0.55 }}>
      <div className="cp-between">
      <span>
        <strong>{criterion.name}</strong>{" "}
        <span className="small muted">
          thang {criterion.minScore}–{criterion.maxScore}
          {criterion.isActive ? "" : " · đã tắt"}
        </span>
      </span>
      <button type="button" className="cp-btn cp-btn-sm" onClick={() => void toggle()}>
        {criterion.isActive ? "Tắt" : "Bật lại"}
      </button>
      </div>
      <ErrorAlert error={error} />
    </div>
  );
}

function ViewersCard({ campaignId, clubId }: { campaignId: string; clubId: string }) {
  const viewers = useApiQuery(`campaign:${campaignId}:viewers`, () => staffApi.viewers(campaignId));
  const staff = useApiQuery(clubId ? `club:${clubId}:staff` : null, () => staffApi.staff(clubId));
  const [permissionId, setPermissionId] = useState("");
  const [error, setError] = useState<unknown>(null);
  const [done, setDone] = useState<string | null>(null);
  const activeViewers = (viewers.data ?? []).filter((v) => v.status === "ACTIVE");
  const recruiters = (staff.data ?? []).filter(
    (p) => p.role === "RECRUITER" && p.status === "ACTIVE" && !activeViewers.some((v) => v.permissionId === p.id)
  );

  const run = async (action: () => Promise<unknown>, message: string) => {
    setError(null);
    setDone(null);
    try {
      await action();
      setDone(message);
      await viewers.reload();
    } catch (err) {
      setError(err);
    }
  };

  return (
    <div className="cp-card cp-stack">
      <strong>Ban tuyển được xem phiếu đánh giá</strong>
      <InfoAlert>
        Quản lý CLB luôn xem được mọi phiếu đã gửi. Ban tuyển chỉ xem phiếu và bảng tổng hợp vòng 2 khi được cấp quyền ở
        đây; thu hồi có hiệu lực ngay lần tải tiếp theo.
      </InfoAlert>
      {done && <SuccessAlert>{done}</SuccessAlert>}
      <ErrorAlert error={error ?? viewers.error} />
      {viewers.data?.map((viewer) => (
        <div key={viewer.id} className="cp-card-inner cp-between">
          <span className="small">
            <strong>{viewer.email}</strong> · cấp bởi {viewer.grantedBy} lúc {formatDateTime(viewer.grantedAt)}
          </span>
          {viewer.status === "ACTIVE" ? (
            <button
              type="button"
              className="cp-btn cp-btn-danger cp-btn-sm"
              onClick={() => void run(() => staffApi.revokeViewer(campaignId, viewer.id), `Đã thu hồi quyền xem của ${viewer.email}.`)}
            >
              Thu hồi
            </button>
          ) : (
            <span className="cp-badge cp-badge-danger">Đã thu hồi</span>
          )}
        </div>
      ))}
      <div className="cp-row">
        <select className="cp-select" aria-label="Chọn Ban tuyển" value={permissionId} onChange={(e) => setPermissionId(e.target.value)}>
          <option value="">— Chọn thành viên Ban tuyển —</option>
          {recruiters.map((p) => (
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
              await staffApi.grantViewer(campaignId, permissionId);
              setPermissionId("");
            }, "Đã cấp quyền xem phiếu.")
          }
        >
          Cấp quyền xem
        </button>
      </div>
    </div>
  );
}
