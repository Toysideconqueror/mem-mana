import { afterEach, describe, expect, it, vi } from "vitest";
import { ACCESS_TOKEN_HEADER, ApiError, applicantApi, authApi, request, setStoredToken, UNAUTHORIZED_EVENT } from "@/lib/api/client";
import { errorText } from "@/lib/labels";

function mockFetch(status: number, body?: unknown) {
  const fetchMock = vi.fn().mockImplementation(() =>
    Promise.resolve(
      new Response(body === undefined ? null : JSON.stringify(body), {
        status,
        headers: { "Content-Type": "application/json" },
      })
    )
  );
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

describe("API client", () => {
  afterEach(() => {
    vi.unstubAllGlobals();
    setStoredToken(null);
  });

  it("turns the API error format into an ApiError with code, message and camelCase field errors", async () => {
    mockFetch(400, { code: "VALIDATION_ERROR", message: "Dữ liệu không hợp lệ", details: { FullName: ["Bắt buộc"] } });

    const error = await request("/api/x").catch((e: unknown) => e);

    expect(error).toBeInstanceOf(ApiError);
    expect((error as ApiError).code).toBe("VALIDATION_ERROR");
    expect((error as ApiError).fieldErrors).toEqual({ fullName: ["Bắt buộc"] });
  });

  it("sends the staff JWT, and only the X-Access-Token on applicant calls", async () => {
    setStoredToken("staff-jwt");
    const fetchMock = mockFetch(200, { status: "SUBMITTED" });

    await request("/api/me");
    await applicantApi.me("status-token");

    const staffHeaders = fetchMock.mock.calls[0][1].headers as Record<string, string>;
    const applicantHeaders = fetchMock.mock.calls[1][1].headers as Record<string, string>;
    expect(staffHeaders.Authorization).toBe("Bearer staff-jwt");
    expect(applicantHeaders[ACCESS_TOKEN_HEADER]).toBe("status-token");
    expect(applicantHeaders.Authorization).toBeUndefined();
  });

  it("signals an expired staff session on 401, but not for an invalid applicant link", async () => {
    const listener = vi.fn();
    window.addEventListener(UNAUTHORIZED_EVENT, listener);
    mockFetch(401, { code: "UNAUTHORIZED", message: "x" });

    await request("/api/me").catch(() => undefined);
    await applicantApi.me("bad").catch(() => undefined);

    expect(listener).toHaveBeenCalledTimes(1);
    window.removeEventListener(UNAUTHORIZED_EVENT, listener);
  });

  it("signs in without an old stored JWT, and a failed sign-in is not an expired session", async () => {
    setStoredToken("old-jwt");
    const listener = vi.fn();
    window.addEventListener(UNAUTHORIZED_EVENT, listener);
    const fetchMock = mockFetch(401, { code: "GOOGLE_TOKEN_INVALID", message: "x" });

    await authApi.google("id-token").catch(() => undefined);

    const headers = fetchMock.mock.calls[0][1].headers as Record<string, string>;
    expect(headers.Authorization).toBeUndefined();
    expect(listener).not.toHaveBeenCalled();
    window.removeEventListener(UNAUTHORIZED_EVENT, listener);
  });

  it("reports a network failure as NETWORK_ERROR", async () => {
    vi.stubGlobal("fetch", vi.fn().mockRejectedValue(new TypeError("Failed to fetch")));

    const error = (await request("/api/x").catch((e: unknown) => e)) as ApiError;

    expect(error.code).toBe("NETWORK_ERROR");
    expect(errorText(error)).toContain("Không kết nối được");
  });

  it("shows friendly text for known codes and the server message otherwise", () => {
    expect(errorText(new ApiError(409, "SLOT_FULL", "server"))).toContain("hết chỗ");
    expect(errorText(new ApiError(409, "OTHER", "Thông điệp máy chủ"))).toBe("Thông điệp máy chủ");
  });
});
