"use client";

import Link from "next/link";
import { useParams } from "next/navigation";
import { useCallback, useEffect, useState } from "react";
import { RoleGuard } from "@/components/ui/RoleGuard";
import {
  accessControlApi,
  ApiError,
  assignmentsApi,
  campaignsApi,
  slotsApi,
} from "@/lib/api/client";
import { formatTimeRange, localInputToUtcIso } from "@/lib/date-time/format";
import { useAuth } from "@/providers/AuthProvider";
import type { InterviewSlotDto, UserAdminDto } from "@/types/api";

export default function AdminCampaignInterviewSlotsPage() {
  const { campaignId } = useParams<{ campaignId: string }>();
  const { user } = useAuth();
  const [round, setRound] = useState<1 | 2>(1);
  const [slots, setSlots] = useState<InterviewSlotDto[]>([]);
  const [interviewers, setInterviewers] = useState<UserAdminDto[]>([]);
  const [selectedInterviewerBySlot, setSelectedInterviewerBySlot] = useState<
    Record<string, string>
  >({});

  const [startLocal, setStartLocal] = useState("");
  const [endLocal, setEndLocal] = useState("");
  const [location, setLocation] = useState("Phòng 203 — Tòa Alpha");
  const [capacity, setCapacity] = useState(2);

  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  const userRole = user?.role;

  const load = useCallback(async () => {
    try {
      const [slotList, campaign] = await Promise.all([
        slotsApi.listByCampaign(campaignId, round),
        campaignsApi.getById(campaignId).catch(() => null),
      ]);
      setSlots(slotList);
      if (userRole === "Admin") {
        const allUsers = await accessControlApi.listUsers().catch(() => []);
        setInterviewers(
          allUsers.filter(
            (u) =>
              u.role === "Interviewer" &&
              (!campaign?.clubId || u.clubId === campaign.clubId)
          )
        );
      }
      setError(null);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Không tải được danh sách ca PV.");
    } finally {
      setLoading(false);
    }
  }, [campaignId, round, userRole]);

  useEffect(() => {
    void load();
  }, [load]);

  const handleCreateSlot = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setNotice(null);
    try {
      await slotsApi.create(campaignId, {
        roundNumber: round,
        startTimeUtc: localInputToUtcIso(startLocal),
        endTimeUtc: localInputToUtcIso(endLocal),
        location,
        capacity,
      });
      setNotice(`Đã tạo ca phỏng vấn Vòng ${round}.`);
      await load();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : "Tạo ca phỏng vấn thất bại.");
    }
  };

  const handleDeleteSlot = async (slotId: string) => {
    setError(null);
    setNotice(null);
    try {
      await slotsApi.remove(slotId);
      setNotice("Đã xóa ca phỏng vấn.");
      await load();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : "Không thể xóa ca phỏng vấn.");
    }
  };

  const handleAssignInterviewer = async (slotId: string) => {
    const interviewerId = selectedInterviewerBySlot[slotId]?.trim();
    if (!interviewerId) return;
    setError(null);
    setNotice(null);
    try {
      await assignmentsApi.assign(slotId, interviewerId);
      setNotice("Đã phân công người đánh giá vào ca.");
      await load();
    } catch (err) {
      setError(
        err instanceof ApiError
          ? err.message
          : "Phân công thất bại (có thể trùng giờ với ca khác)."
      );
    }
  };

  const handleRemoveInterviewer = async (slotId: string, interviewerId: string) => {
    setError(null);
    try {
      await assignmentsApi.remove(slotId, interviewerId);
      await load();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : "Gỡ phân công thất bại.");
    }
  };

  return (
    <RoleGuard allowedRoles={["Admin", "ClubManager"]}>
      <div className="cp-stack">
        <div className="cp-between">
          <div>
            <p className="cp-eyebrow">Ban tuyển · Xếp ca &amp; Phân công</p>
            <h1 style={{ margin: "0.2rem 0 0" }}>Ca phỏng vấn Vòng {round}</h1>
          </div>
          <Link href={`/admin/campaigns/${campaignId}`} className="cp-btn cp-btn-sm">
            ← Tổng quan đợt tuyển
          </Link>
        </div>

        <div className="cp-tabs" role="tablist">
          <button
            type="button"
            className={`cp-tab ${round === 1 ? "active" : ""}`}
            onClick={() => setRound(1)}
          >
            Vòng 1
          </button>
          <button
            type="button"
            className={`cp-tab ${round === 2 ? "active" : ""}`}
            onClick={() => setRound(2)}
          >
            Vòng 2
          </button>
        </div>

        {error && <div role="alert" className="cp-alert cp-alert-danger">{error}</div>}
        {notice && <div role="status" className="cp-alert cp-alert-ok">{notice}</div>}

        <form onSubmit={(e) => void handleCreateSlot(e)} className="cp-card cp-stack">
          <strong>Mở ca phỏng vấn mới cho Vòng {round}</strong>
          <div className="cp-grid-2">
            <div className="cp-field">
              <label htmlFor="start">Bắt đầu *</label>
              <input
                id="start"
                type="datetime-local"
                className="cp-input"
                required
                value={startLocal}
                onChange={(e) => setStartLocal(e.target.value)}
              />
            </div>
            <div className="cp-field">
              <label htmlFor="end">Kết thúc *</label>
              <input
                id="end"
                type="datetime-local"
                className="cp-input"
                required
                value={endLocal}
                onChange={(e) => setEndLocal(e.target.value)}
              />
            </div>
            <div className="cp-field">
              <label htmlFor="loc">Địa điểm / Link phòng *</label>
              <input
                id="loc"
                className="cp-input"
                required
                value={location}
                onChange={(e) => setLocation(e.target.value)}
              />
            </div>
            <div className="cp-field">
              <label htmlFor="cap">Số chỗ tối đa *</label>
              <input
                id="cap"
                type="number"
                min={1}
                max={50}
                className="cp-input"
                required
                value={capacity}
                onChange={(e) => setCapacity(Number(e.target.value))}
              />
            </div>
          </div>
          <div>
            <button type="submit" className="cp-btn cp-btn-primary cp-btn-sm">
              + Tạo ca Vòng {round}
            </button>
          </div>
        </form>

        {loading ? (
          <div className="cp-card"><p className="muted">Đang tải các ca phỏng vấn...</p></div>
        ) : slots.length === 0 ? (
          <div className="cp-card"><p className="muted">Chưa có ca nào cho Vòng {round}.</p></div>
        ) : (
          <div className="cp-grid-2">
            {slots.map((slot) => (
              <article key={slot.id} className="cp-card cp-stack">
                <div className="cp-between">
                  <strong>{formatTimeRange(slot.startTimeUtc, slot.endTimeUtc)}</strong>
                  <span className="cp-badge">
                    {slot.bookedCount}/{slot.capacity} đã đặt
                  </span>
                </div>
                <p className="muted small" style={{ margin: 0 }}>Địa điểm: {slot.location}</p>

                <div className="cp-card-inner cp-stack" style={{ gap: "0.5rem" }}>
                  <span className="cp-eyebrow">Người đánh giá được phân công</span>
                  {slot.interviewers.length === 0 ? (
                    <span className="muted xsmall">Chưa phân công ai.</span>
                  ) : (
                    <div className="cp-row">
                      {slot.interviewers.map((i) => (
                        <span key={i.id} className="cp-badge">
                          {i.fullName}
                          <button
                            type="button"
                            style={{ background: "none", border: "none", color: "inherit", cursor: "pointer" }}
                            onClick={() => void handleRemoveInterviewer(slot.id, i.id)}
                            aria-label={`Gỡ ${i.fullName}`}
                          >
                            ×
                          </button>
                        </span>
                      ))}
                    </div>
                  )}

                  <div className="cp-row">
                    {interviewers.length > 0 ? (
                      <select
                        className="cp-select"
                        style={{ flex: 1 }}
                        value={selectedInterviewerBySlot[slot.id] ?? ""}
                        onChange={(e) =>
                          setSelectedInterviewerBySlot((prev) => ({
                            ...prev,
                            [slot.id]: e.target.value,
                          }))
                        }
                      >
                        <option value="">— Chọn người đánh giá —</option>
                        {interviewers.map((i) => (
                          <option key={i.id} value={i.id}>
                            {i.fullName} ({i.email})
                          </option>
                        ))}
                      </select>
                    ) : (
                      <input
                        className="cp-input"
                        style={{ flex: 1 }}
                        placeholder="Nhập User ID của Interviewer..."
                        value={selectedInterviewerBySlot[slot.id] ?? ""}
                        onChange={(e) =>
                          setSelectedInterviewerBySlot((prev) => ({
                            ...prev,
                            [slot.id]: e.target.value,
                          }))
                        }
                      />
                    )}
                    <button
                      type="button"
                      className="cp-btn cp-btn-sm"
                      onClick={() => void handleAssignInterviewer(slot.id)}
                    >
                      Phân công
                    </button>
                  </div>
                </div>

                <div>
                  <button
                    type="button"
                    className="cp-btn cp-btn-danger cp-btn-sm"
                    disabled={slot.bookedCount > 0}
                    onClick={() => void handleDeleteSlot(slot.id)}
                  >
                    Xóa ca
                  </button>
                </div>
              </article>
            ))}
          </div>
        )}
      </div>
    </RoleGuard>
  );
}
