import { test, before, after } from "node:test";
import assert from "node:assert/strict";
import { createRequire } from "node:module";
import { readFile } from "node:fs/promises";

const { chromium } = createRequire(import.meta.url)("playwright");
const TYPES = { html: "text/html", css: "text/css", js: "text/javascript", woff2: "font/woff2" };
const PANEL = { x: 228, y: 0, width: 1452, height: 898 };
let browser;
before(async () => { browser = await chromium.launch(); });
after(() => browser.close());

async function open(mode, { doc = null, now = new Date(2027, 0, 2, 13, 0), panel = PANEL, viewport = { width: 1680, height: 945 }, dpr = 1 } = {}) {
  const page = await browser.newPage({ viewport, deviceScaleFactor: dpr });
  await page.clock.install({ time: now });
  await page.route("**/*", async route => {
    const name = new URL(route.request().url()).pathname.slice(1) || "index.html";
    await route.fulfill({
      body: await readFile(new URL(`../../src/ui/${name}`, import.meta.url)),
      contentType: TYPES[name.split(".").pop()],
    });
  });
  await page.addInitScript(() => {
    const listeners = [];
    window.sent = [];
    window.chrome = { webview: {
      postMessage: m => window.sent.push(structuredClone(m)),
      addEventListener: (_, f) => listeners.push(f),
    } };
    window.receive = data => listeners.forEach(f => f({ data }));
  });
  await page.goto("https://planner.local/index.html");
  await page.waitForFunction(() => sent.some(m => m.type === "ready"));
  await send(page, { type: "init", mode, doc, theme: "dark", panel });
  return page;
}
const send = (page, m) => page.evaluate(d => receive(d), m);
const saved = page => page.evaluate(() => sent.filter(m => m.type === "save").at(-1)?.doc.days);
const count = (page, type) => page.evaluate(t => sent.filter(m => m.type === t).length, type);
const cell = (page, key) => page.locator(`.cell[data-key="${key}"]`);
const clickCell = (page, key) => cell(page, key).locator(".num").click();
const texts = async (page, key) => (await saved(page))?.[key]?.map(t => t.text);
const docOf = (key, n, text = i => `할 일 ${i}`) =>
  ({ version: 1, days: { [key]: Array.from({ length: n }, (_, i) => ({ id: `t${i}`, text: text(i), done: false })) } });
const activeKey = page => page.evaluate(() => document.activeElement.closest(".cell")?.dataset.key);

test("이번 달의 모든 날짜가 달력 한 화면에 보인다", async () => {
  const page = await open("wallpaper");
  assert.equal(await page.locator("h1").textContent(), "2027년 1월");
  assert.equal(await page.locator(".cell:not(.out)").count(), 31);
  assert.equal(await page.locator(".cell.today").getAttribute("data-key"), "2027-01-02");
  const box = await page.locator("#grid").boundingBox();
  assert.ok(box.x >= PANEL.x && box.y + box.height <= PANEL.height, JSON.stringify(box));
});

test("Enter로 다섯 개까지 이어서 적고 여섯째는 안 만들어진다", async () => {
  const page = await open("edit");
  await clickCell(page, "2027-01-05");
  for (const t of ["가", "나", "다", "라", "마"]) {
    await page.keyboard.insertText(t);
    await page.keyboard.press("Enter");
  }
  assert.deepEqual(await texts(page, "2027-01-05"), ["가", "나", "다", "라", "마"]);
  await clickCell(page, "2027-01-05");
  await page.keyboard.insertText("바");
  assert.equal(await cell(page, "2027-01-05").locator(".todo").count(), 5);
});

test("6주짜리 달에도, 작은 화면에서도 다섯 개가 칸 안에 다 보인다", async () => {
  for (const [w, h] of [[1680, 945], [1536, 864], [1280, 720]]) {
    const page = await open("wallpaper", {
      doc: docOf("2027-01-13", 5), viewport: { width: w, height: h },
      panel: { x: 228, y: 0, width: w - 228, height: h - 48 },
    });
    const box = await cell(page, "2027-01-13").boundingBox();
    const last = await cell(page, "2027-01-13").locator(".todo").last().boundingBox();
    assert.ok(last.y + last.height <= box.y + box.height, `${w}x${h}`);
    assert.ok(last.height >= 11, `${w}x${h}: ${last.height}`);
    await page.close();
  }
});

test("아주 긴 글도 달력 모양을 바꾸지 않는다", async () => {
  const [plain, long] = [await open("wallpaper"), await open("wallpaper", { doc: docOf("2027-01-13", 5, () => "가".repeat(500)) })];
  const boxes = p => p.locator(".cell").evaluateAll(cs => cs.map(c => JSON.stringify(c.getBoundingClientRect())));
  assert.deepEqual(await boxes(long), await boxes(plain));
});

test("배경 화면과 편집 화면의 할 일 위치가 같다", async () => {
  const doc = docOf("2027-01-13", 3);
  const [wall, edit] = [await open("wallpaper", { doc }), await open("edit", { doc })];
  const boxes = p => p.locator(".cell, .todo, .check, .text, h1").evaluateAll(es => es.map(e => JSON.stringify(e.getBoundingClientRect())));
  assert.deepEqual(await boxes(edit), await boxes(wall));
});

