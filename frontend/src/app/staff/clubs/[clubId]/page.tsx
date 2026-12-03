"use client";

import Link from "next/link";
import { useParams } from "next/navigation";
import { useState } from "react";
import { CampaignStatusBadge, EmailStatusBadge, RoleBadge } from "@/components/ui/Badges";
import { EmptyState, ErrorAlert, InfoAlert, SuccessAlert } from "@/components/ui/Feedback";
import { Tabs } from "@/components/ui/Tabs";
import { CampaignForm } from "@/features/staff/CampaignForm";
import { publicApi, staffApi } from "@/lib/api/client";
import { useApiQuery } from "@/lib/api/query";
import { formatDateTime } from "@/lib/date-time/format";
import { EMAIL_TYPE_LABELS } from "@/lib/labels";
import { useAuth } from "@/providers/AuthProvider";

type Tab = "campaigns" | "staff" | "emails";

export default function ClubWorkspace() {
  const { clubId } = useParams<{ clubId: string }>();
  const { me, rolesIn } = useAuth();
  const roles = rolesIn(clubId);
  const isManager = roles.includes("CLUB_MANAGER");
  const isRecruiter = roles.includes("RECRUITER");
  const onlyInterviewer = !isManager && !isRecruiter;
  const [tab, setTab] = useState<Tab>("campaigns");
  const clubs = useApiQuery(me?.isSystemAdmin ? "public:clubs" : null, () => publicApi.clubs());
  const clubName =
    me?.clubs.find((club) => club.clubId === clubId)?.name ?? clubs.data?.find((club) => club.id === clubId)?.name ?? "CLB";

  return (
    <div className="cp-stack">
      <div className="cp-page-head">
        <div>
          <p className="cp-eyebrow">Không gian CLB</p>
          <h1>{clubName}</h1>
          <span className="cp-row">
            {roles.map((role) => (
              <RoleBadge key={role} role={role} />
            ))}
          </span>
        </div>
      </div>
      {onlyInterviewer ? (
        <InfoAlert>
          Người phỏng vấn làm việc theo ca được phân công: mở <Link href="/staff/schedule">Lịch phỏng vấn của tôi</Link>.
        </InfoAlert>
      ) : (
        <>
          <Tabs<Tab>
            active={tab}
            onChange={setTab}
            items={[
              { key: "campaigns", label: "Đợt tuyển" },
              { key: "staff", label: "Nhân sự & phân quyền", hidden: !isManager },
              { key: "emails", label: "Nhật ký email" },
            ]}
          />
          {tab === "campaigns" && <CampaignsTab clubId={clubId} canCreate={isManager} />}
          {tab === "staff" && isManager && <StaffTab clubId={clubId} />}
          {tab === "emails" && <EmailsTab clubId={clubId} canRetry={isManager} />}
        </>
      )}
    </div>
  );
}

function CampaignsTab({ clubId, canCreate }: { clubId: string; canCreate: boolean }) {
  const campaigns = useApiQuery(`club:${clubId}:campaigns`, () => staffApi.campaigns(clubId));
  const [creating, setCreating] = useState(false);

  return (
    <div className="cp-stack">
      <ErrorAlert error={campaigns.error} />
      {canCreate &&
        (creating ? (
          <div className="cp-card cp-stack">
            <strong>Tạo đợt tuyển (nháp)</strong>
            <CampaignForm
              submitLabel="Tạo nháp"
              onSubmit={async (body) => {
                await staffApi.createCampaign(clubId, body);
                setCreating(false);
                await campaigns.reload();
              }}
              onCancel={() => setCreating(false)}
            />
          </div>
        ) : (
          <div>
            <button type="button" className="cp-btn cp-btn-primary cp-btn-sm" onClick={() => setCreating(true)}>
              + Tạo đợt tuyển
            </button>
          </div>
        ))}
      {campaigns.data?.length === 0 && <EmptyState>CLB chưa có đợt tuyển nào.</EmptyState>}
      {campaigns.data?.map((campaign) => (
        <Link
          key={campaign.id}
          href={`/staff/campaigns/${campaign.id}?club=${clubId}`}
          className="cp-card cp-between"
          style={{ textDecoration: "none" }}
        >
          <span className="cp-stack" style={{ gap: "0.2rem" }}>
            <strong>{campaign.title}</strong>
            <span className="small muted">
              {formatDateTime(campaign.openAt)} → {formatDateTime(campaign.closeAt)} · {campaign.applicationCount} hồ sơ
            </span>
          </span>
          <CampaignStatusBadge status={campaign.status} />
        </Link>
      ))}
    </div>
  );
}

