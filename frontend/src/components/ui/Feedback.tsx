import { errorText } from "@/lib/labels";

/** Error box for a failed load or action; shows the API's message for its stable error code. */
export function ErrorAlert({ error, fallback }: { error: unknown; fallback?: string }) {
  if (error === undefined || error === null) return null;
  return (
    <div role="alert" className="cp-alert cp-alert-danger">
      <div>{errorText(error, fallback)}</div>
    </div>
  );
}

export function SuccessAlert({ children }: { children: React.ReactNode }) {
  return (
    <div role="status" className="cp-alert cp-alert-ok">
      <div>{children}</div>
    </div>
  );
}

export function InfoAlert({ children }: { children: React.ReactNode }) {
  return (
    <div className="cp-alert cp-alert-info">
      <div>{children}</div>
    </div>
  );
}

export function EmptyState({ children }: { children: React.ReactNode }) {
  return <p className="cp-empty">{children}</p>;
}
