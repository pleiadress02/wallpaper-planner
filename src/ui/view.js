import { clean, dateKey, emptyDoc, insertTodo, monthGrid, removeTodo, setText, todos, toggle, MAX_TODOS } from "./model.js";

const host = window.chrome.webview;
const $ = selector => document.querySelector(selector);
const [panel, title, grid] = [$("#panel"), $("h1"), $("#grid")];

let doc = emptyDoc();
let editing = false;
let today = dateKey(new Date());
let shown = monthOf(today);

function monthOf(key) {
  const [year, month] = key.split("-").map(Number);
  return { year, month: month - 1 };
}

// ---------- 그리기 ----------

function element(tag, className, parent) {
  const e = document.createElement(tag);
  e.className = className;
  parent?.append(e);
  return e;
}

function todoElement(key, todo) {
  const item = element("div", "todo", null);
  item.dataset.id = todo.id;
  item.classList.toggle("done", todo.done);

  const check = element("button", "check", item);
  check.setAttribute("role", "checkbox");
  check.setAttribute("aria-checked", todo.done);
  check.setAttribute("aria-label", "완료");
  check.tabIndex = -1;

  const text = element("input", "text", item);
  text.value = todo.text;
  text.spellcheck = false;
  text.readOnly = !editing;
  text.setAttribute("aria-label", `${key} 할 일`);

  const del = element("button", "del", item);
  del.innerHTML = '<svg viewBox="0 0 16 16"><path d="m5 5 6 6m0-6-6 6"/></svg>';
  del.setAttribute("aria-label", "삭제");
  del.tabIndex = -1;
  return item;
}

function renderDay(cell) {
  const key = cell.dataset.key;
  cell.querySelector(".todos").replaceChildren(...todos(doc, key).map(t => todoElement(key, t)));
}

function render() {
  const { year, month } = shown;
  title.textContent = `${year}년 ${month + 1}월`;
  grid.replaceChildren(...monthGrid(year, month).map((key, i) => {
    const cell = element("div", "cell", null);
    cell.dataset.key = key;
    cell.classList.toggle("out", monthOf(key).month !== month);
    cell.classList.toggle("weekend", i % 7 === 0 || i % 7 === 6);
    cell.classList.toggle("today", key === today);
    element("div", "num", cell).textContent = Number(key.slice(8));
    element("div", "todos", cell);
    renderDay(cell);
    return cell;
  }));
}

const layout = bounds => {
  const scale = window.devicePixelRatio;
  for (const [side, value] of [["left", bounds.x], ["top", bounds.y], ["width", bounds.width], ["height", bounds.height]])
    panel.style[side] = `${value / scale}px`;
};

// ---------- 고치기 ----------

const cellOf = node => node.closest(".cell");
const itemOf = node => node.closest(".todo");
const save = () => host.postMessage({ type: "save", doc: clean(doc) });
const newId = () => Date.now().toString(36) + Math.random().toString(36).slice(2, 8);

function focusItem(item) {
  const text = item?.querySelector(".text");
  text?.focus();
  text?.setSelectionRange(text.value.length, text.value.length);
}

/** 빈 할 일을 만들고 커서를 넣는다. 다섯 개가 찼으면 아무것도 안 한다. */
function startTodo(cell, index) {
  const key = cell.dataset.key;
  if (todos(doc, key).length >= MAX_TODOS) return false;
  const todo = { id: newId(), text: "", done: false };
  doc = insertTodo(doc, key, todo, index);
  const item = todoElement(key, todo);
  const list = cell.querySelector(".todos");
  list.insertBefore(item, list.children[index] ?? null);
  focusItem(item);
  return true;
}

function remove(item) {
  // 지우는 동안 focusout이 또 불려도 두 번 지우지 않게 문서에서 먼저 뺀다.
  doc = removeTodo(doc, cellOf(item).dataset.key, item.dataset.id);
  item.remove();
  save();
}

