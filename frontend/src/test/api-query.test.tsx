import React, { act } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { clearQueryCache, useApiQuery } from "@/lib/api/query";

function Probe({ queryKey, fetcher }: { queryKey: string | null; fetcher: () => Promise<string> }) {
  const { data, isLoading, error } = useApiQuery(queryKey, fetcher);
  return (
    <p>
      {isLoading ? "loading" : error ? "error" : data}
    </p>
  );
}

describe("useApiQuery (stale-while-revalidate cache)", () => {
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
  });

  const flush = () =>
    act(async () => {
      await Promise.resolve();
      await Promise.resolve();
    });

  it("shows a loading state first, then the data", async () => {
    await act(async () => {
      root.render(<Probe queryKey="k1" fetcher={() => Promise.resolve("v1")} />);
    });
    await flush();
    expect(container.textContent).toBe("v1");
  });

  it("renders cached data instantly on revisit and refreshes it in the background", async () => {
    const fetcher = vi.fn().mockResolvedValueOnce("old").mockResolvedValueOnce("new");
    await act(async () => {
      root.render(<Probe queryKey="k2" fetcher={fetcher} />);
    });
    await flush();
    act(() => root.render(<></>));

    let resolveSecond: (v: string) => void = () => {};
    fetcher.mockReset().mockImplementation(() => new Promise<string>((r) => (resolveSecond = r)));
    act(() => root.render(<Probe queryKey="k2" fetcher={fetcher} />));
    // Cached value is on screen before the refresh finishes.
    expect(container.textContent).toBe("old");
    expect(fetcher).toHaveBeenCalledTimes(1);

    await act(async () => resolveSecond("new"));
    expect(container.textContent).toBe("new");
  });

  it("shares one request between components asking for the same key", async () => {
    const fetcher = vi.fn().mockResolvedValue("same");
    await act(async () => {
      root.render(
        <>
          <Probe queryKey="k3" fetcher={fetcher} />
          <Probe queryKey="k3" fetcher={fetcher} />
        </>
      );
    });
    await flush();
    expect(fetcher).toHaveBeenCalledTimes(1);
    expect(container.textContent).toBe("samesame");
  });

  it("waits while the key is null", async () => {
    const fetcher = vi.fn().mockResolvedValue("x");
    await act(async () => {
      root.render(<Probe queryKey={null} fetcher={fetcher} />);
    });
    expect(fetcher).not.toHaveBeenCalled();
    expect(container.textContent).toBe("loading");
  });

  it("forgets everything on clearQueryCache (e.g. logout) so another account never sees old data", async () => {
    await act(async () => {
      root.render(<Probe queryKey="k4" fetcher={() => Promise.resolve("secret")} />);
    });
    await flush();
    act(() => root.render(<></>));
    clearQueryCache();

    const never = () => new Promise<string>(() => {});
    act(() => root.render(<Probe queryKey="k4" fetcher={never} />));
    expect(container.textContent).toBe("loading");
  });

  it("drops a response that arrives after the cache was cleared and refetches what is on screen", async () => {
    const resolvers: Array<(v: string) => void> = [];
    const fetcher = () => new Promise<string>((r) => resolvers.push(r));
    act(() => root.render(<Probe queryKey="k5" fetcher={fetcher} />));
    act(() => clearQueryCache());
    expect(resolvers).toHaveLength(2);

    await act(async () => resolvers[0]("previous-account-data"));
    expect(container.textContent).toBe("loading");

    await act(async () => resolvers[1]("fresh"));
    expect(container.textContent).toBe("fresh");
  });
});
