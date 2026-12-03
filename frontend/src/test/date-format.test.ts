import { describe, expect, it } from "vitest";
import { formatDateTime, localInputToUtcIso, utcIsoToLocalInput } from "@/lib/date-time/format";

describe("Vietnam-time date helpers", () => {
  it("reads datetime-local inputs as UTC+7 and writes them back the same way", () => {
    expect(localInputToUtcIso("2026-12-05T09:00")).toBe("2026-12-05T02:00:00.000Z");
    expect(utcIsoToLocalInput("2026-12-05T02:00:00Z")).toBe("2026-12-05T09:00");
    expect(localInputToUtcIso("")).toBeNull();
  });

  it("shows API UTC times in Vietnam time", () => {
    expect(formatDateTime("2026-12-05T02:00:00Z")).toContain("09:00");
    expect(formatDateTime(null)).toBe("—");
  });
});
