// Holidays and exam dates, found in the words read from a picture of a college calendar or holiday list.
import { cellsIn } from './classes.js';

const pad = (n) => String(n).padStart(2, '0');
const MONTHS = ['jan', 'feb', 'mar', 'apr', 'may', 'jun', 'jul', 'aug', 'sep', 'oct', 'nov', 'dec'];
const MON =
  '(jan(?:uary)?|feb(?:ruary)?|mar(?:ch)?|apr(?:il)?|may|june?|july?|aug(?:ust)?|sept?(?:ember)?|oct(?:ober)?|nov(?:ember)?|dec(?:ember)?)\\b';
const D = '(\\d{1,2})(?:\\s?(?:st|nd|rd|th))?',
  Y = "(?:[\\s.,\\-/'’]*(20\\d{2})(?!\\d))?",
  TO = '\\s*(?:-|–|—|to|till|until|&|and)\\s*';
const WEEKDAY = '(?:mon|tue|tues|wed|wednes|thu|thur|thurs|fri|sat|satur|sun)(?:day)?';
const RULES = [
  [
    new RegExp(`\\b${D}${TO}${D}[\\s.,\\-/]*(?:of\\s+)?${MON}${Y}`, 'i'),
    (m) => [
      [m[1], m[3], m[4]],
      [m[2], m[3], m[4]],
    ],
  ], // 15 to 20 Feb 2027
  [
    new RegExp(`\\b${MON}[\\s.]*${D}${TO}${D}(?!\\d|\\s*[./-]?\\s*(?:${MON}))${Y}`, 'i'),
    (m) => [
      [m[2], m[1], m[4] ?? m[5]],
      [m[3], m[1], m[4] ?? m[5]],
    ],
  ], // Feb 15-20, 2027
  [new RegExp(`\\b${D}[\\s.,\\-/]*(?:of\\s+)?${MON}${Y}`, 'i'), (m) => [[m[1], m[2], m[3]]]], // 26 January 2027
  [new RegExp(`\\b${MON}[\\s.]*${D}(?!\\d)${Y}`, 'i'), (m) => [[m[2], m[1], m[3]]]], // January 26, 2027
  [/\b(\d{1,2})\s?([./-])\s?(\d{1,2})\s?\2\s?(20\d{2}|\d{2})(?!\d)/, (m) => [[m[1], m[3], m[4]]]], // 26.01.2027
  [/\b(\d{2})[\s.]{0,2}(\d{2})[\s.]{0,2}(20\d{2})\b/, (m) => [[m[1], m[2], m[3]]]], // 2601.2027, where a dot was not read
];

// Takes the dates out of a text: { dates: [{ d, m, y }], rest }. A weekday beside a date goes with it.
export function datesIn(text) {
  let rest = text
    .replace(/(\d)[oO](?=\d|\b)/g, '$10')
    .replace(/\b[oO](\d)/g, '0$1')
    .replace(/\b[lI|](\d)\b/g, '1$1')
    .replace(/\s+/g, ' ');
  const dates = [];
  for (let n = 0; n < 4; n++) {
    const hit = RULES.map(([r, f]) => [r.exec(rest), f])
      .filter(([m]) => m)
      .sort((a, b) => a[0].index - b[0].index)[0]; // the first rule wins a tie
    if (!hit) break;
    const [m, f] = hit,
      got = f(m).map(([d, mo, y]) => ({
        d: +d,
        m: /\d/.test(mo) ? +mo : MONTHS.indexOf(mo.slice(0, 3).toLowerCase()) + 1,
        y: y ? (+y < 100 ? 2000 + +y : +y) : 0,
      }));
    if (got.every((x) => x.m >= 1 && x.m <= 12 && x.d >= 1 && x.d <= new Date(2028, x.m, 0).getDate()))
      dates.push(...got);
    const before = rest.slice(0, m.index).replace(new RegExp(`\\b${WEEKDAY}[\\s,.(-]*$`, 'i'), ''),
      after = rest.slice(m.index + m[0].length).replace(new RegExp(`^[\\s,.(-]*${WEEKDAY}\\b[\\s).]*`, 'i'), ' ');
    rest = `${before} \u0001 ${after}`;
  }
  return { dates, rest };
}

const OFF =
  /holiday|vacation|recess|\bbreak\b|no class|jayant|diwali|deepavali|\bholi\b|\beid\b|\bid[- ]ul|ramzan|bakrid|pongal|sankrant|republic|independence|good friday|christmas|gandhi|muharram|moharram|dus+ehra|dasara|ugadi|ambedkar|may day|labou?r|shiv\s?a?ratri|onam|chaturthi|rajyotsava|easter|new year|navami|janmashtami|raksha|durga|purnima|milad/i;
const EXAM = /exam|sessional|mid[- ]?(?:term|sem)|end[- ]?sem|quiz|\btests?\b|viva|assessment|practicals?/i;
export const looksOff = (name, list = false) => !EXAM.test(name) && (OFF.test(name) || list);

const trim = (t) =>
  t
    // eslint-disable-next-line no-control-regex -- \u0001 is the marker this file puts in the text
    .replace(/\u0001/g, ' ')
    .replace(/[([]\s*[)\]]/g, ' ')
    .replace(/\s+/g, ' ')
    .replace(/^[\s\-–:,.|)*•]+|[\s\-–:,|(]+$/g, '')
    .replace(/^(?:to|till|from|on)\b\s*/i, '')
    .replace(/\s*\b(?:to|till|from|on)$/i, '')
    .trim();
