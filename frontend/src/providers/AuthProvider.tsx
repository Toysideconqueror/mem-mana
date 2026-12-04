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
import { ApiError, authApi, getStoredToken, isTokenExpired, setStoredToken, UNAUTHORIZED_EVENT } from "@/lib/api/client";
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
  /** True once /api/me (or a fresh sign-in) confirmed `me` in this page load; false while it is only the cached copy. */
  isConfirmed: boolean;
  /** Why the stored session could not be confirmed (API unreachable or failing), if it could not. */
  sessionError: unknown;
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
  const [isConfirmed, setIsConfirmed] = useState(false);
  const [sessionError, setSessionError] = useState<unknown>(null);
  const [theme, setTheme] = useState<"dark" | "light">("dark");

  useLayoutEffect(() => {
    const current = document.documentElement.getAttribute("data-theme");
    if (current === "light" || current === "dark") setTheme(current);
    const token = getStoredToken();
    if (!token) return;
    // An expired JWT is dropped at once: keeping it would show staff menus whose every call then fails.
    if (isTokenExpired(token)) {
      setStoredToken(null);
      writeCachedMe(null);
      return;
    }
    // Show the last known profile at once; /api/me confirms it below.
    const cached = readCachedMe();
    if (cached) {
      setMe(cached);
      setIsLoading(false);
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
    setIsConfirmed(false);
    setSessionError(null);
  }, []);

  const refreshMe = useCallback(async () => {
    const token = getStoredToken();
    if (!token || isTokenExpired(token)) {
      signOutLocally();
      setIsLoading(false);
      return;
    }
    try {
      const profile = await authApi.me();
      writeCachedMe(profile);
      setMe(profile);
      setIsConfirmed(true);
      setSessionError(null);
    } catch (err) {
      // A rejected token ends the session. Any other failure (API asleep, unreachable, 5xx) keeps the token so a
      // retry can still confirm it, but is reported: the staff area shows it with "Thử lại" and "Đăng xuất".
      if (err instanceof ApiError && (err.status === 401 || err.status === 403)) signOutLocally();
      else setSessionError(err);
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
    setIsConfirmed(true);
    setSessionError(null);
    setIsLoading(false);
    return confirmed;
  }, []);

  const signInWithGoogle = useCallback(
    async (idToken: string) => {
      const res = await authApi.google(idToken);
      return startSession(res.accessToken, res.me);
    },
    [startSession]
  );

  const devSignIn = useCallback(
    async (email: string) => {
      const res = await authApi.devLogin(email);
      return startSession(res.accessToken);
    },
    [startSession]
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
      isConfirmed,
      sessionError,
      theme,
      toggleTheme,
      signInWithGoogle,
      devSignIn,
      logout: signOutLocally,
      refreshMe,
      rolesIn,
    }),
    [me, isLoading, isConfirmed, sessionError, theme, toggleTheme, signInWithGoogle, devSignIn, signOutLocally, refreshMe, rolesIn]
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error("useAuth must be used inside AuthProvider");
  return ctx;
}
