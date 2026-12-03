"use client";

import Link from "next/link";
import { useParams } from "next/navigation";
import { useCallback, useEffect, useState } from "react";
import { RoleGuard } from "@/components/ui/RoleGuard";
import { RoundStepper } from "@/components/ui/RoundStepper";
import { ApplicationStatusBadge } from "@/components/ui/StatusBadge";
import { ApplicantBookingPanel } from "@/features/bookings/ApplicantBookingPanel";
import { applicationsApi, bookingsApi, slotsApi } from "@/lib/api/client";
import type { ApplicationDto, BookingDto, InterviewSlotDto } from "@/types/api";

export default function ApplicationBookingPage() {
  const { applicationId } = useParams<{ applicationId: string }>();
  const [application, setApplication] = useState<ApplicationDto | null>(null);
  const [slots, setSlots] = useState<InterviewSlotDto[]>([]);
  const [bookings, setBookings] = useState<BookingDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const loadAll = useCallback(async () => {
    try {
      const app = await applicationsApi.getById(applicationId);
      const [slotList, myBookings] = await Promise.all([
        slotsApi.listByCampaign(app.campaignId),
        bookingsApi.listMine(),
      ]);
      setApplication(app);
      setSlots(slotList);
      setBookings(myBookings);
      setError(null);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Không thể tải danh sách ca phỏng vấn.");
    } finally {
      setLoading(false);
    }
  }, [applicationId]);

  useEffect(() => {
    void loadAll();
  }, [loadAll]);

  return (
    <RoleGuard allowedRoles={["Applicant"]}>
      {loading ? (
        <div className="cp-card"><p className="muted">Đang tải lịch ca phỏng vấn...</p></div>
      ) : error || !application ? (
        <div className="cp-alert cp-alert-danger">{error ?? "Không tìm thấy hồ sơ."}</div>
      ) : (
        <div className="cp-stack">
          <div className="cp-card cp-stack">
            <div className="cp-between">
              <div>
                <p className="cp-eyebrow">Đặt lịch phỏng vấn · {application.clubName}</p>
                <h1 style={{ margin: "0.2rem 0 0" }}>{application.campaignTitle}</h1>
              </div>
              <ApplicationStatusBadge status={application.status} />
            </div>

            <RoundStepper status={application.status} />

            <ApplicantBookingPanel
              application={application}
              slots={slots}
              activeBookings={bookings}
              onBook={async (slotId) => {
                await bookingsApi.book(application.id, slotId);
                await loadAll();
              }}
              onReschedule={async (bookingId, newSlotId) => {
                await bookingsApi.reschedule(bookingId, newSlotId);
                await loadAll();
              }}
              onCancel={async (bookingId) => {
                await bookingsApi.cancel(bookingId);
                await loadAll();
              }}
            />

            <div>
              <Link href={`/my/applications/${application.id}`} className="cp-btn cp-btn-sm">
                Quay lại chi tiết hồ sơ
              </Link>
            </div>
          </div>
        </div>
      )}
    </RoleGuard>
  );
}