const tidy = (t) => trim(trim(t));
const ONLYDAYS = new RegExp(`^(?:${WEEKDAY}|to|and|&|[\\s,.()\\-–])+$`, 'i');

// Words with their boxes in, dates out: { name, from, to, off }, in order.
export function findDates(words, looks = [], now = new Date()) {
  // A "box" with a lot in it is the page or the whole table, not a cell.
  const mid = (w) => [w.x + w.w / 2, w.y + w.h / 2],
    boxed = (w) => w.l >= 0 && w.r >= 0 && w.u >= 0 && w.d >= 0;
  words = words.map((w) =>
    boxed(w) &&
    w.d - w.u > w.h * 5 &&
    words.filter((o) => {
      const [x, y] = mid(o);
      return x > w.l && x < w.r && y > w.u && y < w.d;
    }).length > 14
      ? { ...w, l: -1 }
      : w,
  );
  const cells = cellsIn(words.filter(boxed), looks, false).filter((c) => c.box),
    rows = [];
  for (const c of cells) {
    if (!datesIn(c.text).dates.length) continue;
    const y = (c.box.y0 + c.box.y1) / 2;
    if (rows.some((r) => r.includes(c))) continue;
    rows.push(
      cells
        .filter((o) => {
          const m = (o.box.y0 + o.box.y1) / 2;
          return (
            o === c ||
            (m > c.box.y0 && m < c.box.y1) ||
            (y > o.box.y0 && y < o.box.y1 && o.box.y1 - o.box.y0 < (c.box.y1 - c.box.y0) * 1.7)
          );
        })
        .sort((a, b) => a.box.x0 - b.box.x0),
    );
  }
  const found = rows.map((r) => ({ y: r[0].box.y0, parts: r.map((c) => c.text) }));
  // Outside a ruled table, a line of text with a date starts an entry, and a line without one right below it carries on.
  const lines = [];
  for (const w of words.filter((x) => !boxed(x)).sort((a, b) => mid(a)[1] - mid(b)[1])) {
    const l = lines.find((q) => Math.abs(mid(q[0])[1] - mid(w)[1]) < Math.max(q[0].h, w.h) * 0.6);
    if (l) l.push(w);
    else lines.push([w]);
  }
  let last = null;
  for (const l of lines) {
    l.sort((a, b) => a.x - b.x);
    const text = l.map((w) => w.t).join(' '),
      top = Math.min(...l.map((w) => w.y)),
      h = Math.max(...l.map((w) => w.h));
    if (datesIn(text).dates.length) {
      last = { y: top, end: top + h, x: l[0].x, h, parts: [text] };
      found.push(last);
    } else if (last && top - last.end < h * 0.5 && l[0].x > last.x + h && !/\d{4}/.test(text)) {
      last.parts.push(text);
      last.end = top + h;
    } else last = null;
  }
  found.sort((a, b) => a.y - b.y);

  const years = found.flatMap((r) => r.parts.flatMap((p) => datesIn(p).dates.map((d) => d.y))).filter(Boolean),
    usual = years.sort((a, b) => years.filter((y) => y === b).length - years.filter((y) => y === a).length)[0];
  const key = (x, y) => `${y}-${pad(x.m)}-${pad(x.d)}`;
  const yearFor = (x) => {
    if (usual) return usual;
    const y = now.getFullYear();
    return new Date(y, x.m - 1, x.d) < new Date(now.getFullYear(), now.getMonth() - 2, 1) ? y + 1 : y;
  };
  const list = /list of holiday|holidays?\s+(?:list|for|during|20)/i.test(words.map((w) => w.t).join(' ')),
    out = [];
  for (const r of found) {
    const got = r.parts.map(datesIn),
      dates = got.flatMap((g) => g.dates);
    let name = tidy(
      got
        .map((g) => g.rest)
        .filter(
          (t) =>
            // eslint-disable-next-line no-control-regex -- \u0001 is the marker this file puts in the text
            t.replace(/\u0001/g, '').trim() &&
            // eslint-disable-next-line no-control-regex -- \u0001 is the marker this file puts in the text
            !ONLYDAYS.test(t.replace(/\u0001/g, '')) &&
            !/^\s*\d{1,3}\s*[.)]?\s*$/.test(t),
        )
        .join(' '),
    );
    name = name.replace(/^\d{1,3}\s*[.)]?\s+(?=\D)/, '').replace(/^(?:sl|s|sr)\.?\s*no\.?\s*/i, '');
    if (name.replace(/[^a-z]/gi, '').length < 3 || /\b(?:dated?|circular|notification|w\.?e\.?f)\b/i.test(name))
      continue;
    const [a, b] = dates;
    if (!a) continue;
    a.y = a.y || (b?.y && (b.m >= a.m ? b.y : b.y - 1)) || yearFor(a);
    const from = key(a, a.y);
    let to = from;
    if (b) {
      const k = key(b, b.y || (b.m < a.m ? a.y + 1 : a.y));
      if (k > from && (new Date(k) - new Date(from)) / 864e5 <= 120) to = k;
    }
    if (!out.some((o) => o.from === from && o.name === name))
      out.push({ name: name.slice(0, 60), from, to, off: looksOff(name, list) });
  }
  return out.sort((a, b) => a.from.localeCompare(b.from));
}
