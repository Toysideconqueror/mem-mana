/**
 * One key per user action (a click on "Đặt ca"), reused when the same action is retried after a network error,
 * so the server books once even if the first answer was lost. A new action gets a new key.
 */
export function newIdempotencyKey(): string {
  if (typeof crypto !== "undefined" && typeof crypto.randomUUID === "function") {
    return crypto.randomUUID();
  }
  return `${Date.now().toString(36)}-${Math.random().toString(36).slice(2)}-${Math.random().toString(36).slice(2)}`;
}
