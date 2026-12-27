// Attendance: which classes still need an answer, and how many more can be missed.
// Kept with the timetable: marks { "2027-01-06|09:00|DS": 1 or 0 }, before { "ds": { went, held } }, need (percent).
import { keyOf, meets } from './classes.js';

const mins = (t) => {
  const [h, m] = t.split(':').map(Number);
  return h * 60 + m;
};
export const NEED = 75;
export const markKey = (c, d) => `${keyOf(d)}|${c.from}|${c.name}`;

// Classes that have ended without an answer, oldest first. After a week they are let go and count for nothing.
export function unanswered(data, now = new Date()) {
  if (data.track === false || !data.since) return [];
  const out = [],
    at = now.getHours() * 60 + now.getMinutes();
  for (let i = 6; i >= 0; i--) {
    const d = new Date(now.getFullYear(), now.getMonth(), now.getDate() - i);
    if (keyOf(d) < data.since) continue;
    for (const c of data.items
      .filter((x) => meets(x, d) && (i || mins(x.to) <= at))
      .sort((a, b) => mins(a.from) - mins(b.from)))
      if (!(markKey(c, d) in (data.marks || {}))) out.push({ c, d });
  }
  return out;
}

// Every subject with what was held and attended: { name, went, held, marks: [{ key, date, from, went }] }
export function tally(data) {
  const all = new Map(),
    of = (name) => {
      const k = name.trim().toLowerCase();
      if (!all.has(k)) all.set(k, { id: k, name: name.trim(), went: 0, held: 0, marks: [] });
      return all.get(k);
    };
  for (const c of data.items) of(c.name);
  for (const [key, went] of Object.entries(data.marks || {}).sort()) {
    const [date, from, ...name] = key.split('|'),
      s = of(name.join('|'));
    s.held++;
    s.went += went;
    s.marks.push({ key, date, from, went });
  }
  for (const [k, b] of Object.entries(data.before || {}))
    if (b.held) {
      const s = of(k);
      s.held += b.held;
      s.went += b.went;
    }
  return [...all.values()];
}

// miss: how many of the next classes can be missed. go: how many must be attended in a row to get back up, or -1 for never.
export function standing({ went, held }, need = NEED) {
  if (!held) return null;
  const ok = went * 100 >= held * need,
    percent = Math.floor((went / held) * 100 + 1e-9);
  if (ok) return { percent, ok, miss: need > 0 ? Math.floor((went * 100) / need + 1e-9) - held : Infinity };
  return { percent, ok, go: need >= 100 ? -1 : Math.ceil((need * held - 100 * went) / (100 - need) - 1e-9) };
}
export const sayStanding = (s) =>
  s.ok
    ? s.miss > 0
      ? `can miss ${s.miss === Infinity ? 'any' : s.miss}`
      : 'can’t miss the next one'
    : s.go < 0
      ? 'can’t reach your minimum'
      : `attend the next ${s.go === 1 ? 'one' : s.go}`;

// Cancels classes for a day, or puts them back, in every timetable that has them. An answer for a cancelled class goes. Gives the way back.
export function changeDay(all, list, d, off) {
  const key = keyOf(d),
    was = [];
  for (const data of all)
    for (const c of data.items || []) {
      if (!list.includes(c) && !list.some((x) => x.name === c.name && x.from === c.from && meets(c, d) === off))
        continue;
      const k = markKey(c, d),
        mark = data.marks?.[k],
        had = c.off;
      was.push(() => {
        if (had) c.off = had;
        else delete c.off;
        if (mark != null) data.marks[k] = mark;
      });
      c.off = off ? [...(had || []), key] : (had || []).filter((x) => x !== key);
      if (!c.off.length) delete c.off;
      if (off && mark != null) delete data.marks[k];
    }
  return () => {
    for (const back of was) back();
  };
}
