"use client";

import Link from "next/link";
import { useParams } from "next/navigation";
import { useState } from "react";
import { Field } from "@/components/forms/Field";
import { ErrorAlert, InfoAlert, SuccessAlert } from "@/components/ui/Feedback";
import { Skeleton } from "@/components/ui/Skeleton";
import { ApiError, publicApi } from "@/lib/api/client";
import { useApiQuery } from "@/lib/api/query";
import type { Schemas } from "@/lib/api/types";
import { formatDateTime } from "@/lib/date-time/format";

type Form = Omit<Schemas["SubmitApplicationRequest"], "consentAccepted">;

const EMPTY: Form = {
  fullName: "",
  studentId: "",
  major: "",
  semester: "",
  email: "",
  phoneNumber: "",
  facebookUrl: "",
};

/** Exactly the 7 fields of the SRS + the consent checkbox. Nothing else is asked. */
const FIELDS: { key: keyof Form; label: string; type?: string; placeholder?: string; autoComplete?: string }[] = [
  { key: "fullName", label: "Họ và tên", autoComplete: "name", placeholder: "Nguyễn Văn A" },
  { key: "studentId", label: "MSSV", placeholder: "SE123456" },
  { key: "major", label: "Ngành", placeholder: "Kỹ thuật phần mềm" },
  { key: "semester", label: "Kì học", placeholder: "Kì 3" },
  { key: "email", label: "Email", type: "email", autoComplete: "email", placeholder: "ban@gmail.com" },
  { key: "phoneNumber", label: "Số điện thoại", type: "tel", autoComplete: "tel", placeholder: "0912345678" },
  { key: "facebookUrl", label: "Link Facebook", type: "url", placeholder: "https://facebook.com/ten.ban" },
];

export default function CampaignPage() {
  const { campaignId } = useParams<{ campaignId: string }>();
  const campaign = useApiQuery(`public:campaign:${campaignId}`, () => publicApi.campaign(campaignId));
  const [form, setForm] = useState<Form>(EMPTY);
  const [consent, setConsent] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [submittedEmail, setSubmittedEmail] = useState<string | null>(null);

  if (campaign.error) return <ErrorAlert error={campaign.error} />;
  if (!campaign.data) return <Skeleton lines={5} />;
  const c = campaign.data;
  const fieldErrors = error instanceof ApiError ? error.fieldErrors : {};

  const submit = async (event: React.FormEvent) => {
    event.preventDefault();
    setError(null);
    setSubmitting(true);
    try {
      await publicApi.apply(campaignId, { ...form, consentAccepted: consent });
      setSubmittedEmail(form.email.trim());
      setForm(EMPTY);
      setConsent(false);
    } catch (err) {
      setError(err);
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="cp-grid-2" style={{ alignItems: "start" }}>
      <section className="cp-stack">
        <div>
          <Link href={`/clubs/${c.clubSlug}`} className="cp-eyebrow">
            {c.clubName}
          </Link>
          <h1 style={{ margin: "0.25rem 0" }}>{c.title}</h1>
          {c.description && <p className="muted">{c.description}</p>}
        </div>
        <div className="cp-card cp-stack">
          <p className="small" style={{ margin: 0 }}>
            Nhận hồ sơ: <strong>{formatDateTime(c.openAt)}</strong> → <strong>{formatDateTime(c.closeAt)}</strong>
          </p>
          <ol className="small" style={{ margin: 0, paddingLeft: "1.2rem" }}>
            {c.rounds
              .slice()
              .sort((a, b) => a.order - b.order)
              .map((round) => (
                <li key={round.order}>{round.name}</li>
              ))}
          </ol>
          <p className="xsmall muted" style={{ margin: 0 }}>
            Sau khi nộp, bạn nhận email có liên kết tra cứu riêng. Giữ kín liên kết này: ai có nó đều xem được trạng
            thái hồ sơ và chọn ca phỏng vấn thay bạn.
          </p>
        </div>
      </section>

      <section className="cp-card cp-stack">
        <h2 style={{ margin: 0, fontSize: "1.15rem" }}>Đơn ứng tuyển</h2>
        {submittedEmail && (
          <SuccessAlert>
            Đã nhận hồ sơ! Chúng tôi vừa gửi email xác nhận kèm liên kết tra cứu tới <strong>{submittedEmail}</strong>.
            Hãy kiểm tra cả hộp thư Spam/Quảng cáo.
          </SuccessAlert>
        )}
        {!c.isAcceptingApplications ? (
          <InfoAlert>Đợt tuyển hiện không trong thời gian nhận hồ sơ.</InfoAlert>
        ) : (
          <form className="cp-stack" onSubmit={(e) => void submit(e)} noValidate>
            {FIELDS.map((field) => (
              <Field key={field.key} id={field.key} label={field.label} error={fieldErrors[field.key]}>
                <input
                  id={field.key}
                  className="cp-input"
                  type={field.type ?? "text"}
                  autoComplete={field.autoComplete}
                  placeholder={field.placeholder}
                  required
                  value={form[field.key]}
                  onChange={(e) => setForm((prev) => ({ ...prev, [field.key]: e.target.value }))}
                />
              </Field>
            ))}
            <label className="cp-row small" style={{ alignItems: "flex-start", flexWrap: "nowrap" }}>
              <input
                type="checkbox"
                checked={consent}
                onChange={(e) => setConsent(e.target.checked)}
                style={{ marginTop: "0.2rem" }}
              />
              <span>
                I understand and accept the challenges and requirements of the {c.clubName} recruitment process.
                <span className="muted"> (Tôi hiểu và chấp nhận các thử thách, yêu cầu của quá trình tuyển thành viên.)</span>
              </span>
            </label>
            <ErrorAlert error={error && Object.keys(fieldErrors).length === 0 ? error : null} />
            {Object.keys(fieldErrors).length > 0 && (
              <div role="alert" className="cp-alert cp-alert-danger">
                Vui lòng kiểm tra lại các trường được đánh dấu.
              </div>
            )}
            <button type="submit" className="cp-btn cp-btn-primary" disabled={submitting || !consent}>
              {submitting ? "Đang gửi..." : "Nộp hồ sơ"}
            </button>
          </form>
        )}
      </section>
    </div>
  );
}
