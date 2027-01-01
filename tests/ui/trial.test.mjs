import { test, before, after } from "node:test";
import assert from "node:assert/strict";
import { createRequire } from "node:module";
import { fileURLToPath } from "node:url";

const { chromium } = createRequire(import.meta.url)("playwright");
const file = "file://" + fileURLToPath(new URL("../../src/ui/trial.html", import.meta.url));
const panel = { x: 110, y: 0, width: 1810, height: 1040 };
let browser;
before(async () => { browser = await chromium.launch(); });
after(() => browser.close());

async function open(mode) {
  const page = await browser.newPage({ viewport: { width: 1920, height: 1080 } });
  await page.addInitScript(() => {
    const listeners = [];
    window.sent = [];
    window.chrome = { webview: {
      postMessage: m => window.sent.push(m),
      addEventListener: (_, f) => listeners.push(f),
    } };
    window.receive = data => listeners.forEach(f => f({ data }));
  });
  await page.goto(file);
  await page.evaluate(m => receive(m), { type: "init", mode, panel });
  return page;
}
const sent = (page, type) => page.evaluate(t => sent.filter(m => m.type === t), type);

test("편집 화면에서 적은 글이 배경 화면의 같은 자리에 나온다", async () => {
  const [edit, wall] = [await open("edit"), await open("wallpaper")];
  await edit.evaluate(() => receive({ type: "beginEdit", x: null, y: null }));
  await edit.keyboard.insertText("과제 초안");
  const last = (await sent(edit, "save")).at(-1);
  await wall.evaluate(doc => receive({ type: "state", doc }), last.doc);
  assert.equal(await wall.inputValue("#memo"), "과제 초안");
  assert.deepEqual(await wall.locator("#memo").boundingBox(), await edit.locator("#memo").boundingBox());
});

test("한글 조합 중 Esc는 편집을 끝내지 않고 일반 Esc는 끝낸다", async () => {
  const page = await open("edit");
  await page.evaluate(() => dispatchEvent(new KeyboardEvent("keydown", { key: "Escape", isComposing: true })));
  assert.equal((await sent(page, "endEdit")).length, 0);
  await page.keyboard.press("Escape");
  assert.equal((await sent(page, "endEdit")).length, 1);
});

test("배경 화면에서는 글이 고쳐지지 않는다", async () => {
  const page = await open("wallpaper");
  await page.click("#memo");
  await page.keyboard.type("x");
  assert.equal(await page.inputValue("#memo"), "");
});
