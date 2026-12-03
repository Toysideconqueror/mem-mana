import { expect, test, type Browser, type BrowserContext, type Page } from "@playwright/test";

/**
 * Full 2-round recruitment flow across all 4 actors (Task 9, Step 1).
 *
 * Needs the seeded demo accounts (Database__AutoMigrate=true seeds them) and a frontend whose
 * NEXT_PUBLIC_API_URL points at the API. Every run creates its own campaign, slots and applicant,
 * so it can be re-run against the same database (including production) without clean-up.
 */

const DEMO_PASSWORD = process.env.E2E_DEMO_PASSWORD ?? "Password123!";
const ADMIN = "admin@clubpass.vn";
const MANAGER = "manager@clubpass.vn";
const INTERVIEWER = "interviewer@clubpass.vn";
// Seeded interviewer id (DbSeeder.DemoInterviewerId). Club managers assign interviewers by user id.
const INTERVIEWER_ID = process.env.E2E_INTERVIEWER_ID ?? "33333333-3333-3333-3333-333333333303";
const SECRET_NOTE = "Secret R1 note";

const runId = Date.now().toString(36);
const campaignTitle = `E2E Tuyển 2 vòng ${runId}`;
const applicantName = `Ứng viên E2E ${runId}`;
const applicantEmail = `e2e-${runId}@test.clubpass.vn`;

/** Unique, far-future slot times per run so repeated runs never overlap the interviewer's earlier slots. */
function slotTimes() {
  const base = new Date();
  base.setSeconds(0, 0);
  base.setDate(base.getDate() + 60);
  base.setHours(8, 0);
  const offsetMinutes = (Math.floor(Date.now() / 1000) % 200_000) * 30;
  const r1Start = new Date(base.getTime() + offsetMinutes * 60_000);
  const r1End = new Date(r1Start.getTime() + 30 * 60_000);
  const r2Start = new Date(r1Start.getTime() + 24 * 60 * 60_000);
  const r2End = new Date(r2Start.getTime() + 30 * 60_000);
  return { r1Start, r1End, r2Start, r2End };
}

/** Value for <input type="datetime-local"> in the browser's local time. */
function toLocalInput(date: Date): string {
  const pad = (n: number) => String(n).padStart(2, "0");
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
}

async function newActor(browser: Browser): Promise<{ context: BrowserContext; page: Page }> {
  const context = await browser.newContext();
  return { context, page: await context.newPage() };
}

async function login(page: Page, email: string) {
  await page.goto("/login");
  await page.locator("#email").fill(email);
  await page.locator("#password").fill(DEMO_PASSWORD);
  await page.getByRole("button", { name: "Đăng nhập", exact: true }).click();
  await expect(page).not.toHaveURL(/\/login$/);
}

