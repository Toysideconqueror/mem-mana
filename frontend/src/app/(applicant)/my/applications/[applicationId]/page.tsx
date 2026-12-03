"use client";

import Link from "next/link";
import { useParams } from "next/navigation";
import { RoleGuard } from "@/components/ui/RoleGuard";
import { Skeleton } from "@/components/ui/Skeleton";
import { RoundStepper } from "@/components/ui/RoundStepper";
import { ApplicationStatusBadge } from "@/components/ui/StatusBadge";
import { applicationsApi, resultsApi } from "@/lib/api/client";
import { errorMessage, useApiQuery } from "@/lib/api/query";
import { formatDateTime } from "@/lib/date-time/format";
import {
  canBookRound1,
  formatFinalDecision,
  formatRoundOutcome,
  isRound2Unlocked,
} from "@/lib/permissions/roles";

export default function ApplicationDetailPage() {
  const { applicationId } = useParams<{ applicationId: string }>();
  const query = useApiQuery(`application:${applicationId}`, async () => {
    const [app, res] = await Promise.all([
      applicationsApi.getById(applicationId),
      resultsApi.getPublicResult(applicationId).catch(() => null),
    ]);
    return { app, res };
  });
  const application = query.data?.app;
  const publicResult = query.data?.res ?? null;
  const error = errorMessage(query.error, "Không tải được hồ sơ.");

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
                <p className="cp-eyebrow">{application.clubName}</p>
                <h1 style={{ margin: "0.2rem 0 0" }}>{application.campaignTitle}</h1>
              </div>
              <ApplicationStatusBadge status={application.status} />
            </div>

            <RoundStepper status={application.status} />

            <div className="cp-card-inner cp-stack">
              <strong>Thông tin hồ sơ đã nộp</strong>
              <p className="small" style={{ margin: 0, whiteSpace: "pre-wrap" }}>
                {application.motivation}
              </p>
              {application.portfolioUrl && (
                <a
                  href={application.portfolioUrl}
                  target="_blank"
                  rel="noreferrer"
                  className="small"
                  style={{ textDecoration: "underline" }}
                >
                  Portfolio: {application.portfolioUrl}
                </a>
              )}
              <span className="muted xsmall">
                Ngày nộp: {formatDateTime(application.createdAtUtc)}
              </span>
            </div>

            {publicResult && (
              <div
                className="cp-card-inner cp-stack"
                data-testid="public-result-card"
              >
                <p className="cp-eyebrow">Kết quả công bố</p>
                <div className="cp-grid-3">
                  <div>
                    <div className="muted xsmall">Vòng 1</div>
                    <strong>{formatRoundOutcome(publicResult.round1Outcome)}</strong>
                  </div>
                  <div>
                    <div className="muted xsmall">Vòng 2</div>
                    <strong>{formatRoundOutcome(publicResult.round2Outcome)}</strong>
                  </div>
                  <div>
                    <div className="muted xsmall">Kết quả cuối</div>
                    <strong>{formatFinalDecision(publicResult.finalDecision)}</strong>
                  </div>
                </div>
              </div>
            )}

            <div className="cp-row">
              {(canBookRound1(application.status) || isRound2Unlocked(application.status)) && (
                <Link
                  href={`/my/applications/${application.id}/booking`}
                  className="cp-btn cp-btn-primary"
                >
                  {isRound2Unlocked(application.status)
                    ? "Chọn / Đổi ca phỏng vấn Vòng 2"
                    : "Chọn / Đổi ca phỏng vấn Vòng 1"}
                </Link>
              )}
              <Link href="/my/applications" className="cp-btn">
                Quay lại danh sách
              </Link>
            </div>
          </div>
        </div>
      )}
    </RoleGuard>
  );
}
