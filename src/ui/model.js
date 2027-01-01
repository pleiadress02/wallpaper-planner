// 달력 규칙. 모든 함수는 새 문서를 돌려주고 원본을 바꾸지 않는다.
// 문서: { version: 1, days: { "2027-01-02": [{ id, text, done }] } }

export const MAX_TODOS = 5;

export const emptyDoc = () => ({ version: 1, days: {} });

export function dateKey(date) {
  const two = n => String(n).padStart(2, "0");
  return `${date.getFullYear()}-${two(date.getMonth() + 1)}-${two(date.getDate())}`;
}

/** 일요일부터 시작해서 그 달을 모두 덮는 날짜들. month는 0부터 센다. */
export function monthGrid(year, month) {
  const lead = new Date(year, month, 1).getDay();
  const days = new Date(year, month + 1, 0).getDate();
  const length = Math.ceil((lead + days) / 7) * 7;
  return Array.from({ length }, (_, i) => dateKey(new Date(year, month, 1 - lead + i)));
}

export const todos = (doc, key) => doc.days[key] ?? [];

const withDay = (doc, key, list) => ({ ...doc, days: { ...doc.days, [key]: list } });

const change = (doc, key, id, patch) =>
  withDay(doc, key, todos(doc, key).map(t => (t.id === id ? { ...t, ...patch(t) } : t)));

export function insertTodo(doc, key, todo, index) {
  const list = todos(doc, key);
  return list.length >= MAX_TODOS ? doc : withDay(doc, key, list.toSpliced(index, 0, todo));
}

export const setText = (doc, key, id, text) => change(doc, key, id, () => ({ text }));
export const toggle = (doc, key, id) => change(doc, key, id, t => ({ done: !t.done }));
export const removeTodo = (doc, key, id) => withDay(doc, key, todos(doc, key).filter(t => t.id !== id));

/** 저장할 문서. 적다 만 빈 할 일과 빈 날짜를 뺀다. */
export function clean(doc) {
  const days = {};
  for (const [key, list] of Object.entries(doc.days)) {
    const kept = list.filter(t => t.text.trim());
    if (kept.length) days[key] = kept;
  }
  return { ...doc, days };
}
