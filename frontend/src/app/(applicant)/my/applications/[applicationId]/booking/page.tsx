"use client";

import Link from "next/link";
import { useParams } from "next/navigation";
import { RoleGuard } from "@/components/ui/RoleGuard";
import { Skeleton } from "@/components/ui/Skeleton";
import { RoundStepper } from "@/components/ui/RoundStepper";
import { ApplicationStatusBadge } from "@/components/ui/StatusBadge";
import { ApplicantBookingPanel } from "@/features/bookings/ApplicantBookingPanel";
import { applicationsApi, bookingsApi, slotsApi } from "@/lib/api/client";
import { errorMessage, useApiQuery } from "@/lib/api/query";

export default function ApplicationBookingPage() {
  const { applicationId } = useParams<{ applicationId: string }>();
  const query = useApiQuery(`booking:${applicationId}`, async () => {
    // My bookings do not depend on the application, so fetch them alongside it.
    const [app, myBookings] = await Promise.all([
      applicationsApi.getById(applicationId),
      bookingsApi.listMine(),
    ]);
    const slotList = await slotsApi.listByCampaign(app.campaignId);
    return { app, slotList, myBookings };
  });
  const application = query.data?.app;
  const slots = query.data?.slotList ?? [];
  const bookings = query.data?.myBookings ?? [];
  const loadAll = query.reload;
  const error = errorMessage(query.error, "Không thể tải danh sách ca phỏng vấn.");

  return (
    <RoleGuard allowedRoles={["Applicant"]}>
      {query.isLoading ? (
        <Skeleton lines={5} />
      ) : !application ? (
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
