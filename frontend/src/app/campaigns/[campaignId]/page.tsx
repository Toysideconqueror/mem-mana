"use client";

import Link from "next/link";
import { useParams } from "next/navigation";
import { useRef, useState } from "react";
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
  const formCard = useRef<HTMLElement>(null);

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
      // The confirmation replaces the long form: bring its top into view instead of leaving the reader mid-page.
      formCard.current?.scrollIntoView({ behavior: "smooth", block: "start" });
    } catch (err) {
      setError(err);
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="cp-split">
      <section className="cp-stack">
        <div>
          <Link href={`/clubs/${c.clubSlug}`} className="cp-eyebrow">
            {c.clubName}
          </Link>
          <h1 style={{ margin: "0.4rem 0 0.5rem", fontSize: "clamp(1.7rem, 3vw, 2.4rem)", letterSpacing: "-0.035em" }}>{c.title}</h1>
          {c.description && <p className="muted" style={{ margin: 0 }}>{c.description}</p>}
        </div>
        <div className="cp-card cp-stack">
          <div className="cp-between">
            <span className="cp-eyebrow">Thời gian nhận hồ sơ</span>
            <span className={`cp-badge ${c.isAcceptingApplications ? "cp-badge-ok" : ""}`}>
              {c.isAcceptingApplications ? "Đang nhận hồ sơ" : "Không nhận hồ sơ"}
            </span>
          </div>
          <p style={{ margin: 0 }}>
            <strong>{formatDateTime(c.openAt)}</strong> → <strong>{formatDateTime(c.closeAt)}</strong>
          </p>
          <span className="cp-eyebrow">Các vòng</span>
          <ol className="cp-steps" style={{ marginTop: 0, gridTemplateColumns: "1fr" }}>
            {c.rounds
              .slice()
              .sort((a, b) => a.order - b.order)
              .map((round, i) => (
                <li key={round.order}>
                  <b>{i + 1}</b>
                  <span style={{ color: "var(--fg)" }}>{round.name}</span>
                </li>
              ))}
          </ol>
          <p className="xsmall muted" style={{ margin: 0 }}>
            Sau khi nộp, bạn nhận email có liên kết tra cứu riêng. Giữ kín liên kết này: ai có nó đều xem được trạng
            thái hồ sơ và chọn ca phỏng vấn thay bạn.
          </p>
        </div>
      </section>

      <section ref={formCard} className="cp-card cp-stack" style={{ scrollMarginTop: "6.5rem" }}>
        <div className="cp-card-head">
          <h2 className="cp-card-title">{submittedEmail ? "Đã nộp hồ sơ" : "Đơn ứng tuyển"}</h2>
          {!submittedEmail && <span className="xsmall muted">7 trường · không cần tài khoản</span>}
        </div>
        {submittedEmail ? (
          <>
            <SuccessAlert>
              Đã nhận hồ sơ! Chúng tôi vừa gửi email xác nhận kèm liên kết tra cứu tới <strong>{submittedEmail}</strong>.
              Hãy kiểm tra cả hộp thư Spam/Quảng cáo.
            </SuccessAlert>
            <ol className="cp-steps" style={{ marginTop: 0, gridTemplateColumns: "1fr" }}>
              <li>
                <b>1</b>
                <span>Mở email xác nhận và bấm liên kết tra cứu riêng của bạn.</span>
              </li>
              <li>
                <b>2</b>
                <span>Theo dõi kết quả vòng 1 trên trang tra cứu; nếu đạt, bạn tự chọn ca phỏng vấn tại đó.</span>
              </li>
            </ol>
            <div className="cp-row">
              <Link href="/status" className="cp-btn cp-btn-primary cp-btn-sm">
                Đến trang tra cứu
              </Link>
              <button type="button" className="cp-btn cp-btn-sm" onClick={() => setSubmittedEmail(null)}>
                Nộp hồ sơ khác
              </button>
            </div>
          </>
        ) : !c.isAcceptingApplications ? (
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
                  aria-invalid={fieldErrors[field.key]?.length ? true : undefined}
                  value={form[field.key]}
                  onChange={(e) => setForm((prev) => ({ ...prev, [field.key]: e.target.value }))}
                />
              </Field>
            ))}
            <label className="cp-check">
              <input type="checkbox" checked={consent} onChange={(e) => setConsent(e.target.checked)} />
              <span>
                I understand and accept the challenges and requirements of the {c.clubName} recruitment process.
                <span className="muted"> (Tôi hiểu và chấp nhận các thử thách, yêu cầu của quá trình tuyển thành viên.)</span>
              </span>
            </label>
            <ErrorAlert error={error && Object.keys(fieldErrors).length === 0 ? error : null} />
            {Object.keys(fieldErrors).length > 0 && (
              <div role="alert" className="cp-alert cp-alert-danger">
                <div>Vui lòng kiểm tra lại các trường được đánh dấu.</div>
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
