"use client";

import { usePathname, useRouter } from "next/navigation";
import React, {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useLayoutEffect,
  useMemo,
  useState,
} from "react";
import { ApiError, authApi, getStoredToken, setStoredToken, UNAUTHORIZED_EVENT } from "@/lib/api/client";
import { clearQueryCache } from "@/lib/api/query";
import type { Me, StaffRole } from "@/lib/api/types";

/**
 * Staff session only. Applicants never sign in: they use the private link from their email (/status#t=...).
 * The JWT proves who the person is; what they may do is re-checked by the API on every request, so the roles
 * kept here only decide which menus to show.
 */
interface AuthContextValue {
  me: Me | null;
  isLoading: boolean;
  theme: "dark" | "light";
  toggleTheme: () => void;
  signInWithGoogle: (idToken: string) => Promise<Me>;
  devSignIn: (email: string) => Promise<Me>;
  logout: () => void;
  refreshMe: () => Promise<void>;
  /** Roles of the signed-in person in a club (a system admin acts as manager everywhere). */
  rolesIn: (clubId: string) => StaffRole[];
}

const AuthContext = createContext<AuthContextValue | null>(null);
const ME_STORAGE_KEY = "clubpass_me";

function readCachedMe(): Me | null {
  try {
    const raw = window.localStorage.getItem(ME_STORAGE_KEY);
    return raw ? (JSON.parse(raw) as Me) : null;
  } catch {
    return null;
  }
}

function writeCachedMe(me: Me | null): void {
  try {
    if (me) window.localStorage.setItem(ME_STORAGE_KEY, JSON.stringify(me));
    else window.localStorage.removeItem(ME_STORAGE_KEY);
  } catch {
    // ignore storage errors
  }
}

export function AuthProvider({ children }: { children: React.ReactNode }) {
  const router = useRouter();
  const pathname = usePathname();
  const [me, setMe] = useState<Me | null>(null);
  const [isLoading, setIsLoading] = useState(true);
  const [theme, setTheme] = useState<"dark" | "light">("dark");

  useLayoutEffect(() => {
    const current = document.documentElement.getAttribute("data-theme");
    if (current === "light" || current === "dark") setTheme(current);
    // Show the last known profile at once; /api/me confirms it below.
    if (getStoredToken()) {
      const cached = readCachedMe();
      if (cached) {
        setMe(cached);
        setIsLoading(false);
      }
    }
  }, []);

  const toggleTheme = useCallback(() => {
    setTheme((prev) => {
      const next = prev === "dark" ? "light" : "dark";
      document.documentElement.setAttribute("data-theme", next);
      try {
        window.localStorage.setItem("cp-theme", next);
      } catch {
        // ignore
      }
      return next;
    });
  }, []);

  const signOutLocally = useCallback(() => {
    setStoredToken(null);
    writeCachedMe(null);
    clearQueryCache();
    setMe(null);
  }, []);

  const refreshMe = useCallback(async () => {
    if (!getStoredToken()) {
      setMe(null);
      setIsLoading(false);
      return;
    }
    try {
      const profile = await authApi.me();
      writeCachedMe(profile);
      setMe(profile);
    } catch (err) {
      // Only a rejected token ends the session; a cold or unreachable API keeps the user signed in.
      if (err instanceof ApiError && (err.status === 401 || err.status === 403)) signOutLocally();
    } finally {
      setIsLoading(false);
    }
  }, [signOutLocally]);

  useEffect(() => {
    void refreshMe();
  }, [refreshMe]);

  useEffect(() => {
    const handleUnauthorized = () => {
      signOutLocally();
      if (pathname.startsWith("/staff")) router.replace(`/login?next=${encodeURIComponent(pathname)}`);
    };
    window.addEventListener(UNAUTHORIZED_EVENT, handleUnauthorized);
    return () => window.removeEventListener(UNAUTHORIZED_EVENT, handleUnauthorized);
  }, [pathname, router, signOutLocally]);

  const startSession = useCallback(async (token: string, profile?: Me) => {
    clearQueryCache();
    setStoredToken(token);
    const confirmed = profile ?? (await authApi.me(token));
    writeCachedMe(confirmed);
    setMe(confirmed);
    setIsLoading(false);
    return confirmed;
  }, []);

  // Drop whatever an earlier session left in the browser before signing in again.
  const clearStoredSession = useCallback(() => {
    setStoredToken(null);
    writeCachedMe(null);
  }, []);

  const signInWithGoogle = useCallback(
    async (idToken: string) => {
      clearStoredSession();
      const res = await authApi.google(idToken);
      return startSession(res.accessToken, res.me);
    },
    [clearStoredSession, startSession]
  );

  const devSignIn = useCallback(
    async (email: string) => {
      clearStoredSession();
      const res = await authApi.devLogin(email);
      return startSession(res.accessToken);
    },
    [clearStoredSession, startSession]
  );

  const rolesIn = useCallback(
    (clubId: string): StaffRole[] => {
      if (!me) return [];
      if (me.isSystemAdmin) return ["CLUB_MANAGER", "RECRUITER", "INTERVIEWER"];
      return me.clubs.find((club) => club.clubId === clubId)?.roles ?? [];
    },
    [me]
  );

  const value = useMemo<AuthContextValue>(
    () => ({
      me,
      isLoading,
      theme,
      toggleTheme,
      signInWithGoogle,
      devSignIn,
      logout: signOutLocally,
      refreshMe,
      rolesIn,
    }),
    [me, isLoading, theme, toggleTheme, signInWithGoogle, devSignIn, signOutLocally, refreshMe, rolesIn]
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error("useAuth must be used inside AuthProvider");
  return ctx;
}
