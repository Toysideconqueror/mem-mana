"use client";

import { useCallback, useEffect, useRef, useSyncExternalStore } from "react";

/**
 * Tiny stale-while-revalidate cache for GET calls.
 *
 * - A page that was already visited renders its last data instantly, then refreshes it in the background.
 * - Identical requests that are in flight at the same time share one network call.
 * - The cache lives only in memory (never in storage) and is wiped on login / logout, so data of one
 *   account is never shown to another.
 */

interface Entry {
  data?: unknown;
  error?: unknown;
  promise?: Promise<unknown>;
  seq: number;
}

const store = new Map<string, Entry>();
const listeners = new Map<string, Set<() => void>>();
// Mounted queries, so a cleared cache is refilled for what is on screen right now.
const active = new Map<string, Set<() => void>>();
let generation = 0;

function notify(key: string) {
  listeners.get(key)?.forEach((listener) => listener());
}

function fetchQuery<T>(key: string, fetcher: () => Promise<T>, force: boolean): Promise<T> {
  const current = store.get(key);
  if (current?.promise && !force) {
    return current.promise as Promise<T>;
  }

  const gen = generation;
  const seq = (current?.seq ?? 0) + 1;
  const isLatest = () => gen === generation && store.get(key)?.seq === seq;

  const promise = fetcher().then(
    (data) => {
      if (isLatest()) {
        store.set(key, { data, seq });
        notify(key);
      }
      return data;
    },
    (error: unknown) => {
      if (isLatest()) {
        store.set(key, { data: store.get(key)?.data, error, seq });
        notify(key);
      }
      throw error;
    }
  );

  store.set(key, { data: current?.data, error: current?.error, promise, seq });
  return promise;
}

/** Drops every cached response (call on login, logout and session expiry). */
export function clearQueryCache(): void {
  generation += 1;
  const keys = [...store.keys()];
  store.clear();
  keys.forEach(notify);
  active.forEach((refetchers) => refetchers.forEach((refetch) => refetch()));
}

export interface QueryResult<T> {
  data: T | undefined;
  error: unknown;
  /** True while there is nothing to show yet (first visit, or `key` still null). */
  isLoading: boolean;
  /** Refetches now; resolves when fresh data (or an error) is stored. */
  reload: () => Promise<void>;
}

/**
 * Cached data fetching for client pages. `key` must identify the request (path + params);
 * pass `null` to wait (e.g. until the signed-in user is known).
 */
export function useApiQuery<T>(key: string | null, fetcher: () => Promise<T>): QueryResult<T> {
  const fetcherRef = useRef(fetcher);
  fetcherRef.current = fetcher;

  const subscribe = useCallback(
    (onChange: () => void) => {
      if (!key) {
        return () => {};
      }
      let set = listeners.get(key);
      if (!set) {
        set = new Set();
        listeners.set(key, set);
      }
      set.add(onChange);
      return () => {
        set.delete(onChange);
      };
    },
    [key]
  );

  const entry = useSyncExternalStore(
    subscribe,
    () => (key ? store.get(key) : undefined),
    () => undefined
  );

  useEffect(() => {
    if (!key) {
      return;
    }
    const refetch = () => {
      fetchQuery(key, () => fetcherRef.current(), false).catch(() => {
        // surfaced through `error`
      });
    };
    let set = active.get(key);
    if (!set) {
      set = new Set();
      active.set(key, set);
    }
    set.add(refetch);
    refetch();
    return () => {
      set.delete(refetch);
    };
  }, [key]);

  const reload = useCallback(async () => {
    if (!key) {
      return;
    }
    try {
      await fetchQuery(key, () => fetcherRef.current(), true);
    } catch {
      // surfaced through `error`
    }
  }, [key]);

  const data = entry?.data as T | undefined;
  const error = entry?.error;
  return {
    data,
    error,
    isLoading: data === undefined && error === undefined,
    reload,
  };
}

export function errorMessage(error: unknown, fallback: string): string | null {
  if (error === undefined || error === null) {
    return null;
  }
  return error instanceof Error && error.message ? error.message : fallback;
}