function StaffTab({ clubId }: { clubId: string }) {
  const staff = useApiQuery(`club:${clubId}:staff`, () => staffApi.staff(clubId));
  const [email, setEmail] = useState("");
  const [role, setRole] = useState<"RECRUITER" | "INTERVIEWER">("INTERVIEWER");
  const [error, setError] = useState<unknown>(null);
  const [done, setDone] = useState<string | null>(null);

  const run = async (action: () => Promise<unknown>, message: string) => {
    setError(null);
    setDone(null);
    try {
      await action();
      setDone(message);
      await staff.reload();
    } catch (err) {
      setError(err);
    }
  };

  return (
    <div className="cp-stack">
      <form
        className="cp-card cp-row"
        onSubmit={(e) => {
          e.preventDefault();
          void run(async () => {
            await staffApi.grantStaff(clubId, email.trim(), role);
            setEmail("");
          }, `Đã cấp quyền cho ${email.trim()}.`);
        }}
      >
        <input
          className="cp-input"
          style={{ flex: 1, minWidth: 220 }}
          type="email"
          placeholder="gmail.nhan.su@gmail.com"
          aria-label="Gmail nhân sự"
          value={email}
          onChange={(e) => setEmail(e.target.value)}
          required
        />
        <select className="cp-select" aria-label="Vai trò" value={role} onChange={(e) => setRole(e.target.value as typeof role)}>
          <option value="INTERVIEWER">Người phỏng vấn</option>
          <option value="RECRUITER">Ban tuyển</option>
        </select>
        <button type="submit" className="cp-btn cp-btn-primary cp-btn-sm">
          Cấp quyền
        </button>
      </form>
      {done && <SuccessAlert>{done}</SuccessAlert>}
      <ErrorAlert error={error ?? staff.error} />
      <div className="cp-table-wrap">
        <table className="cp-table">
          <thead>
            <tr>
              <th>Gmail</th>
              <th>Vai trò</th>
              <th>Trạng thái</th>
              <th>Cấp bởi</th>
              <th />
            </tr>
          </thead>
          <tbody>
            {staff.data?.map((permission) => (
              <tr key={permission.id}>
                <td>{permission.email}</td>
                <td>
                  <RoleBadge role={permission.role} />
                </td>
                <td>
                  {permission.status === "ACTIVE" ? (
                    <span className="cp-badge cp-badge-ok">Đang hoạt động</span>
                  ) : (
                    <span className="cp-badge cp-badge-danger" title={`${permission.revokedBy} · ${formatDateTime(permission.revokedAt)}`}>
                      Đã thu hồi
                    </span>
                  )}
                </td>
                <td className="small muted">
                  {permission.grantedBy}
                  <br />
                  {formatDateTime(permission.grantedAt)}
                </td>
                <td>
                  {permission.status === "ACTIVE" && (
                    <button
                      type="button"
                      className="cp-btn cp-btn-danger cp-btn-sm"
                      onClick={() =>
                        void run(() => staffApi.revokePermission(permission.id), `Đã thu hồi quyền của ${permission.email}.`)
                      }
                    >
                      Thu hồi
                    </button>
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}

function EmailsTab({ clubId, canRetry }: { clubId: string; canRetry: boolean }) {
  const emails = useApiQuery(`club:${clubId}:emails`, () => staffApi.emailDeliveries(clubId));
  const [error, setError] = useState<unknown>(null);
  const [busy, setBusy] = useState<string | null>(null);

  const retry = async (id: string) => {
    setError(null);
    setBusy(id);
    try {
      await staffApi.retryEmail(id);
    } catch (err) {
      setError(err);
    } finally {
      setBusy(null);
      await emails.reload();
    }
  };

  return (
    <div className="cp-stack">
      <ErrorAlert error={error ?? emails.error} />
      {emails.data?.length === 0 && <EmptyState>Chưa có email nào.</EmptyState>}
      <div className="cp-table-wrap">
        <table className="cp-table">
          <thead>
            <tr>
              <th>Loại</th>
              <th>Người nhận</th>
              <th>Trạng thái</th>
              <th>Lần gửi</th>
              <th>Cập nhật</th>
              <th />
            </tr>
          </thead>
          <tbody>
            {emails.data?.map((email) => (
              <tr key={email.id}>
                <td className="small">{EMAIL_TYPE_LABELS[email.type]}</td>
                <td className="small">
                  {email.toEmail}
                  <br />
                  <span className="muted">{email.subject}</span>
                </td>
                <td>
                  <EmailStatusBadge status={email.status} />
                  {email.lastError && <div className="xsmall muted">{email.lastError}</div>}
                </td>
                <td>{email.attemptCount}</td>
                <td className="small muted">{formatDateTime(email.updatedAt)}</td>
                <td>
                  {canRetry && email.status === "FAILED" && (
                    <button type="button" className="cp-btn cp-btn-sm" disabled={busy === email.id} onClick={() => void retry(email.id)}>
                      Gửi lại
                    </button>
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}
