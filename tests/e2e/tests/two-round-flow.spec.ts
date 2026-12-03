import { expect, test, type Browser, type Page } from "@playwright/test";
import fs from "node:fs";
import path from "node:path";

/**
 * Full 2-round recruitment flow across all 4 actors (System Admin, Club Manager, Recruiter, Interviewer) plus
 * 2 applicants, driven only through the UI.
 *
 * Needs the API in Development (POST /api/dev/login, demo club "CLB Truyền thông" from Seed:DemoData, emails
 * written as files to Email:DevOutputDirectory) and a web build with NEXT_PUBLIC_ENABLE_DEV_LOGIN=true.
 * E2E_EMAIL_DIR must point at the same folder as the API's Email__DevOutputDirectory, because the applicant's
 * status link only exists in their email. Every run creates its own campaign and uses fresh emails, names
 * and student ids, so it can be re-run against the same database.
 */

const ADMIN = process.env.E2E_ADMIN_EMAIL ?? "admin.clubpass@gmail.com";
const EMAIL_DIR = process.env.E2E_EMAIL_DIR ?? path.resolve(__dirname, "../../../backend/src/ClubRecruitment.API/dev-emails");
const CLUB = "CLB Truyền thông";

const run = Date.now().toString(36);
const MANAGER = `manager.${run}@gmail.com`;
const RECRUITER = `recruiter.${run}@gmail.com`;
const INTERVIEWER = `interviewer.${run}@gmail.com`;
const CAMPAIGN = `Tuyển thử E2E ${run}`;
const CRITERION = `Giao tiếp ${run}`;
const applicantName = (i: number) => `Ứng Viên ${i} ${run}`;

/** yyyy-mm-dd of a moment in Vietnam time (the UI reads datetime-local inputs as +07:00). */
const vnDate = (ms: number) => new Date(ms + 7 * 3_600_000).toISOString().slice(0, 10);

async function actor(browser: Browser): Promise<Page> {
  const context = await browser.newContext({ viewport: { width: 1280, height: 900 } });
  const page = await context.newPage();
  page.on("dialog", (dialog) => void dialog.accept());
  return page;
}

async function login(page: Page, email: string) {
  await page.goto("/login");
  await page.fill("#dev-email", email);
  await page.click('button:has-text("Đăng nhập thử")');
  await page.waitForURL(/\/staff/);
}

