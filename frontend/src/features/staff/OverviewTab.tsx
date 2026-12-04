"use client";

import { useState } from "react";
import { ErrorAlert, InfoAlert, SuccessAlert } from "@/components/ui/Feedback";
import { CampaignForm } from "@/features/staff/CampaignForm";
import { staffApi } from "@/lib/api/client";
import { useApiQuery } from "@/lib/api/query";
import type { Campaign } from "@/lib/api/types";
import { formatDateTime } from "@/lib/date-time/format";

/** T6 lifecycle (manager) and T21 funnel statistics (manager, recruiter). */
export function OverviewTab({
  campaign,
  isManager,
  onChanged,
}: {
  campaign: Campaign;
  isManager: boolean;
  onChanged: () => Promise<void>;
}) {
  const stats = useApiQuery(`campaign:${campaign.id}:stats`, () => staffApi.stats(campaign.id));
  const [editing, setEditing] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [done, setDone] = useState<string | null>(null);

  const act = async (action: "publish" | "close" | "cancel", message: string, confirmText?: string) => {
    if (confirmText && !window.confirm(confirmText)) return;
    setError(null);
    setDone(null);
    try {
      await staffApi.campaignAction(campaign.id, action);
      setDone(message);
      await onChanged();
    } catch (err) {
      setError(err);
    }
  };

  const funnel = stats.data
    ? [
        { label: "Tổng hồ sơ", value: stats.data.totalApplications },
        { label: "Qua vòng hồ sơ", value: stats.data.screeningPass },
        { label: "Không qua vòng hồ sơ", value: stats.data.screeningFail },
        { label: "Được mời phỏng vấn", value: stats.data.invited },
        { label: "Đã đặt lịch", value: stats.data.booked },
        { label: "Đạt phỏng vấn", value: stats.data.interviewPass },
        { label: "Không đạt phỏng vấn", value: stats.data.interviewFail },
      ]
    : [];
  const max = Math.max(1, ...funnel.map((row) => row.value));

  return (
    <div className="cp-stack">
      {done && <SuccessAlert>{done}</SuccessAlert>}
      <ErrorAlert error={error} />
      <div className="cp-card cp-stack">
        <div className="cp-between">
          <span className="small">
            Nhận hồ sơ {formatDateTime(campaign.openAt)} → {formatDateTime(campaign.closeAt)} ·{" "}
            {campaign.isAcceptingApplications ? "đang nhận hồ sơ" : "không nhận hồ sơ"} · {campaign.applicationCount} hồ sơ
          </span>
          {isManager && (
            <span className="cp-row">
              {(campaign.status === "DRAFT" || campaign.status === "PUBLISHED" || campaign.status === "CLOSED") && (
                <button type="button" className="cp-btn cp-btn-sm" onClick={() => setEditing((v) => !v)}>
                  {editing ? "Đóng sửa" : "Sửa"}
                </button>
              )}
              {campaign.status === "DRAFT" && (
                <button type="button" className="cp-btn cp-btn-primary cp-btn-sm" onClick={() => void act("publish", "Đã công khai đợt tuyển.")}>
                  Công khai
                </button>
              )}
              {campaign.status === "PUBLISHED" && (
                <button type="button" className="cp-btn cp-btn-sm" onClick={() => void act("close", "Đã đóng nhận hồ sơ.", "Đóng nhận hồ sơ của đợt tuyển này?")}>
                  Đóng nhận hồ sơ
                </button>
              )}
              {campaign.status !== "CANCELLED" && (
                <button
                  type="button"
                  className="cp-btn cp-btn-danger cp-btn-sm"
                  onClick={() => void act("cancel", "Đã hủy đợt tuyển.", "Hủy đợt tuyển? Thao tác này không hoàn tác được.")}
                >
                  Hủy đợt tuyển
                </button>
              )}
            </span>
          )}
        </div>
        {campaign.description && <p className="muted small" style={{ margin: 0 }}>{campaign.description}</p>}
        {editing && (
          <CampaignForm
            initial={campaign}
            scheduleLocked={campaign.status !== "DRAFT"}
            submitLabel="Lưu thay đổi"
            onSubmit={async (body) => {
              await staffApi.updateCampaign(campaign.id, body);
              setEditing(false);
              setDone("Đã lưu đợt tuyển.");
              await onChanged();
            }}
            onCancel={() => setEditing(false)}
          />
        )}
      </div>

      <div className="cp-card cp-stack">
        <strong>Thống kê toàn phễu</strong>
        <ErrorAlert error={stats.error} />
        {funnel.map((row) => (
          <div key={row.label} className="cp-funnel-row">
            <span className="small">{row.label}</span>
            <div className="cp-funnel-track">
              <div className="cp-funnel-fill" style={{ width: `${(row.value / max) * 100}%` }} />
            </div>
            <strong className="small">{row.value}</strong>
          </div>
        ))}
        {stats.data && (
          <div className="cp-grid-2">
            {stats.data.rates.map((rate) => (
              <div key={rate.key} className="cp-card-inner cp-stat">
                <p className="cp-eyebrow">{rate.label}</p>
                <strong>{rate.display}</strong>
              </div>
            ))}
          </div>
        )}
        {stats.data && <InfoAlert>{stats.data.note}</InfoAlert>}
      </div>
    </div>
  );
}
