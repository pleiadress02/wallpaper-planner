import { test } from "node:test";
import assert from "node:assert/strict";
import { clean, dateKey, insertTodo, monthGrid, removeTodo, setText, todos, toggle } from "../../src/ui/model.js";

const empty = { version: 1, days: {} };
const KEY = "2027-01-02";
const fill = n => {
  let doc = empty;
  for (let i = 0; i < n; i++) doc = insertTodo(doc, KEY, { id: `t${i}`, text: `할 일 ${i}`, done: false }, i);
  return doc;
};

test("dateKey는 현지 날짜를 쓴다", () => {
  assert.equal(dateKey(new Date(2027, 0, 1, 0, 5)), "2027-01-01");
  assert.equal(dateKey(new Date(2027, 11, 31, 23, 59)), "2027-12-31");
});

test("monthGrid는 일요일부터 그 달의 모든 날짜를 담는다", () => {
  const january = monthGrid(2027, 0);
  assert.equal(january.length, 42);
  assert.equal(january[0], "2026-12-27");
  assert.equal(january[5], "2027-01-01");
  assert.equal(january[35], "2027-01-31");
  assert.equal(monthGrid(2026, 1).length, 28);           // 일요일에 시작하는 28일짜리 2월
  for (let m = 0; m < 24; m++) {
    const grid = monthGrid(2027, m);
    const days = new Date(2027, m + 1, 0).getDate();
    const prefix = dateKey(new Date(2027, m, 1)).slice(0, 8);
    assert.equal(grid.length % 7, 0);
    assert.equal(grid.filter(k => k.startsWith(prefix)).length, days);
    assert.equal(new Set(grid).size, grid.length);
  }
});

test("하루에 5개까지만 들어간다", () => {
  const full = fill(5);
  assert.equal(todos(full, KEY).length, 5);
  assert.equal(insertTodo(full, KEY, { id: "x", text: "여섯째", done: false }, 5), full);
});

test("고치기, 완료, 삭제는 원본을 바꾸지 않는다", () => {
  const doc = fill(2);
  const before = JSON.stringify(doc);
  assert.equal(todos(setText(doc, KEY, "t1", "바꿈"), KEY)[1].text, "바꿈");
  assert.equal(todos(toggle(doc, KEY, "t0"), KEY)[0].done, true);
  assert.deepEqual(todos(removeTodo(doc, KEY, "t0"), KEY).map(t => t.id), ["t1"]);
  assert.equal(JSON.stringify(doc), before);
});

test("clean은 빈 할 일과 빈 날짜를 뺀다", () => {
  let doc = insertTodo(fill(1), KEY, { id: "b", text: "  ", done: false }, 1);
  doc = insertTodo(doc, "2027-01-03", { id: "c", text: "", done: false }, 0);
  assert.deepEqual(clean(doc), fill(1));
});
