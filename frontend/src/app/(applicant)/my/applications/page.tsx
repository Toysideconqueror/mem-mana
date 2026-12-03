"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { RoleGuard } from "@/components/ui/RoleGuard";
import { RoundStepper } from "@/components/ui/RoundStepper";
import { ApplicationStatusBadge } from "@/components/ui/StatusBadge";
import { applicationsApi } from "@/lib/api/client";
import { formatDateTime } from "@/lib/date-time/format";
import { canBookRound1, isRound2Unlocked } from "@/lib/permissions/roles";
import type { ApplicationDto } from "@/types/api";

export default function MyApplicationsPage() {
  const [applications, setApplications] = useState<ApplicationDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    applicationsApi
      .listMine()
      .then(setApplications)
      .catch((err) => setError(err instanceof Error ? err.message : "Không thể tải hồ sơ."))
      .finally(() => setLoading(false));
  }, []);

  return (
    <RoleGuard allowedRoles={["Applicant"]}>
      <div className="cp-stack">
        <div className="cp-page-head">
          <div>
            <p className="cp-eyebrow">Cổng ứng viên</p>
            <h1>Hồ sơ ứng tuyển của tôi</h1>
          </div>
          <Link href="/campaigns" className="cp-btn cp-btn-primary">
            Tìm đợt tuyển mới
          </Link>
        </div>

        {error && <div className="cp-alert cp-alert-danger">{error}</div>}
        {loading ? (
          <div className="cp-card"><p className="muted">Đang tải hồ sơ...</p></div>
        ) : applications.length === 0 ? (
          <div className="cp-card cp-stack">
            <p className="muted" style={{ margin: 0 }}>Bạn chưa nộp hồ sơ nào.</p>
            <div>
              <Link href="/campaigns" className="cp-btn cp-btn-primary cp-btn-sm">
                Khám phá đợt tuyển đang mở
              </Link>
            </div>
          </div>
        ) : (
          <div className="cp-stack">
            {applications.map((app) => {
              const canBook =
                canBookRound1(app.status) || isRound2Unlocked(app.status);
              return (
                <article key={app.id} className="cp-card cp-stack">
                  <div className="cp-between">
                    <div>
                      <span className="cp-eyebrow">{app.clubName}</span>
                      <h2 style={{ margin: "0.2rem 0 0", fontSize: "1.2rem" }}>
                        {app.campaignTitle}
                      </h2>
                    </div>
                    <ApplicationStatusBadge status={app.status} />
                  </div>

                  <RoundStepper status={app.status} />

                  <div className="cp-between">
                    <span className="muted xsmall">
                      Nộp lúc: {formatDateTime(app.createdAtUtc)}
                    </span>
                    <div className="cp-row">
                      <Link
                        href={`/my/applications/${app.id}`}
                        className="cp-btn cp-btn-sm"
                      >
                        Xem chi tiết &amp; Kết quả
                      </Link>
                      {canBook && (
                        <Link
                          href={`/my/applications/${app.id}/booking`}
                          className="cp-btn cp-btn-primary cp-btn-sm"
                        >
                          {isRound2Unlocked(app.status)
                            ? "Chọn / Đổi ca Vòng 2"
                            : "Chọn / Đổi ca Vòng 1"}
                        </Link>
                      )}
                    </div>
                  </div>
                </article>
              );
            })}
          </div>
        )}
      </div>
    </RoleGuard>
  );
}
