// Classes: which ones meet on a day, and finding them in the words read from a picture of a timetable.
const pad = (n) => String(n).padStart(2, '0');
export const keyOf = (d) => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
const mins = (t) => {
  const [h, m] = t.split(':').map(Number);
  return h * 60 + m;
};
const hm = (m) => `${pad(Math.floor(m / 60))}:${pad(m % 60)}`;

// A class meets every week on its days. `off` holds the dates it was cancelled; `only` makes it a class for one date.
export const planned = (c, d) => (c.only ? c.only === keyOf(d) : c.days.includes(d.getDay()));
// Holidays: { name, from, to, off, but }. On an `off` one weekly classes don't meet, except on the dates in `but`.
let holidays = () => [];
export const useHolidays = (get) => {
  holidays = get;
};
export const holidayOn = (d) => {
  const k = keyOf(d);
  return holidays().find((h) => h.off && h.from <= k && h.to >= k && !h.but?.includes(k));
};
export const meets = (c, d) => planned(c, d) && !c.off?.includes(keyOf(d)) && (!!c.only || !holidayOn(d));

/* ---------- reading a picture ---------- */
const DAYS = ['sun', 'mon', 'tue', 'wed', 'thu', 'fri', 'sat'];
const FULL = ['sunday', 'monday', 'tuesday', 'wednesday', 'thursday', 'friday', 'saturday'];
export function dayIn(text) {
  const t = text.toLowerCase().replace(/[^a-z]/g, '');
  const i = DAYS.indexOf(t.slice(0, 3));
  return i >= 0 &&
    (t.length === 3 ||
      FULL[i].startsWith(t) ||
      (t.length > 5 && t.endsWith('day')) ||
      ['tues', 'thur', 'thurs'].includes(t))
    ? i
    : -1;
}

// "8:00-8:50", "9 AM to 10 AM", "09.00", "11-12". Gives the minutes found, or [] when the text is something else.
export function timesIn(text) {
  const t = text
    .toLowerCase()
    .replace(/(\d)\s*[:.;]\s*([\do]{2})/g, (_, a, b) => `${a}:${b.replace(/o/g, '0')}`)
    .replace(/[–—~]/g, '-');
  if (t.replace(/\d{1,2}(:\d{2})?|[ap]\.?m\.?|to|hrs?|noon|[^a-z0-9]/g, '').length > 0) return [];
  const got = [...t.replace(/(?<![\d:])(\d{1,2})(\d{2})(?!\d)/g, '$1:$2').matchAll(/(\d{1,2})(?::(\d{2}))?\s*([ap])?/g)]
    .map((m) => ({ h: +m[1], m: +(m[2] || 0), half: m[3], bare: !m[2] && !m[3] }))
    .filter((x) => x.h < 24 && x.m < 60);
  if (!got.length || (got.length === 1 && got[0].bare)) return []; // "3" alone is a period number
  return got.map((x) => (x.half ? (x.h % 12) + (x.half === 'p' ? 12 : 0) : x.h < 7 ? x.h + 12 : x.h) * 60 + x.m); // without am or pm, 1 to 6 is the afternoon
}

// Hours read from one cell in several sizes. "900-9-_50" is 9:00 to 9:50, and a time that cannot be, such as 8:60, has no say.
const most = (list) => {
  const n = new Map();
  for (const x of list) n.set(x, (n.get(x) || 0) + 1);
  return [...n].sort((a, b) => b[1] - a[1])[0]?.[0];
};
function rangeIn(text) {
  const got = timesIn(text),
    fits = (a, b) => b - a >= 25 && b - a <= 240 && a % 5 === 0 && b % 5 === 0;
  if (got.length === 2 && fits(...got)) return got;
  if (/[a-z]/i.test(text.replace(/[os]/gi, ''))) return null;
  const n = text.replace(/o/gi, '0').replace(/s/gi, '5').replace(/\D/g, '');
  for (const cut of n.length === 6 ? [3] : n.length === 7 ? [3, 4] : n.length === 8 ? [4] : []) {
    const t = [n.slice(0, cut), n.slice(cut)].flatMap((x) => timesIn(`${x.slice(0, -2)}:${x.slice(-2)}`));
    if (t.length === 2 && fits(...t)) return t;
  }
  return null;
}
// The lines most readings agree on, counted from the bottom, since it is the top line that goes missing.
// Subjects repeat through the week, so `others(line)`, how many cells say the same, settles a close call.
function agree(read, others) {
  const all = read.map((l) => l.map((x) => x.trim()).filter(Boolean)).filter((l) => l.length),
    out = [];
  const tall = Math.max(
    0,
    ...all
      .map((l) => l.length)
      .filter(
        (n) => all.filter((l) => l.length >= n).length > 1 || all.some((l) => l.length === n && others(l[0]) > 1),
      ),
  );
  for (let i = 1; i <= tall; i++) {
    const said = all
        .filter((l) => l.length === tall || (l.length > i && l.length < tall))
        .map((l) => l.at(-i))
        .filter(Boolean),
      from = said.length ? said : all.map((l) => l.at(-i)).filter(Boolean);
    const score = (x) =>
      from.filter((y) => y.toLowerCase() === x.toLowerCase()).length +
      (/\d/.test(x) ? 0.4 : 1.6) * Math.min(1, (others(x) - 1) / 2);
    out.unshift([...new Set(from)].sort((a, b) => score(b) - score(a))[0]);
  }
  return out;
}

