import React, { act } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { getStoredToken, isTokenExpired, setStoredToken } from "@/lib/api/client";
import type { Me } from "@/lib/api/types";
import { AuthProvider, useAuth } from "@/providers/AuthProvider";

vi.mock("next/navigation", () => ({
  usePathname: () => "/staff",
  useRouter: () => ({ replace: vi.fn(), push: vi.fn() }),
}));

const ME: Me = { id: "u1", email: "admin@gmail.com", name: "Admin", isSystemAdmin: true, clubs: [] };

/** A JWT whose payload carries only `exp` (seconds); the signature is never read by the client. */
function jwt(expSeconds: number): string {
  const payload = btoa(JSON.stringify({ exp: expSeconds })).replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/, "");
  return `header.${payload}.signature`;
}

const nowSeconds = () => Math.floor(Date.now() / 1000);

describe("isTokenExpired", () => {
  it("accepts a JWT that is still valid and rejects an expired or unreadable one", () => {
    expect(isTokenExpired(jwt(nowSeconds() + 3600))).toBe(false);
    expect(isTokenExpired(jwt(nowSeconds() - 60))).toBe(true);
    expect(isTokenExpired("not-a-jwt")).toBe(true);
    expect(isTokenExpired(`a.${btoa("{}")}.c`)).toBe(true);
  });
});

function Probe() {
  const { me, isConfirmed, sessionError } = useAuth();
  return (
    <span data-testid="state">
      {JSON.stringify({ email: me?.email ?? null, isConfirmed, hasError: sessionError !== null })}
    </span>
  );
}

describe("AuthProvider stored session", () => {
  let container: HTMLDivElement;
  let root: Root;

  beforeEach(() => {
    container = document.createElement("div");
    document.body.appendChild(container);
    root = createRoot(container);
  });

  afterEach(() => {
    act(() => root.unmount());
    container.remove();
    vi.unstubAllGlobals();
    setStoredToken(null);
    window.localStorage.clear();
  });

  const state = () => JSON.parse(container.querySelector("[data-testid=state]")!.textContent!) as {
    email: string | null;
    isConfirmed: boolean;
    hasError: boolean;
  };

  const renderProvider = async () => {
    await act(async () => {
      root.render(
        <AuthProvider>
          <Probe />
        </AuthProvider>
      );
    });
  };

  it("drops an expired token and cached profile without calling the API", async () => {
    setStoredToken(jwt(nowSeconds() - 60));
    window.localStorage.setItem("clubpass_me", JSON.stringify(ME));
    const fetchMock = vi.fn();
    vi.stubGlobal("fetch", fetchMock);

    await renderProvider();

    expect(state()).toEqual({ email: null, isConfirmed: false, hasError: false });
    expect(getStoredToken()).toBeNull();
    expect(window.localStorage.getItem("clubpass_me")).toBeNull();
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("keeps a cached session unconfirmed and reports the error when /api/me fails with 5xx", async () => {
    setStoredToken(jwt(nowSeconds() + 3600));
    window.localStorage.setItem("clubpass_me", JSON.stringify(ME));
    vi.stubGlobal(
      "fetch",
      vi.fn().mockResolvedValue(
        new Response(JSON.stringify({ code: "INTERNAL_ERROR", message: "x" }), {
          status: 500,
          headers: { "Content-Type": "application/json" },
        })
      )
    );

    await renderProvider();

    expect(state()).toEqual({ email: ME.email, isConfirmed: false, hasError: true });
  });

  it("confirms the session when /api/me answers", async () => {
    setStoredToken(jwt(nowSeconds() + 3600));
    vi.stubGlobal(
      "fetch",
      vi.fn().mockResolvedValue(
        new Response(JSON.stringify(ME), { status: 200, headers: { "Content-Type": "application/json" } })
      )
    );

    await renderProvider();

    expect(state()).toEqual({ email: ME.email, isConfirmed: true, hasError: false });
  });
});