test("한글 조합 중 Enter와 Esc는 조합에만 쓰인다", async () => {
  const page = await open("edit");
  await clickCell(page, "2027-01-05");
  await page.keyboard.insertText("과제");
  const key = (k, isComposing) => page.evaluate(([key, isComposing]) =>
    document.activeElement.dispatchEvent(new KeyboardEvent("keydown", { key, isComposing, bubbles: true })), [k, isComposing]);
  await key("Enter", true);
  assert.equal(await page.locator(".todo").count(), 1);
  await key("Escape", true);
  assert.equal(await count(page, "endEdit"), 0);
  await page.keyboard.press("Enter");
  assert.equal(await page.locator(".todo").count(), 2);
  await page.keyboard.press("Escape");
  assert.equal(await count(page, "endEdit"), 1);
  assert.deepEqual(await texts(page, "2027-01-05"), ["과제"]);
});

test("빈 할 일은 커서가 떠나면 사라지고 저장되지 않는다", async () => {
  const page = await open("edit");
  await clickCell(page, "2027-01-05");
  await clickCell(page, "2027-01-06");
  assert.equal(await cell(page, "2027-01-05").locator(".todo").count(), 0);
  assert.equal(await activeKey(page), "2027-01-06");
  await send(page, { type: "ended" });
  assert.equal(await page.locator(".todo").count(), 0);
});

test("완료 표시와 삭제", async () => {
  const page = await open("edit", { doc: docOf("2027-01-13", 3) });
  const items = cell(page, "2027-01-13").locator(".todo");
  await items.nth(0).locator(".check").click();
  assert.equal((await saved(page))["2027-01-13"][0].done, true);
  await items.nth(1).hover();
  await items.nth(1).locator(".del").click();
  assert.deepEqual(await texts(page, "2027-01-13"), ["할 일 0", "할 일 2"]);
  await items.nth(1).locator(".text").fill("");
  await page.keyboard.press("Backspace");
  assert.deepEqual(await texts(page, "2027-01-13"), ["할 일 0"]);
  assert.equal(await activeKey(page), "2027-01-13");
});

test("더블클릭한 자리에 커서가 들어간다 (배율 150%)", async () => {
  const dpr = 1.5;
  const page = await open("edit", { doc: docOf("2027-01-13", 2), dpr,
    panel: { x: 342, y: 0, width: 2178, height: 1347 } });
  const at = async loc => { const b = await loc.boundingBox(); return { type: "beginEdit", x: (b.x + b.width / 2) * dpr, y: (b.y + b.height / 2) * dpr }; };
  await send(page, await at(page.locator(".todo .text").nth(1)));
  assert.equal(await page.evaluate(() => document.activeElement.value), "할 일 1");
  await send(page, await at(cell(page, "2027-01-20")));
  assert.equal(await activeKey(page), "2027-01-20");
  await send(page, { type: "beginEdit", x: null, y: null });
});

test("자정이 지나면 오늘과 달이 바뀌고, 입력 중이면 입력이 끝난 뒤 바뀐다", async () => {
  const now = new Date(2027, 0, 31, 23, 59, 50);
  const wall = await open("wallpaper", { now });
  await wall.clock.runFor(20_000);
  assert.equal(await wall.locator("h1").textContent(), "2027년 2월");
  assert.equal(await wall.locator(".cell.today").getAttribute("data-key"), "2027-02-01");

  const edit = await open("edit", { now });
  await clickCell(edit, "2027-01-31");
  await edit.keyboard.insertText("마감");
  await edit.clock.runFor(20_000);
  assert.equal(await edit.evaluate(() => document.activeElement.value), "마감");
  await send(edit, { type: "ended" });
  assert.equal(await edit.locator("h1").textContent(), "2027년 2월");
  assert.deepEqual(await texts(edit, "2027-01-31"), ["마감"]);
});

test("다른 달에 적고 편집을 끝내면 이번 달로 돌아온다", async () => {
  const page = await open("edit");
  await page.click("#next");
  assert.equal(await page.locator("h1").textContent(), "2027년 2월");
  await clickCell(page, "2027-02-14");
  await page.keyboard.insertText("개강 준비");
  await page.click("#prev");
  await page.click("#prev");
  assert.equal(await page.locator("h1").textContent(), "2026년 12월");
  await page.click("#today");
  assert.equal(await page.locator("h1").textContent(), "2027년 1월");
  await page.click("#next");
  await send(page, { type: "ended" });
  assert.equal(await page.locator("h1").textContent(), "2027년 1월");
  assert.deepEqual(await texts(page, "2027-02-14"), ["개강 준비"]);
});

test("편집 중 화면 크기나 테마가 바뀌어도 입력하던 글이 남는다", async () => {
  const page = await open("edit");
  await clickCell(page, "2027-01-05");
  await page.keyboard.insertText("쓰는 중");
  await send(page, { type: "layout", panel: { ...PANEL, x: 304, width: 1376 } });
  await send(page, { type: "theme", theme: "light" });
  assert.equal(await page.evaluate(() => document.activeElement.value), "쓰는 중");
  assert.ok((await page.locator("#grid").boundingBox()).x >= 304);
});

test("배경 화면은 받은 내용을 그리고, 눌러도 고쳐지지 않는다", async () => {
  const page = await open("wallpaper");
  await send(page, { type: "state", doc: docOf("2027-01-13", 1) });
  assert.equal(await page.locator(".todo .text").inputValue(), "할 일 0");
  for (const target of [cell(page, "2027-01-05"), page.locator(".check"), page.locator(".text")]) {
    const box = await target.boundingBox();
    await page.mouse.click(box.x + box.width / 2, box.y + box.height / 2);
  }
  await page.keyboard.type("x");
  assert.equal(await count(page, "save"), 0);
  assert.equal(await page.locator(".todo").count(), 1);
});

test("할 일에 적은 HTML은 글자로만 보인다", async () => {
  const page = await open("wallpaper", { doc: docOf("2027-01-13", 1, () => `"><img src=x onerror=alert(1)>`) });
  assert.equal(await page.locator("img").count(), 0);
});