const mid = (b, axis) => (axis === 'x' ? (b.x0 + b.x1) / 2 : (b.y0 + b.y1) / 2);
// Words that share a ruled box are one cell. Where a table has no lines, words close together are.
function cellsOf(words) {
  const boxed = (w) => w.l >= 0 && w.r >= 0 && w.u >= 0 && w.d >= 0,
    cx = (w) => w.x + w.w / 2,
    cy = (w) => w.y + w.h / 2;
  // A "box" with a day and more in it is a whole row or the whole table, not a cell.
  for (const d of words.filter((w) => w.alone && boxed(w))) {
    const same = words.filter(
      (w) => w !== d && cx(w) > d.l && cx(w) < d.r && cy(w) > d.u && cy(w) < d.d && !/day|time|hour/i.test(w.t),
    );
    if (same.length) for (const w of [d, ...same]) w.l = -1;
  }
  const inside = (a, b) => cx(a) > b.l && cx(a) < b.r && cy(a) > b.u && cy(a) < b.d;
  const near = (a, b) => {
    const h = Math.max(a.h, b.h),
      dx = Math.max(a.x - b.x - b.w, b.x - a.x - a.w),
      dy = Math.max(a.y - b.y - b.h, b.y - a.y - a.h);
    return (dy < 0 && dx < h * 0.9) || (dx < 0 && dy < h * 0.75);
  };
  const own = words.map((_, i) => i),
    root = (i) => (own[i] === i ? i : (own[i] = root(own[i])));
  for (let i = 0; i < words.length; i++)
    for (let j = 0; j < i; j++) {
      const a = words[i],
        b = words[j];
      if (a.alone || b.alone) continue;
      if (boxed(a) && boxed(b) ? inside(a, b) && inside(b, a) : near(a, b)) own[root(i)] = root(j);
    }
  const groups = new Map();
  words.forEach((w, i) => {
    const k = root(i);
    groups.set(k, [...(groups.get(k) || []), w]);
  });
  return [...groups.values()].map((ws) => {
    const lines = [];
    for (const w of [...ws].sort((a, b) => cy(a) - cy(b))) {
      const l = lines.find((q) => Math.abs(cy(q[0]) - cy(w)) < Math.max(q[0].h, w.h) * 0.6);
      if (l) l.push(w);
      else lines.push([w]);
    }
    const text = lines.map((l) =>
        l
          .sort((a, b) => a.x - b.x)
          .map((w) => w.t)
          .join(' '),
      ),
      all = ws.every(boxed),
      low = (k) => Math.max(...ws.map((w) => w[k])),
      high = (k) => Math.min(...ws.map((w) => w[k]));
    const x0 = Math.min(...ws.map((w) => w.x)),
      x1 = Math.max(...ws.map((w) => w.x + w.w)),
      y0 = Math.min(...ws.map((w) => w.y)),
      y1 = Math.max(...ws.map((w) => w.y + w.h));
    return {
      lines: text,
      text: text.join(' '),
      x0,
      x1,
      y0,
      y1,
      box: all ? { x0: low('l'), x1: high('r'), y0: low('u'), y1: high('d') } : null,
    };
  });
}

