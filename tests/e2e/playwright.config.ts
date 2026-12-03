import { defineConfig } from "@playwright/test";

const baseURL = process.env.E2E_BASE_URL ?? "http://localhost:3000";
const isRemote = !/localhost|127\.0\.0\.1/.test(baseURL);

export default defineConfig({
  testDir: "./tests",
  // The 2-round flow drives 4 browser contexts through ~40 steps; a cold Render API can take ~60 s to wake up.
  timeout: isRemote ? 300_000 : 120_000,
  expect: { timeout: isRemote ? 30_000 : 10_000 },
  workers: 1,
  retries: process.env.CI ? 1 : 0,
  reporter: [["list"], ["html", { open: "never" }]],
  use: {
    baseURL,
    locale: "vi-VN",
    trace: "retain-on-failure",
    screenshot: "only-on-failure",
    // Optional: reuse a Chromium that is already installed instead of `playwright install`.
    launchOptions: process.env.E2E_CHROMIUM_PATH ? { executablePath: process.env.E2E_CHROMIUM_PATH } : {},
  },
});