grid.addEventListener("click", ({ target }) => {
  const cell = cellOf(target);
  if (!editing || !cell) return;
  const item = itemOf(target);
  if (target.closest(".check")) {
    doc = toggle(doc, cell.dataset.key, item.dataset.id);
    const done = item.classList.toggle("done");
    target.closest(".check").setAttribute("aria-checked", done);
    save();
  } else if (target.closest(".del")) {
    remove(item);
  } else if (!item) {
    startTodo(cell, todos(doc, cell.dataset.key).length);
  }
});

grid.addEventListener("input", ({ target }) => {
  doc = setText(doc, cellOf(target).dataset.key, itemOf(target).dataset.id, target.value);
  save();
});

grid.addEventListener("keydown", event => {
  const { target, key } = event;
  const item = itemOf(target);
  if (event.isComposing || !item || !target.matches(".text")) return;
  const items = [...item.parentElement.children];
  const index = items.indexOf(item);

  if (key === "Enter") {
    if (!target.value.trim() || !startTodo(cellOf(item), index + 1)) target.blur();
  } else if (key === "Backspace" && !target.value) {
    event.preventDefault();
    const neighbor = items[index - 1] ?? items[index + 1];
    remove(item);
    focusItem(neighbor);
  } else if (key === "ArrowUp" || key === "ArrowDown") {
    event.preventDefault();
    focusItem(items[index + (key === "ArrowUp" ? -1 : 1)]);
  }
});

grid.addEventListener("focusout", ({ target }) => {
  const item = itemOf(target);
  if (!item?.isConnected || !target.matches(".text")) return;
  target.scrollLeft = 0;
  const todo = todos(doc, cellOf(item).dataset.key).find(t => t.id === item.dataset.id);
  if (todo && !todo.text.trim()) remove(item);
});

addEventListener("keydown", event => {
  if (event.key === "Escape" && !event.isComposing && editing) host.postMessage({ type: "endEdit" });
});

// ---------- 달과 날짜 ----------

function show(year, month) {
  document.activeElement?.blur();
  const first = new Date(year, month, 1);
  shown = { year: first.getFullYear(), month: first.getMonth() };
  render();
}

$("#prev").addEventListener("click", () => show(shown.year, shown.month - 1));
$("#next").addEventListener("click", () => show(shown.year, shown.month + 1));
$("#today").addEventListener("click", showToday);

function showToday() {
  today = dateKey(new Date());
  const { year, month } = monthOf(today);
  show(year, month);
}

setInterval(() => {
  const now = dateKey(new Date());
  if (now === today || document.activeElement?.matches(".text")) return;
  const [was, next] = [monthOf(today), monthOf(now)];
  today = now;
  // 다른 달을 보고 있었다면 보던 달을 그대로 둔다.
  if (shown.year === was.year && shown.month === was.month) shown = next;
  render();
}, 10_000);

// ---------- 호스트와 주고받기 ----------

const useDoc = value => { doc = value?.days ? value : emptyDoc(); };

const receive = {
  init(message) {
    editing = message.mode === "edit";
    document.body.classList.toggle("editing", editing);
    document.body.dataset.theme = message.theme;
    useDoc(message.doc);
    layout(message.panel);
    showToday();
  },
  state(message) {
    useDoc(message.doc);
    showToday();
  },
  layout: message => layout(message.panel),
  theme: message => { document.body.dataset.theme = message.theme; },
  beginEdit({ x, y }) {
    if (x === null || y === null) return;
    const scale = window.devicePixelRatio;
    const target = document.elementFromPoint(x / scale, y / scale);
    const cell = target && cellOf(target);
    if (!cell) return;
    const item = itemOf(target);
    if (item) focusItem(item);
    else startTodo(cell, todos(doc, cell.dataset.key).length);
  },
  ended: showToday,
};

host.addEventListener("message", ({ data }) => receive[data.type]?.(data));
document.fonts.load('500 12px "Pretendard"', "가").finally(() => host.postMessage({ type: "ready" }));