/** The status link is only sent by email (#1 on submit); read it from the dev email files. */
async function statusLink(email: string): Promise<string> {
  let link: string | null = null;
  await expect
    .poll(() => {
      for (const file of fs.existsSync(EMAIL_DIR) ? fs.readdirSync(EMAIL_DIR) : []) {
        const body = fs.readFileSync(path.join(EMAIL_DIR, file), "utf8");
        const match = body.includes(email) ? body.match(/\/status#t=([A-Za-z0-9_-]+)/) : null;
        if (match) link = `/status#t=${match[1]}`;
      }
      return link;
    }, { message: `status email for ${email} in ${EMAIL_DIR}` })
    .not.toBeNull();
  return link!;
}

async function apply(page: Page, campaignId: string, i: number, withValidationError: boolean): Promise<string> {
  const email = `ung.vien${i}.${run}@gmail.com`;
  await page.goto(`/campaigns/${campaignId}`);
  await page.fill("#fullName", applicantName(i));
  await page.fill("#studentId", `SE${run.slice(-6).toUpperCase()}${i}`);
  await page.fill("#major", "Kỹ thuật phần mềm");
  await page.fill("#semester", "Kì 3");
  await page.fill("#email", email);
  await page.fill("#phoneNumber", "0912345678");
  await page.check("input[type=checkbox]");
  if (withValidationError) {
    await page.fill("#facebookUrl", "https://example.com/x");
    await page.click("text=Nộp hồ sơ");
    await expect(page.locator(".cp-alert-danger")).toBeVisible();
  }
  await page.fill("#facebookUrl", `https://facebook.com/ung.vien${i}`);
  await page.click("text=Nộp hồ sơ");
  await expect(page.getByText("Đã nhận hồ sơ")).toBeVisible();
  return email;
}

test("4 actors run a 2-round campaign from application to final result", async ({ browser }) => {
  // 1. System Admin grants a Club Manager.
  const admin = await actor(browser);
  await login(admin, ADMIN);
  await admin.click("text=Quản trị hệ thống");
  await admin.click(`a[aria-label="Quản lý ${CLUB}"]`);
  await admin.click('.cp-tab:has-text("Nhân sự & phân quyền")');
  await admin.fill('input[aria-label="Gmail nhân sự"]', MANAGER);
  await admin.selectOption('select[aria-label="Vai trò"]', "CLUB_MANAGER");
  await admin.click('button:has-text("Cấp quyền")');
  await expect(admin.locator(`td:has-text("${MANAGER}")`)).toBeVisible();

  // 2. Club Manager grants a Recruiter and an Interviewer.
  const manager = await actor(browser);
  await login(manager, MANAGER);
  await manager.click(`.cp-sidebar >> text=${CLUB}`);
  await manager.click("text=Nhân sự & phân quyền");
  for (const [email, role] of [
    [RECRUITER, "RECRUITER"],
    [INTERVIEWER, "INTERVIEWER"],
  ]) {
    await manager.fill('input[aria-label="Gmail nhân sự"]', email);
    await manager.selectOption('select[aria-label="Vai trò"]', role);
    await manager.click("text=Cấp quyền >> nth=0");
    await expect(manager.locator(`td:has-text("${email}")`)).toBeVisible();
  }
  const clubUrl = manager.url();

  // 3. Manager creates a campaign (open since yesterday, closes in 3 days) and makes it public.
  await manager.click('.cp-tab:has-text("Đợt tuyển")');
  await manager.click("text=+ Tạo đợt tuyển");
  await manager.fill("#title", CAMPAIGN);
  await manager.fill("#description", "Đợt tuyển tạo bởi kiểm thử E2E.");
  await manager.fill("#openAt", `${vnDate(Date.now() - 86_400_000)}T08:00`);
  await manager.fill("#closeAt", `${vnDate(Date.now() + 3 * 86_400_000)}T23:00`);
  await manager.click('button:has-text("Tạo nháp")');
  await manager.click(`text=${CAMPAIGN}`);
  await expect(manager.getByText("Thống kê toàn phễu")).toBeVisible();
  await manager.click('button:has-text("Công khai")');
  await expect(manager.getByText("Đã công khai đợt tuyển.")).toBeVisible();
  const campaignUrl = manager.url();
  const campaignId = new URL(campaignUrl).pathname.split("/").pop()!;

  // 4. Two applicants apply on the public page (one first hits a field error) and open their status link.
  const p1 = await actor(browser);
  const p2 = await actor(browser);
  const email1 = await apply(p1, campaignId, 1, true);
  const email2 = await apply(p2, campaignId, 2, false);
  await p1.goto(await statusLink(email1));
  await expect(p1.getByText("Đã nộp, chờ xét hồ sơ").first()).toBeVisible();
  await p2.goto(await statusLink(email2));

  // 5. Manager screens round 1 (PASS / FAIL), sets the booking deadline and publishes.
  await manager.goto(campaignUrl);
  await manager.click("text=Vòng 1: xét hồ sơ");
  for (const [name, decision] of [
    [applicantName(1), "PASS"],
    [applicantName(2), "FAIL"],
  ]) {
    const card = manager.locator(".cp-card", { has: manager.locator(`strong:text-is("${name}")`) }).last();
    await card.locator("select").selectOption(decision);
    await card.locator('button:has-text("Lưu")').click();
    await expect(card.locator("select")).toHaveValue(decision);
    await manager.waitForTimeout(500);
  }
  await manager.fill("#deadline", `${vnDate(Date.now() + 5 * 86_400_000)}T23:00`);
  await manager.click("text=Công bố vòng 1");
  await expect(manager.getByText("Đã công bố").first()).toBeVisible();

  // 6. Slot (capacity 1), interviewer assignment, one evaluation criterion.
  await manager.click("text=Ca phỏng vấn");
  await manager.fill("#slot-start", `${vnDate(Date.now() + 86_400_000)}T09:00`);
  await manager.fill("#slot-capacity", "1");
  await manager.fill("#slot-place", "Phòng A101");
  await manager.click('button:has-text("Tạo ca")');
  const created = manager.locator(".cp-alert-ok", { hasText: "Đã tạo ca" });
  await expect(created).toBeVisible();
  const range = (await created.textContent())!.replace("Đã tạo ca ", "").replace(/\.$/, "").trim();
  const slot = manager.locator(".cp-card", { has: manager.locator(`strong:text-is("${range}")`) }).last();
  await slot.locator("select").selectOption({ label: INTERVIEWER });
  await slot.locator('button:has-text("Phân công")').click();
  await expect(slot.locator(`.cp-badge:has-text("${INTERVIEWER}")`)).toBeVisible();
  await manager.click("text=Tiêu chí & quyền xem phiếu");
  await manager.fill('input[aria-label="Tên tiêu chí"]', CRITERION);
  await manager.click("text=Thêm tiêu chí");
  await expect(manager.locator(`strong:text-is("${CRITERION}")`)).toBeVisible();

  // 7. The failed applicant sees the round-1 result; the invited one books the slot.
  await p2.reload();
  await expect(p2.getByText("Chưa qua vòng hồ sơ").first()).toBeVisible();
  await p1.reload();
  await expect(p1.getByText("Chọn ca phỏng vấn").first()).toBeVisible();
  await p1.check("input[type=radio]:not([disabled]) >> nth=0");
  await p1.click("text=Đặt ca đã chọn");
  await expect(p1.getByText("Lịch phỏng vấn của bạn")).toBeVisible();

  // 8. Interviewer finds the applicant through their schedule and submits an evaluation.
  const interviewer = await actor(browser);
  await login(interviewer, INTERVIEWER);
  await interviewer.click("text=Lịch phỏng vấn của tôi");
  await interviewer.click("text=Ứng viên của ca");
  await interviewer.click(`text=${applicantName(1)}`);
  await expect(interviewer.getByText("Phiếu đánh giá phỏng vấn")).toBeVisible();
  await interviewer.fill("input[type=number] >> nth=0", "4");
  await interviewer.fill('textarea[aria-label="Nhận xét chung"]', "Giao tiếp tốt, tự tin.");
  await interviewer.click("text=Gửi phiếu");
  // Once submitted the editor closes and the evaluation shows as sent (read-only).
  await expect(interviewer.locator('.cp-badge-ok:has-text("Đã gửi")')).toBeVisible();

  // 9. A Recruiter without a read grant cannot see the round-2 summary.
  const recruiter = await actor(browser);
  await login(recruiter, RECRUITER);
  await recruiter.goto(campaignUrl);
  await recruiter.click("text=Vòng 2: kết quả");
  await expect(recruiter.getByText("chưa được Quản lý CLB cấp quyền")).toBeVisible();

  // 10. Manager decides round 2 and publishes; stats and the applicant's final status follow.
  await manager.click("text=Vòng 2: kết quả");
  await expect(manager.getByText("1 đã gửi")).toBeVisible();
  const decision = manager.locator(`select[aria-label="Kết quả vòng 2 của ${applicantName(1)}"]`);
  await decision.selectOption("PASS");
  await expect(decision).toHaveValue("PASS");
  await manager.waitForTimeout(500);
  await manager.click("text=Công bố vòng 2");
  await expect(manager.getByText("Đã công bố 1 kết quả")).toBeVisible();
  await manager.click("text=Tổng quan & thống kê");
  await expect(manager.getByText("Tỷ lệ trúng tuyển")).toBeVisible();

  await p1.reload();
  await expect(p1.getByText("Chúc mừng").first()).toBeVisible();

  await manager.goto(clubUrl);
  await manager.click("text=Nhật ký email");
  await expect(manager.getByText("#5 Kết quả cuối").first()).toBeVisible();
});
