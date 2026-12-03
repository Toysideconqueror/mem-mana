import type { ApplicantStatus } from "@/lib/api/types";

type StepState = "done" | "active" | "pending" | "failed";

/** Applicant progress: only published results are ever reflected (the API computes the status). */
export function stepsFor(status: ApplicantStatus): { label: string; state: StepState }[] {
  const s: StepState[] = ["done", "active", "pending", "pending", "pending"];
  switch (status) {
    case "SCREENING_FAILED":
      s[1] = "failed";
      break;
    case "INTERVIEW_INVITED":
      s[1] = "done";
      s[2] = "active";
      break;
    case "INTERVIEW_BOOKED":
      s[1] = "done";
      s[2] = "done";
      s[3] = "active";
      break;
    case "ACCEPTED":
      s.fill("done");
      break;
    case "REJECTED":
      s[1] = "done";
      s[2] = "done";
      s[3] = "done";
      s[4] = "failed";
      break;
  }
  return ["1. Nộp hồ sơ", "2. Vòng 1: xét hồ sơ", "3. Chọn ca phỏng vấn", "4. Vòng 2: phỏng vấn", "5. Kết quả"].map(
    (label, i) => ({ label, state: s[i] })
  );
}

export function StatusStepper({ status }: { status: ApplicantStatus }) {
  return (
    <div className="cp-stepper" role="list" aria-label="Tiến độ hồ sơ">
      {stepsFor(status).map((step) => (
        <div key={step.label} role="listitem" className={`cp-step ${step.state}`}>
          <strong>{step.label}</strong>
        </div>
      ))}
    </div>
  );
}