const SKIP = /^(lunch|break|tea|recess|interval|free|nil|holiday|day|time|days?\s*\/?\s*times?)\b|^[^a-z0-9]*$/i;
const ROOM =
  /\b(?:room|rm|lh|nlh|hall|ab\s?-?\d|block)\b.*|\b(?:AB|LH|NLH|LT|CR|SR|LAB)\s?-?\d[\w -]*$|^[A-Z]{0,3}\s?-?\d{2,4}[A-Z]?$/i;
export function nameAndRoom(lines) {
  let ls = lines
      .map((l) =>
        l
          .replace(/\s+/g, ' ')
          .replace(/\b[I|l] AB\b/g, 'LAB')
          .replace(/[A-Za-z]{5,}/g, (w) =>
            (w.match(/[a-z][A-Z]/g) || []).length > 1 ? w[0].toUpperCase() + w.slice(1).toLowerCase() : w,
          )
          .trim(),
      )
      .filter(Boolean),
    room = '';
  if (ls.length === 1 && /^(AB|LH|NLH|LT|room)\s?-?\d[\w -]*$/i.test(ls[0])) return { name: '', room: ls[0] }; // the name was not read, so it is asked for
  const tail = /^(.*\S)\s*[([]([^)\]]*\d[^)\]]*)[)\]]?$/.exec(ls.at(-1) || '');
  if (tail) {
    room = tail[2];
    ls = [...ls.slice(0, -1), tail[1]];
  } else if (ls.length > 1 && (ROOM.test(ls.at(-1)) || /^[([]/.test(ls.at(-1))))
    room = ls.pop().replace(/^[([]|[)\]]$/g, '');
  else if (ls.length === 1) {
    const m = /^(.{2,}?)[\s,-]+((?:AB|LH|NLH|LT|CR|SR|room)\s?-?\d.*)$/i.exec(ls[0]);
    if (m) {
      ls = [m[1]];
      room = m[2];
    }
  }
  const name = ls.join(' ');
  return {
    name: (name === name.toLowerCase() ? name.replace(/^[a-z]/, (c) => c.toUpperCase()) : name).slice(0, 50),
    room: room.trim().slice(0, 30),
  };
}

// The cells of a table, each with the text most readings agree on.
export function cellsIn(words, looks, days = true) {
  const cells = cellsOf(days ? words.map((w) => (dayIn(w.t) >= 0 ? { ...w, alone: true } : w)) : words);
  // What each cell was read as on the full page counts as one more reading.
  const within = (k) =>
    cells.filter((c) => mid(c, 'x') > k.l && mid(c, 'x') < k.r && mid(c, 'y') > k.u && mid(c, 'y') < k.d);
  looks = looks.map((k) => {
    const a = within(k);
    return a.length === 1 ? { ...k, read: [...k.read, a[0].lines] } : k;
  });
  const seen = looks.map((k) => new Set(k.read.flat().map((x) => x.trim().toLowerCase()))),
    others = (x) => seen.filter((q) => q.has(x.toLowerCase())).length;
  for (const k of looks) {
    const at = within(k),
      lines = agree(k.read, others);
    if (at.length > 1 || (days && at.some((c) => dayIn(c.text) >= 0)) || (!at.length && !lines.length)) continue;
    const cell = at[0] || {},
      range = most(
        k.read
          .map((l) => rangeIn(l.join(' ')))
          .filter(Boolean)
          .map((x) => x.join()),
      );
    if (!at.length) cells.push(Object.assign(cell, { x0: k.l, x1: k.r, y0: k.u, y1: k.d }));
    cell.box = { x0: k.l, x1: k.r, y0: k.u, y1: k.d };
    if (range) cell.range = range.split(',').map(Number);
    if (lines.join('').length >= (cell.text || '').replace(/\s/g, '').length * 0.6) {
      cell.lines = lines;
      cell.text = lines.join(' ');
    }
  }
  return cells;
}

// Words with their boxes in, classes out: { name, room, day, from, to }. Days may run down the side or along the top.
export function findClasses(words, looks = []) {
  const cells = cellsIn(words, looks);
  const days = [],
    times = [],
    rest = [];
  for (const c of cells) {
    const d = dayIn(c.text),
      t = d < 0 ? c.range || timesIn(c.text) : [];
    if (d >= 0) days.push({ ...c, day: d });
    else if (t.length) times.push({ ...c, t });
    else rest.push(c);
  }
  const once = days.filter((c, i) => days.findIndex((o) => o.day === c.day) === i);
  if (once.length < 2) return { classes: [], why: 'days' };
  const spread = (a) => Math.max(...once.map((c) => mid(c, a))) - Math.min(...once.map((c) => mid(c, a))),
    across = spread('x') > spread('y');
  const D = across ? 'x' : 'y',
    T = across ? 'y' : 'x',
    size = Math.max(...once.map((c) => c.y1 - c.y0));
  // The hours are the times that sit in one row (or column) of their own.
  const rows = times.map((c) => times.filter((o) => Math.abs(mid(o, D) - mid(c, D)) < size * 2)),
    head = rows.sort((a, b) => b.length - a.length)[0] || [];
  if (head.length < 2) return { classes: [], why: 'times' };
  const bands = (list, axis) => {
    const s = [...list].sort((a, b) => mid(a, axis) - mid(b, axis)),
      m = s.map((c) => mid(c, axis));
    return s.map((c, i) => ({
      c,
      at: m[i],
      from: c.box ? c.box[axis + 0] : i ? (m[i - 1] + m[i]) / 2 : m[0] - (m[1] - m[0]) / 2,
      to: c.box ? c.box[axis + 1] : i < m.length - 1 ? (m[i] + m[i + 1]) / 2 : m[i] + (m[i] - m[i - 1]) / 2,
    }));
  };
  const dayBands = bands(once, D),
    hours = bands(head, T);
  const sure = (b) => b.c.t.length > 1 && b.c.t.at(-1) > b.c.t[0] && b.c.t.at(-1) - b.c.t[0] <= 240,
    long = hours
      .filter(sure)
      .map((b) => b.c.t.at(-1) - b.c.t[0])
      .sort((a, b) => a - b),
    usual = long[long.length >> 1];
  hours.forEach((b, i) => {
    b.start = b.c.t[0];
    const next = hours[i + 1]?.c.t[0],
      gap = next > b.start ? next - b.start : 0;
    b.end = sure(b)
      ? b.c.t.at(-1)
      : b.start + (usual ? (gap ? Math.min(usual, gap) : usual) : gap || (i ? b.start - hours[i - 1].start : 60));
  });
  const under = (list, c, axis) => {
    const e = c.box,
      hit = e ? list.filter((b) => b.at > e[axis + 0] && b.at < e[axis + 1]) : [];
    if (hit.length) return hit;
    const m = mid(c, axis);
    return list.filter((b) => m > b.from && m < b.to).slice(0, 1);
  };
  const out = [];
  for (const c of rest) {
    if (SKIP.test(c.text) || c.text.replace(/[^a-z0-9]/gi, '').length < 2) continue;
    const on = under(dayBands, c, D),
      at = under(hours, c, T);
    if (!on.length || !at.length || on.length > 2) continue; // a cell over the whole week is lunch
    const from = at[0].start,
      to = at.at(-1).end;
    if (to > from) for (const d of on) out.push({ ...nameAndRoom(c.lines), day: d.c.day, from: hm(from), to: hm(to) });
  }
  out.sort((a, b) => ((a.day + 6) % 7) - ((b.day + 6) % 7) || mins(a.from) - mins(b.from));
  // Where a timetable is written in capitals, a stray small word is a misreading.
  const big = out.filter((c) => c.name && c.name === c.name.toUpperCase()).length;
  if (big > out.length * 0.6)
    for (const c of out)
      c.name = c.name.replace(/\b[A-Za-z]?[a-z]{1,3}\d?\b/g, (x) =>
        /^(and|of|to|for|in|the)$/i.test(x) ? x : x.toUpperCase(),
      );
  // The same class twice in a row is one longer class.
  const classes = [];
  for (const c of out) {
    const p = classes.at(-1);
    if (
      p &&
      p.day === c.day &&
      c.name &&
      p.name === c.name &&
      mins(c.from) - mins(p.to) <= 10 &&
      mins(c.from) >= mins(p.from)
    ) {
      p.to = c.to;
      p.room = p.room || c.room;
    } else classes.push({ ...c });
  }
  return { classes, why: classes.length ? '' : 'classes' };
}

// One entry for a class that has the same name, room and hours on several days.
export function toItems(classes, id) {
  const out = new Map();
  for (const c of classes) {
    const k = [c.name.toLowerCase(), c.room.toLowerCase(), c.from, c.to].join('|'),
      had = out.get(k) || { id: id(), name: c.name, room: c.room, days: [], from: c.from, to: c.to };
    if (!had.days.includes(c.day)) had.days.push(c.day);
    out.set(k, had);
  }
  return [...out.values()];
}