test("4 actors complete a 2-round recruitment and private notes never reach the applicant", async ({ browser }) => {
  const times = slotTimes();

  const admin = await newActor(browser);
  const manager = await newActor(browser);
  const interviewer = await newActor(browser);
  const applicant = await newActor(browser);

  // Record every API response body the applicant receives, to prove the private note never leaks.
  const applicantResponses: string[] = [];
  applicant.page.on("response", async (response) => {
    if (response.url().includes("/api/")) {
      try {
        applicantResponses.push(await response.text());
      } catch {
        // Redirects / aborted requests have no body.
      }
    }
  });

  await test.step("1. Admin sees the club manager and interviewer roles", async () => {
    await login(admin.page, ADMIN);
    await admin.page.goto("/admin/users");
    const managerRow = admin.page.locator("tr", { hasText: MANAGER });
    await expect(managerRow).toContainText("Ban tuyển CLB");
    const interviewerRow = admin.page.locator("tr", { hasText: INTERVIEWER });
    await expect(interviewerRow).toContainText("Người đánh giá");
  });

  let campaignId = "";
  await test.step("2. Club manager creates and opens a 2-round campaign with one slot per round", async () => {
    await login(manager.page, MANAGER);
    await manager.page.goto("/admin/campaigns/create");
    await manager.page.locator("#title").fill(campaignTitle);
    await manager.page.locator("#description").fill("Đợt tuyển tạo tự động bởi bộ test E2E 2 vòng.");
    await manager.page.getByRole("button", { name: "Tạo đợt tuyển" }).click();
    await manager.page.waitForURL(/\/admin\/campaigns\/[0-9a-f-]{36}$/);
    campaignId = manager.page.url().split("/").pop()!;

    await manager.page.goto("/admin/campaigns");
    const card = manager.page.locator("article", { hasText: campaignTitle });
    await card.getByRole("button", { name: "Mở đợt" }).click();
    await expect(card.getByRole("button", { name: "Đóng đợt" })).toBeVisible();

    await manager.page.goto(`/admin/campaigns/${campaignId}/interview-slots`);
    for (const round of [1, 2] as const) {
      if (round === 2) {
        await manager.page.getByRole("button", { name: "Vòng 2", exact: true }).click();
        await expect(manager.page.getByRole("heading", { name: "Ca phỏng vấn Vòng 2" })).toBeVisible();
      }
      await manager.page.locator("#start").fill(toLocalInput(round === 1 ? times.r1Start : times.r2Start));
      await manager.page.locator("#end").fill(toLocalInput(round === 1 ? times.r1End : times.r2End));
      await manager.page.locator("#loc").fill(`Phòng E2E V${round}`);
      await manager.page.locator("#cap").fill("2");
      await manager.page.getByRole("button", { name: `+ Tạo ca Vòng ${round}` }).click();
      await expect(manager.page.getByRole("status")).toContainText(`Đã tạo ca phỏng vấn Vòng ${round}`);

      const slotCard = manager.page.locator("article", { hasText: `Phòng E2E V${round}` });
      await slotCard.getByPlaceholder("Nhập User ID của Interviewer...").fill(INTERVIEWER_ID);
      await slotCard.getByRole("button", { name: "Phân công" }).click();
      await expect(manager.page.getByRole("status")).toContainText("Đã phân công");
      await expect(slotCard).toContainText("Trần Minh");
    }
  });

  let applicationId = "";
  await test.step("3. Applicant registers, applies, is approved for round 1 and books a round 1 slot", async () => {
    await applicant.page.goto("/register");
    await applicant.page.locator("#fullName").fill(applicantName);
    await applicant.page.locator("#email").fill(applicantEmail);
    await applicant.page.locator("#password").fill("E2ePassword!123");
    await applicant.page.locator("#studentCode").fill("SE999999");
    await applicant.page.getByRole("button", { name: "Tạo tài khoản ứng viên" }).click();
    await expect(applicant.page).not.toHaveURL(/\/register$/);

    await applicant.page.goto(`/campaigns/${campaignId}/apply`);
    await applicant.page.locator("#motivation").fill("Em muốn tham gia CLB để học hỏi và đóng góp cho cộng đồng.");
    await applicant.page.getByRole("button", { name: "Gửi hồ sơ" }).click();
    await applicant.page.waitForURL(/\/my\/applications\/[0-9a-f-]{36}$/);
    applicationId = applicant.page.url().split("/").pop()!;

    await manager.page.goto(`/admin/campaigns/${campaignId}/applications`);
    const row = manager.page.locator("tr", { hasText: applicantEmail });
    await row.getByRole("button", { name: "Mời PV Vòng 1" }).click();
    await expect(row).toContainText("Đủ điều kiện PV Vòng 1");

    await applicant.page.goto(`/my/applications/${applicationId}/booking`);
    await expect(applicant.page.getByTestId("tab-round-2")).toBeDisabled();
    await applicant.page.locator("article", { hasText: "Phòng E2E V1" }).getByRole("button", { name: "Chọn ca này" }).click();
    await expect(applicant.page.getByRole("status")).toContainText("Đã đặt ca phỏng vấn thành công");
  });

  await test.step("4. Interviewer scores round 1 with a private note", async () => {
    await login(interviewer.page, INTERVIEWER);
    await scoreApplicant(interviewer.page, 1, SECRET_NOTE);
  });

  await test.step("5. The private note is nowhere in the applicant's page or API responses", async () => {
    applicantResponses.length = 0;
    await applicant.page.goto(`/my/applications/${applicationId}`);
    await expect(applicant.page.getByRole("heading", { name: campaignTitle })).toBeVisible();
    await expect(applicant.page.getByTestId("public-result-card")).toBeVisible();

    expect(await applicant.page.content()).not.toContain(SECRET_NOTE);
    expect(applicantResponses.length).toBeGreaterThan(0);
    for (const body of applicantResponses) {
      expect(body).not.toContain(SECRET_NOTE);
    }
  });

  await test.step("6. Round 1 passed, round 2 booked and scored, final accepted, funnel updated", async () => {
    await manager.page.goto(`/admin/campaigns/${campaignId}/results`);
    const row = manager.page.locator("tr", { hasText: applicantEmail });
    await row.getByRole("button", { name: "Đạt V1 (Mở V2)" }).click();
    await expect(row).toContainText("Đạt Vòng 1");

    await applicant.page.goto(`/my/applications/${applicationId}/booking`);
    await expect(applicant.page.getByTestId("tab-round-2")).toBeEnabled();
    await applicant.page.getByTestId("tab-round-2").click();
    await applicant.page.locator("article", { hasText: "Phòng E2E V2" }).getByRole("button", { name: "Chọn ca này" }).click();
    await expect(applicant.page.getByRole("status")).toContainText("Đã đặt ca phỏng vấn thành công");

    await scoreApplicant(interviewer.page, 2, "Chuyên môn vững, đề xuất nhận.");

    await manager.page.goto(`/admin/campaigns/${campaignId}/results`);
    const finalRow = manager.page.locator("tr", { hasText: applicantEmail });
    await finalRow.getByRole("button", { name: "Trúng tuyển" }).click();
    await expect(finalRow.getByRole("button", { name: "Trúng tuyển" })).toHaveCount(0);
    await expect(finalRow).toContainText("Trúng tuyển");

    const acceptedFunnel = manager.page.locator(".cp-funnel-row", { hasText: "Trúng tuyển chính thức" });
    const accepted = Number(await acceptedFunnel.locator("strong").innerText());
    expect(accepted).toBeGreaterThanOrEqual(1);

    applicantResponses.length = 0;
    await applicant.page.goto(`/my/applications/${applicationId}`);
    await expect(applicant.page.getByTestId("public-result-card")).toContainText("Trúng tuyển");
    for (const body of applicantResponses) {
      expect(body).not.toContain(SECRET_NOTE);
    }
  });

  for (const actor of [admin, manager, interviewer, applicant]) {
    await actor.context.close();
  }
});

/** Interviewer opens the round's slot of this campaign and saves an evaluation for the E2E applicant. */
async function scoreApplicant(page: Page, round: 1 | 2, note: string) {
  await page.goto("/admin/interviews");
  const slotCard = page.locator("article", { hasText: campaignTitle }).filter({ hasText: `Phòng E2E V${round}` });
  await slotCard.getByRole("link", { name: /Mở phòng chấm/ }).click();
  await page.waitForURL(/\/admin\/interviews\/[0-9a-f-]{36}$/);

  const form = page.locator("form", { hasText: `Phiếu đánh giá: ${applicantName}` });
  await expect(form).toContainText("Nhận xét nội bộ — ẩn với ứng viên");
  await form.locator('input[name="communicationScore"]').fill("8");
  await form.locator('input[name="technicalScore"]').fill("9");
  await form.locator('input[name="cultureFitScore"]').fill("8.5");
  await form.locator('select[name="recommendation"]').selectOption("Pass");
  await form.locator('textarea[name="internalNotes"]').fill(note);
  await form.getByRole("button", { name: "Lưu đánh giá" }).click();
  await expect(page.locator("form", { hasText: `Phiếu đánh giá: ${applicantName}` }).getByRole("status")).toBeVisible();
}
