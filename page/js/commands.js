// What the search bar understands besides searching: spending, reminders, timers and sums.
// readCommand() only reads the text. Nothing happens until you press Enter or click the line.
import { readSpend, typeKnown, addSpend, dropSpend, showMoney } from './money.js';

const MIN = 60000, DAY = 86400000;
const pad = (n) => String(n).padStart(2, '0');
const keyOf = (d) => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
const capital = (t) => (t ? t[0].toUpperCase() + t.slice(1) : t);
const on = (d, n, h = 0, m = 0) => new Date(d.getFullYear(), d.getMonth(), d.getDate() + n, h, m);

/* ---------- sums ---------- */
// 12*8+5, (3+4)/2, 18% of 2400, 2400+18%. Gives a number, or null when it is not a sum.
export function readSum(text) {
  let t = text.trim().toLowerCase().replace(/=$/, '').replace(/₹/g, '').replace(/(\d),(?=\d)/g, '$1').replace(/×/g, '*').replace(/(\d)\s*x\s*(?=[\d(])/g, '$1*').replace(/÷/g, '/').replace(/%\s*of\b/g, '%*');
  if (/^\d{1,4}([/-])\d{1,2}\1\d{1,4}$/.test(t) || !/^[\d\s.+\-*/^()%]+$/.test(t) || !/\d.*[+\-*/^%].*\d/.test(t)) return null; // dates and plain numbers stay searches
  let i = 0;
  const peek = () => { while (t[i] === ' ') i++; return t[i]; }, bad = () => { throw 0; };
  const atom = () => {
    let v;
    if (peek() === '(') { i++; v = sum().v; if (peek() !== ')') bad(); i++; } else { const m = /^(\d+\.?\d*|\.\d+)/.exec(t.slice(i)); if (!m) bad(); i += m[0].length; v = +m[0]; }
    if (peek() === '%') { i++; return { v: v / 100, share: true }; }
    return { v };
  };
  const sign = () => { if (peek() === '-') { i++; return { v: -sign().v }; } const a = atom(); if (peek() === '^') { i++; return { v: a.v ** sign().v }; } return a; };
  const times = () => { let a = sign(); while (peek() === '*' || peek() === '/') { const op = t[i++], b = sign(); a = { v: op === '*' ? a.v * b.v : a.v / b.v }; } return a; };
  const sum = () => { let a = times(); while (peek() === '+' || peek() === '-') { const op = t[i++], b = times(), n = b.share ? a.v * b.v : b.v; a = { v: op === '+' ? a.v + n : a.v - n }; } return a; };
  try { const { v } = sum(); return peek() === undefined && Number.isFinite(v) ? +v.toPrecision(12) : null; } catch { return null; }
}

/* ---------- lengths of time ---------- */
// "25", "25 min", "1h 30m", "90 sec", "1.5 hours". Gives milliseconds, or 0.
export function readLength(text) {
  const t = text.trim().toLowerCase();
  if (/^\d{1,3}$/.test(t)) return +t * MIN;
  let ms = 0;
  const rest = t.replace(/(\d+(?:\.\d+)?)\s*(hours?|hrs?|h|minutes?|mins?|m|seconds?|secs?|s)(?![a-z])/g, (_, n, u) => { ms += n * (u[0] === 'h' ? 60 * MIN : u[0] === 'm' ? MIN : 1000); return ''; });
  return /^(\s|and)*$/.test(rest) ? Math.round(ms) : 0;
}
export const sayLength = (ms) => { const s = Math.round(ms / 1000), h = Math.floor(s / 3600), m = Math.floor((s % 3600) / 60); return [h && `${h} h`, m && `${m} min`, s % 60 && `${s % 60} sec`].filter(Boolean).join(' '); };
export const clockLeft = (ms) => { const s = Math.max(0, Math.ceil(ms / 1000)), h = Math.floor(s / 3600); return `${h ? `${h}:${pad(Math.floor((s % 3600) / 60))}` : Math.floor(s / 60)}:${pad(s % 60)}`; };

/* ---------- reminders ---------- */
const DAYS = ['sunday', 'monday', 'tuesday', 'wednesday', 'thursday', 'friday', 'saturday'], MONTHS = ['jan', 'feb', 'mar', 'apr', 'may', 'jun', 'jul', 'aug', 'sep', 'oct', 'nov', 'dec'];
// "remind me at 6 to call home", "remind me tomorrow to pay fees", "remind me to pack in 20 min".
// Gives { when, what }, { needs } when something is missing, or null when it is not a reminder.
export function readRemind(text, now = new Date()) {
  const start = /^remind(?:er)?(?:\s+me)?\b\s*/i.exec(text.trim());
  if (!start) return null;
  let t = ` ${text.trim().slice(start[0].length)} `, day = null, time = null, soon = 0, half = '';
  const take = (r, f) => { t = t.replace(r, (...m) => (f(m.slice(0, -2)) === false ? m[0] : ' ')); };
  take(/\sin\s+((?:an?|half an|\d+(?:\.\d+)?)\s*(?:hours?|hrs?|h|minutes?|mins?|m)(?:\s*(?:and\s*)?\d+\s*(?:minutes?|mins?|m))?)(?=\s)/i, (m) => { soon = readLength(m[1].replace(/^half an/i, '0.5').replace(/^an?\b/i, '1')); return soon > 0; });
  take(/\sin\s+(\d{1,3}|a)\s+(days?|weeks?)(?=\s)/i, (m) => { day = on(now, (m[1] === 'a' ? 1 : +m[1]) * (/^w/i.test(m[2]) ? 7 : 1)); });
  take(/\s(today|tonight|tomorrow|tmrw)(?=\s)/i, (m) => { const w = m[1].toLowerCase(); day = on(now, w[1] === 'o' && w[2] === 'd' ? 0 : w === 'tonight' ? 0 : 1); if (w === 'tonight') half = 'pm'; });
  take(/\s(?:(?:in the|this)\s+)?(morning|afternoon|evening)(?=\s)/i, (m) => { half = /^m/i.test(m[1]) ? 'am' : 'pm'; });
  take(new RegExp(`\\s(?:on\\s+)?(?:(\\d{1,2})(?:st|nd|rd|th)?\\s+(${MONTHS.join('|')})[a-z]*|(${MONTHS.join('|')})[a-z]*\\s+(\\d{1,2})(?:st|nd|rd|th)?)(?=\\s)`, 'i'), (m) => {
    const d = +(m[1] || m[4]), k = MONTHS.indexOf((m[2] || m[3]).toLowerCase());
    let x = new Date(now.getFullYear(), k, d);
    if (x < on(now, 0)) x = new Date(now.getFullYear() + 1, k, d);
    if (x.getDate() !== d) return false;
    day = x;
  });
  take(new RegExp(`\\s(?:on|next|this)\\s+(${DAYS.join('|')})(?=\\s)`, 'i'), (m) => { day = on(now, ((DAYS.indexOf(m[1].toLowerCase()) - now.getDay() + 6) % 7) + 1); });
  const clock = (m) => {
    let h = +m[1]; const mins = +(m[2] || 0), ap = (m[3] || '').toLowerCase();
    if (h > 23 || mins > 59 || (ap && (h < 1 || h > 12))) return false;
    if (ap) h = (h % 12) + (ap[0] === 'p' ? 12 : 0);
    time = { h, mins, sure: !!ap || h > 12 || h === 0 };
  };
  take(/\s(?:at\s+)?(\d{1,2})(?::(\d{2}))?\s*([ap]m)(?=\s)/i, clock);
  if (!time) take(/\s(?:at\s+)?(\d{1,2}):(\d{2})(?=\s)/i, clock);
  if (!time) take(/\sat\s+(\d{1,2})(?=\s)/i, clock);
  const what = capital(t.replace(/\s+/g, ' ').trim().replace(/^(to|about|that|for)\s+/i, '')).slice(0, 80);
  if (!soon && !day && !time && !half) return { what, needs: 'Add when, such as at 6, tomorrow or in 20 min' };
  if (!what) return { what, needs: 'Add what to remind you about' };
  if (soon) return { what, when: new Date(Math.ceil((+now + soon) / MIN) * MIN) };
  if (!time) time = half === 'pm' ? { h: day ? 20 : 18, mins: 0, sure: true } : { h: 9, mins: 0, sure: true };
  else if (!time.sure) {
    if (half) time = { ...time, h: (time.h % 12) + (half === 'pm' ? 12 : 0), sure: true };
    else if (!day) { // "at 6" is whichever 6 comes next, but never in the middle of the night
      const next = [0, 1].flatMap((n) => [time.h % 12, (time.h % 12) + 12].map((h) => on(now, n, h, time.mins))).find((d) => d > now && d.getHours() >= 6);
      return { what, when: next };
    } else time = { ...time, h: time.h < 7 ? time.h + 12 : time.h }; // "tomorrow at 5" is the afternoon
  }
  let when = day ? on(day, 0, time.h, time.mins) : on(now, 0, time.h, time.mins);
  if (!day && when <= now) when = on(now, 1, time.h, time.mins);
  if (when <= now) return { what, needs: 'That time has already passed' };
  return { what, when };
}

/* ---------- spending ---------- */
const NOT_SPENT = /\b(best|top|how|what|why|vs|near|reviews?|price|movies|songs|list|ideas|recipes?|degrees|km|kg)\b/i;
export function readBuy(text, now = new Date()) {
  const said = /^(spent|paid|bought)\s+/i.exec(text), got = readSpend(said ? text.slice(said[0].length) : text, now);
  if (!got || got.what === 'No note') return said && got ? { ...got, sure: true } : null;
  const marked = said || /₹|\brs\.?\s?\d|\/-/i.test(text), words = got.what.split(' ').length;
  if (marked) return { ...got, sure: true };
  if (got.amt < 10 || words > 4 || NOT_SPENT.test(got.what) || (got.amt >= 1950 && got.amt < 2040 && got.amt % 100)) return null; // "2024 elections"
  if (typeKnown(got.what)) return { ...got, sure: true };
  return /^\d/.test(text) && words <= 3 ? { ...got, sure: false } : null; // offered, but Enter still searches
}

/* ---------- one line for the search bar ---------- */
const svg = (d) => `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${d}</svg>`;
const ICON = {
  money: svg('<path d="M7 5h10M7 9.500h10M7 5h3.500a4.500 4.500 0 0 1 0 9H7l7 6"/>'),
  bell: svg('<path d="M6 10a6 6 0 0 1 12 0c0 5 2 6 2 6H4s2-1 2-6M10 19.500a2.200 2.200 0 0 0 4 0"/>'),
  timer: svg('<circle cx="12" cy="13.500" r="7"/><path d="M12 9.500v4l2.500 1.500M9.500 3.500h5"/>'),
  sum: svg('<path d="M6 9.500h12M6 14.500h12"/>'),
};
export function dayWord(d, now = new Date()) {
  const n = Math.round((on(d, 0) - on(now, 0)) / DAY);
  return n === 0 ? 'today' : n === 1 ? 'tomorrow' : n === -1 ? 'yesterday' : d.toLocaleDateString(undefined, { weekday: 'short', day: 'numeric', month: 'short' });
}

// Gives { icon, title, detail, sure, verb, run } or null. run() gives the line shown afterwards, with a way back.
export function readCommand(raw, desk, now = new Date()) {
  const text = raw.trim();
  if (!text || text.length > 120) return null;
  const timer = desk.timer.get();
  if (/^(stop|cancel|end)\s+(the\s+)?timer$/i.test(text)) return timer ? stopLine(desk, now) : { icon: ICON.timer, title: 'No timer is running', detail: '', sure: true };
  const t = /^(?:(?:set\s+(?:a\s+)?)?timer(?:\s+for)?\s+(.+)|(.+?)\s+timer)$/i.exec(text), ms = t ? readLength(t[1] || t[2]) : 0;
  if (ms >= 1000 && ms <= DAY) return {
    icon: ICON.timer, title: `Timer for ${sayLength(ms)}`, detail: timer ? 'Replaces the one running now' : `Ends at ${desk.time(new Date(+now + ms))}`, sure: true, verb: 'start it',
    run: () => { desk.timer.set({ end: Date.now() + ms, ms }); return { ...stopLine(desk), said: `Timer set for ${sayLength(ms)}` }; },
  };
  const r = readRemind(text, now);
  if (r?.needs) return { icon: ICON.bell, title: r.what || 'Reminder', detail: r.needs, sure: true };
  if (r) return {
    icon: ICON.bell, title: r.what, detail: `${capital(dayWord(r.when, now))} at ${desk.time(r.when)}`, sure: true, verb: 'set the reminder',
    run: () => { const e = { id: Math.random().toString(36).slice(2, 10), title: r.what, date: keyOf(r.when), time: `${pad(r.when.getHours())}:${pad(r.when.getMinutes())}`, exact: true }; desk.events.add(e); return { icon: ICON.bell, title: 'Reminder set', detail: `${r.what}, ${dayWord(r.when)} at ${desk.time(r.when)}`, act: { label: 'Undo', run: () => desk.events.drop(e.id) } }; },
  };
  const sum = readSum(text);
  if (sum != null) {
    const shown = sum.toLocaleString('en-IN', { maximumFractionDigits: Math.abs(sum) < 1 ? 8 : 4 });
    return { icon: ICON.sum, title: shown, detail: '', big: true, sure: true, verb: 'copy it', run: async () => { try { await navigator.clipboard.writeText(String(sum)); return { icon: ICON.sum, title: shown, detail: 'Copied', big: true }; } catch { return { icon: ICON.sum, title: shown, detail: 'Could not copy', big: true }; } } };
  }
  const b = readBuy(text, now);
  if (!b) return null;
  const as = typeKnown(b.what) || 'Other', where = `${as}${b.date && b.date !== keyOf(now) ? `, ${dayWord(new Date(...b.date.split('-').map((n, i) => (i === 1 ? n - 1 : +n))), now)}` : ''}`;
  return {
    icon: ICON.money, title: `${showMoney(b.amt)} ${b.what}`, detail: `Spending, ${where}`, sure: b.sure, verb: 'add it',
    run: () => { const e = addSpend(b); return { icon: ICON.money, title: `Added ${showMoney(b.amt)}`, detail: `${b.what}, ${where}`, act: { label: 'Undo', run: () => dropSpend(e.id) } }; },
  };
}
export function stopLine(desk, now = new Date()) {
  const t = desk.timer.get();
  return t && t.end > now ? { icon: ICON.timer, title: `${clockLeft(t.end - now)} left`, detail: `Ends at ${desk.time(new Date(t.end))}`, sure: true, verb: 'stop it', act: { label: 'Stop', run: () => desk.timer.set(null) }, run: () => { desk.timer.set(null); return { icon: ICON.timer, title: 'Timer stopped', detail: '' }; }, live: true } : null;
}
export const TIP = 'Try <b>120 lunch</b>, <b>timer 25</b> or <b>remind me at 6 to call home</b>';
