import { afterEach } from "vitest";
import { clearQueryCache } from "@/lib/api/query";

(globalThis as unknown as { IS_REACT_ACT_ENVIRONMENT?: boolean }).IS_REACT_ACT_ENVIRONMENT =
  true;

// Each test starts with an empty response cache, so mocked API data never leaks between tests.
afterEach(() => {
  clearQueryCache();
});
