"use client";

import type { ApplicationStatus } from "@/types/api";

interface StepItem {
  key: string;
  label: string;
  state: "done" | "active" | "pending" | "failed";
}

function resolveSteps(status: ApplicationStatus): StepItem[] {
  const steps: StepItem[] = [
    { key: "submit", label: "1. Nộp hồ sơ", state: "done" },
    { key: "r1-approve", label: "2. Duyệt Vòng 1", state: "pending" },
    { key: "r1-interview", label: "3. PV Vòng 1", state: "pending" },
    { key: "r2-interview", label: "4. PV Vòng 2", state: "pending" },
    { key: "final", label: "5. Kết quả cuối", state: "pending" },
  ];

  switch (status) {
    case "Submitted":
      steps[1].state = "active";
      break;
    case "ApprovedForRound1":
      steps[1].state = "done";
      steps[2].state = "active";
      break;
    case "Round1Booked":
      steps[1].state = "done";
      steps[2].state = "active";
      break;
    case "Round1Failed":
      steps[1].state = "done";
      steps[2].state = "failed";
      break;
    case "Round1Passed":
      steps[1].state = "done";
      steps[2].state = "done";
      steps[3].state = "active";
      break;
    case "Round2Booked":
      steps[1].state = "done";
      steps[2].state = "done";
      steps[3].state = "active";
      break;
    case "Accepted":
      steps[1].state = "done";
      steps[2].state = "done";
      steps[3].state = "done";
      steps[4].state = "done";
      break;
    case "Rejected":
      steps[4].state = "failed";
      break;
  }

  return steps;
}

export function RoundStepper({ status }: { status: ApplicationStatus }) {
  const steps = resolveSteps(status);
  return (
    <div className="cp-stepper" role="list" aria-label="Tiến độ 2 vòng phỏng vấn">
      {steps.map((step) => (
        <div key={step.key} role="listitem" className={`cp-step ${step.state}`}>
          <strong>{step.label}</strong>
        </div>
      ))}
    </div>
  );
}
