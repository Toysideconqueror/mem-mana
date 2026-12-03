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
import {
  ApiError,
  authApi,
  clearStoredToken,
  getStoredToken,
  setStoredToken,
  UNAUTHORIZED_EVENT,
} from "@/lib/api/client";
import { clearQueryCache } from "@/lib/api/query";
import type {
  LoginRequest,
  RegisterRequest,
  UserSummaryDto,
} from "@/types/api";

interface AuthContextValue {
  user: UserSummaryDto | null;
  token: string | null;
  isLoading: boolean;
  theme: "dark" | "light";
  toggleTheme: () => void;
  login: (payload: LoginRequest) => Promise<UserSummaryDto>;
  register: (payload: RegisterRequest) => Promise<UserSummaryDto>;
  logout: () => void;
  refreshMe: () => Promise<void>;
}

const AuthContext = createContext<AuthContextValue | null>(null);

// Last known profile for the stored token: lets pages render at once instead of waiting for /me.
// The API still checks every request (stale role/club tokens get 401), so this is display-only.
const USER_STORAGE_KEY = "clubpass_user";

function readCachedUser(): UserSummaryDto | null {
  try {
    const raw = window.localStorage.getItem(USER_STORAGE_KEY);
    return raw ? (JSON.parse(raw) as UserSummaryDto) : null;
  } catch {
    return null;
  }
}

function writeCachedUser(user: UserSummaryDto | null): void {
  try {
    if (user) {
      window.localStorage.setItem(USER_STORAGE_KEY, JSON.stringify(user));
    } else {
      window.localStorage.removeItem(USER_STORAGE_KEY);
    }
  } catch {
    // ignore storage errors
  }
}

export function AuthProvider({ children }: { children: React.ReactNode }) {
  const router = useRouter();
  const pathname = usePathname();
  const [user, setUser] = useState<UserSummaryDto | null>(null);
  const [token, setToken] = useState<string | null>(null);
  const [isLoading, setIsLoading] = useState(true);
  const [theme, setTheme] = useState<"dark" | "light">("dark");

  // The inline script in the root layout already applied the saved theme before first paint.
  useLayoutEffect(() => {
    const current = document.documentElement.getAttribute("data-theme");
    if (current === "light" || current === "dark") {
      setTheme(current);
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
    clearStoredToken();
    writeCachedUser(null);
    clearQueryCache();
    setToken(null);
    setUser(null);
  }, []);

  const refreshMe = useCallback(async () => {
    const existing = getStoredToken();
    if (!existing) {
      writeCachedUser(null);
      setUser(null);
      setToken(null);
      setIsLoading(false);
      return;
    }

    try {
      const profile = await authApi.me(existing);
      writeCachedUser(profile);
      setToken(existing);
      setUser(profile);
    } catch (err) {
      // Only a rejected token ends the session; a network error or a cold API keeps the user signed in.
      if (err instanceof ApiError && (err.status === 401 || err.status === 403 || err.status === 404)) {
        signOutLocally();
      }
    } finally {
      setIsLoading(false);
    }
  }, [signOutLocally]);

  // Before first paint: show the cached profile right away, then confirm it with /me in the background.
  useLayoutEffect(() => {
    const existing = getStoredToken();
    const cached = existing ? readCachedUser() : null;
    if (existing && cached) {
      setToken(existing);
      setUser(cached);
      setIsLoading(false);
    }
  }, []);

  useEffect(() => {
    void refreshMe();
  }, [refreshMe]);

  useEffect(() => {
    const handleUnauthorized = () => {
      signOutLocally();
      if (pathname !== "/login" && pathname !== "/register") {
        router.replace("/login");
      }
    };
    window.addEventListener(UNAUTHORIZED_EVENT, handleUnauthorized);
    return () => {
      window.removeEventListener(UNAUTHORIZED_EVENT, handleUnauthorized);
    };
  }, [pathname, router, signOutLocally]);

  const login = useCallback(async (payload: LoginRequest) => {
    const res = await authApi.login(payload);
    clearQueryCache();
    setStoredToken(res.accessToken);
    writeCachedUser(res.user);
    setToken(res.accessToken);
    setUser(res.user);
    return res.user;
  }, []);

  const register = useCallback(async (payload: RegisterRequest) => {
    const res = await authApi.register(payload);
    clearQueryCache();
    setStoredToken(res.accessToken);
    writeCachedUser(res.user);
    setToken(res.accessToken);
    setUser(res.user);
    return res.user;
  }, []);

  const logout = useCallback(() => {
    signOutLocally();
  }, [signOutLocally]);

  const value = useMemo<AuthContextValue>(
    () => ({
      user,
      token,
      isLoading,
      theme,
      toggleTheme,
      login,
      register,
      logout,
      refreshMe,
    }),
    [user, token, isLoading, theme, toggleTheme, login, register, logout, refreshMe]
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext);
  if (!ctx) {
    throw new Error("useAuth must be used inside AuthProvider");
  }
  return ctx;
}
