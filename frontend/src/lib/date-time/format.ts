const ZONE = "Asia/Ho_Chi_Minh";

function valid(value: string | null | undefined): Date | null {
  if (!value) return null;
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? null : date;
}

/** "08:30 05/12/2026" in Vietnam time (the API stores UTC). */
export function formatDateTime(isoUtc: string | null | undefined): string {
  const date = valid(isoUtc);
  if (!date) return "—";
  return new Intl.DateTimeFormat("vi-VN", {
    timeZone: ZONE,
    day: "2-digit",
    month: "2-digit",
    year: "numeric",
    hour: "2-digit",
    minute: "2-digit",
  }).format(date);
}

/** "T6, 05/12 · 08:30 – 09:30" in Vietnam time. */
export function formatTimeRange(startUtc: string, endUtc: string): string {
  const start = valid(startUtc);
  const end = valid(endUtc);
  if (!start || !end) return "—";
  const day = new Intl.DateTimeFormat("vi-VN", { timeZone: ZONE, weekday: "short", day: "2-digit", month: "2-digit" })
    .format(start);
  const time = new Intl.DateTimeFormat("vi-VN", { timeZone: ZONE, hour: "2-digit", minute: "2-digit" });
  return `${day} · ${time.format(start)} – ${time.format(end)}`;
}

/** Vietnam has no daylight saving: always UTC+07:00. */
const VN_OFFSET_MS = 7 * 60 * 60_000;

/**
 * Value of an <input type="datetime-local"> → UTC ISO for the API. Inputs are read as Vietnam time (the same zone
 * every date on screen is shown in), whatever time zone the browser is set to.
 */
export function localInputToUtcIso(localValue: string): string | null {
  if (!/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}/.test(localValue)) return null;
  const date = new Date(`${localValue.slice(0, 16)}:00+07:00`);
  return Number.isNaN(date.getTime()) ? null : date.toISOString();
}

/** UTC ISO from the API → value for an <input type="datetime-local"> in Vietnam time. */
export function utcIsoToLocalInput(isoUtc: string | null | undefined): string {
  const date = valid(isoUtc);
  if (!date) return "";
  return new Date(date.getTime() + VN_OFFSET_MS).toISOString().slice(0, 16);
}
