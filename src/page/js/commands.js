// What the search bar understands besides searching: spending, reminders, timers, sums, classes, the laptop and questions.
// readCommand() only reads the text. Nothing happens until you press Enter or click the line.
import { readSpend, typeKnown, addSpend, dropSpend, showMoney } from './money.js';
import { planned, meets, holidayOn, timesIn } from './classes.js';
import { readAnswer } from './answers.js';
import { spotOf, saySpot, openClass } from './shortcuts.js';

const MIN = 60000,
  DAY = 86400000;
const pad = (n) => String(n).padStart(2, '0');
const keyOf = (d) => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
const capital = (t) => (t ? t[0].toUpperCase() + t.slice(1) : t);
const on = (d, n, h = 0, m = 0) => new Date(d.getFullYear(), d.getMonth(), d.getDate() + n, h, m);

/* ---------- sums ---------- */
// 12*8+5, (3+4)/2, 18% of 2400, 2400+18%. Gives a number, or null when it is not a sum.
export function readSum(text) {
  let t = text
    .trim()
    .toLowerCase()
    .replace(/=$/, '')
    .replace(/₹/g, '')
    .replace(/(\d),(?=\d)/g, '$1')
    .replace(/×/g, '*')
    .replace(/(\d)\s*x\s*(?=[\d(])/g, '$1*')
    .replace(/÷/g, '/')
    .replace(/%\s*of\b/g, '%*');
  if (/^\d{1,4}([/-])\d{1,2}\1\d{1,4}$/.test(t) || !/^[\d\s.+\-*/^()%]+$/.test(t) || !/\d.*[+\-*/^%].*\d/.test(t))
    return null; // dates and plain numbers stay searches
  let i = 0;
  const peek = () => {
      while (t[i] === ' ') i++;
      return t[i];
    },
    bad = () => {
      throw 0;
    };
  const atom = () => {
    let v;
    if (peek() === '(') {
      i++;
      v = sum().v;
      if (peek() !== ')') bad();
      i++;
    } else {
      const m = /^(\d+\.?\d*|\.\d+)/.exec(t.slice(i));
      if (!m) bad();
      i += m[0].length;
      v = +m[0];
    }
    if (peek() === '%') {
      i++;
      return { v: v / 100, share: true };
    }
    return { v };
  };
  const sign = () => {
    if (peek() === '-') {
      i++;
      return { v: -sign().v };
    }
    const a = atom();
    if (peek() === '^') {
      i++;
      return { v: a.v ** sign().v };
    }
    return a;
  };
  const times = () => {
    let a = sign();
    while (peek() === '*' || peek() === '/') {
      const op = t[i++],
        b = sign();
      a = { v: op === '*' ? a.v * b.v : a.v / b.v };
    }
    return a;
  };
  const sum = () => {
    let a = times();
    while (peek() === '+' || peek() === '-') {
      const op = t[i++],
        b = times(),
        n = b.share ? a.v * b.v : b.v;
      a = { v: op === '+' ? a.v + n : a.v - n };
    }
    return a;
  };
  try {
    const { v } = sum();
    return peek() === undefined && Number.isFinite(v) ? +v.toPrecision(12) : null;
  } catch {
    return null;
  }
}

/* ---------- lengths of time ---------- */
// "25", "25 min", "1h 30m", "90 sec", "1.5 hours". Gives milliseconds, or 0.
export function readLength(text) {
  const t = text.trim().toLowerCase();
  if (/^\d{1,3}$/.test(t)) return +t * MIN;
  let ms = 0;
  const rest = t.replace(/(\d+(?:\.\d+)?)\s*(hours?|hrs?|h|minutes?|mins?|m|seconds?|secs?|s)(?![a-z])/g, (_, n, u) => {
    ms += n * (u[0] === 'h' ? 60 * MIN : u[0] === 'm' ? MIN : 1000);
    return '';
  });
  return /^(\s|and)*$/.test(rest) ? Math.round(ms) : 0;
}
export const sayLength = (ms) => {
  const s = Math.round(ms / 1000),
    h = Math.floor(s / 3600),
    m = Math.floor((s % 3600) / 60);
  return [h && `${h} h`, m && `${m} min`, s % 60 && `${s % 60} sec`].filter(Boolean).join(' ');
};
export const clockLeft = (ms) => {
  const s = Math.max(0, Math.ceil(ms / 1000)),
    h = Math.floor(s / 3600);
  return `${h ? `${h}:${pad(Math.floor((s % 3600) / 60))}` : Math.floor(s / 60)}:${pad(s % 60)}`;
};

/* ---------- reminders ---------- */
const DAYS = ['sunday', 'monday', 'tuesday', 'wednesday', 'thursday', 'friday', 'saturday'],
  MONTHS = ['jan', 'feb', 'mar', 'apr', 'may', 'jun', 'jul', 'aug', 'sep', 'oct', 'nov', 'dec'];
// "remind me at 6 to call home", "remind me tomorrow to pay fees", "remind me to pack in 20 min".
// Gives { when, what }, { needs } when something is missing, or null when it is not a reminder.
export function readRemind(text, now = new Date()) {
  const start = /^remind(?:er)?(?:\s+me)?\b\s*/i.exec(text.trim());
  if (!start) return null;
  let t = ` ${text.trim().slice(start[0].length)} `,
    day = null,
    time = null,
    soon = 0,
    half = '';
  const take = (r, f) => {
    t = t.replace(r, (...m) => (f(m.slice(0, -2)) === false ? m[0] : ' '));
  };
  take(
    /\sin\s+((?:an?|half an|\d+(?:\.\d+)?)\s*(?:hours?|hrs?|h|minutes?|mins?|m)(?:\s*(?:and\s*)?\d+\s*(?:minutes?|mins?|m))?)(?=\s)/i,
    (m) => {
      soon = readLength(m[1].replace(/^half an/i, '0.5').replace(/^an?\b/i, '1'));
      return soon > 0;
    },
  );
  take(/\sin\s+(\d{1,3}|a)\s+(days?|weeks?)(?=\s)/i, (m) => {
    day = on(now, (m[1] === 'a' ? 1 : +m[1]) * (/^w/i.test(m[2]) ? 7 : 1));
  });
  take(/\s(today|tonight|tomorrow|tmrw)(?=\s)/i, (m) => {
    const w = m[1].toLowerCase();
    day = on(now, w[1] === 'o' && w[2] === 'd' ? 0 : w === 'tonight' ? 0 : 1);
    if (w === 'tonight') half = 'pm';
  });
  take(/\s(?:(?:in the|this)\s+)?(morning|afternoon|evening)(?=\s)/i, (m) => {
    half = /^m/i.test(m[1]) ? 'am' : 'pm';
  });
  take(
    new RegExp(
      `\\s(?:on\\s+)?(?:(\\d{1,2})(?:st|nd|rd|th)?\\s+(${MONTHS.join('|')})[a-z]*|(${MONTHS.join('|')})[a-z]*\\s+(\\d{1,2})(?:st|nd|rd|th)?)(?=\\s)`,
      'i',
    ),
    (m) => {
      const d = +(m[1] || m[4]),
        k = MONTHS.indexOf((m[2] || m[3]).toLowerCase());
      let x = new Date(now.getFullYear(), k, d);
      if (x < on(now, 0)) x = new Date(now.getFullYear() + 1, k, d);
      if (x.getDate() !== d) return false;
      day = x;
    },
  );
  take(new RegExp(`\\s(?:on|next|this)\\s+(${DAYS.join('|')})(?=\\s)`, 'i'), (m) => {
    day = on(now, ((DAYS.indexOf(m[1].toLowerCase()) - now.getDay() + 6) % 7) + 1);
  });
  const clock = (m) => {
    let h = +m[1];
    const mins = +(m[2] || 0),
      ap = (m[3] || '').toLowerCase();
    if (h > 23 || mins > 59 || (ap && (h < 1 || h > 12))) return false;
    if (ap) h = (h % 12) + (ap[0] === 'p' ? 12 : 0);
    time = { h, mins, sure: !!ap || h > 12 || h === 0 };
  };
  take(/\s(?:at\s+)?(\d{1,2})(?::(\d{2}))?\s*([ap]m)(?=\s)/i, clock);
  if (!time) take(/\s(?:at\s+)?(\d{1,2}):(\d{2})(?=\s)/i, clock);
  if (!time) take(/\sat\s+(\d{1,2})(?=\s)/i, clock);
  const what = capital(
    t
      .replace(/\s+/g, ' ')
      .trim()
      .replace(/^(to|about|that|for)\s+/i, ''),
  ).slice(0, 80);
  if (!soon && !day && !time && !half) return { what, needs: 'Add when, such as at 6, tomorrow or in 20 min' };
  if (!what) return { what, needs: 'Add what to remind you about' };
  if (soon) return { what, when: new Date(Math.ceil((+now + soon) / MIN) * MIN) };
  if (!time) time = half === 'pm' ? { h: day ? 20 : 18, mins: 0, sure: true } : { h: 9, mins: 0, sure: true };
  else if (!time.sure) {
    if (half) time = { ...time, h: (time.h % 12) + (half === 'pm' ? 12 : 0), sure: true };
    else if (!day) {
      // "at 6" is whichever 6 comes next, but never in the middle of the night
      const next = [0, 1]
        .flatMap((n) => [time.h % 12, (time.h % 12) + 12].map((h) => on(now, n, h, time.mins)))
        .find((d) => d > now && d.getHours() >= 6);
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
  const said = /^(spent|paid|bought)\s+/i.exec(text),
    got = readSpend(said ? text.slice(said[0].length) : text, now);
  if (!got || got.what === 'No note') return said && got ? { ...got, sure: true } : null;
  const marked = said || /₹|\brs\.?\s?\d|\/-/i.test(text),
    words = got.what.split(' ').length;
  if (marked) return { ...got, sure: true };
  if (got.amt < 10 || words > 4 || NOT_SPENT.test(got.what) || (got.amt >= 1950 && got.amt < 2040 && got.amt % 100))
    return null; // "2024 elections"
  if (typeKnown(got.what)) return { ...got, sure: true };
  return /^\d/.test(text) && words <= 3 ? { ...got, sure: false } : null; // offered, but Enter still searches
}

/* ---------- classes ---------- */
const clockOf = (m) => `${pad(Math.floor(m / 60))}:${pad(m % 60)}`,
  minutes = (t) => {
    const [h, m] = t.split(':').map(Number);
    return h * 60 + m;
  };
const plain = (t) =>
  t
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, ' ')
    .trim();
// The day named in a text, and the text without it. "friday" is the coming one, and today's name is today.
export function takeDay(text, now) {
  let day = null;
  const rest = ` ${text} `.replace(
    new RegExp(
      `\\s(?:(?:on|for|next|this)\\s+)?(today|tonight|tomorrow|tmrw|${DAYS.join('|')}|${DAYS.map((d) => d.slice(0, 3)).join('|')}|tues|thurs?)(?:'s)?(?=\\s)`,
      'i',
    ),
    (all, w) => {
      w = w.toLowerCase();
      day = /^tod|^ton/.test(w)
        ? on(now, 0)
        : /^tom|^tmr/.test(w)
          ? on(now, 1)
          : on(now, (DAYS.findIndex((d) => d.startsWith(w.slice(0, 3))) - now.getDay() + 7) % 7);
      return ' ';
    },
  );
  return { day, rest: rest.replace(/\s+/g, ' ').trim() };
}
// The class meant by "ds", "dsd" for Digital Systems Design, or the start of a name. A longer match wins.
export function classNamed(text, items) {
  const t = plain(text)
    .replace(/\b(class|lecture|my|the)\b/g, ' ')
    .replace(/\s+/g, ' ')
    .trim();
  if (!t) return null;
  const names = [...new Map(items.map((c) => [plain(c.name), c.name])).entries()],
    first = (n) =>
      n
        .split(' ')
        .map((w) => w[0])
        .join('');
  return (
    (names.find(([n]) => n === t) ||
      names.find(([n]) => n.includes(' ') && first(n) === t) ||
      (t.length > 2 && names.find(([n]) => n.startsWith(t))) ||
      (t.length > 3 && names.find(([n]) => n.includes(t))) ||
      [])[1] || null
  );
}
// "cancel ds tomorrow", "no classes friday", "ds is cancelled", "put back ds", "extra lab friday 4pm", "add ds sat 10-11 in AB5 301".
// Gives { act: 'cancel' | 'back' | 'add', ... }, { needs } when something is missing, or null when it is not about a class.
export function readClass(text, items, now = new Date()) {
  if (!items.length) return null;
  let m = /^(cancel|no|skip|put back|uncancel)\s+(.+)$/i.exec(text),
    act = '',
    said = '';
  if (m) {
    act = /^(put|unc)/i.test(m[1]) ? 'back' : 'cancel';
    said = m[2];
  } else if ((m = /^(.+?)\s+(?:is\s+|got\s+|has been\s+)?cancel(?:l?ed)?\b(.*)$/i.exec(text))) {
    act = 'cancel';
    said = m[1] + m[2];
  }
  if (act) {
    const { day, rest } = takeDay(said, now),
      all = /^(?:all\s+|every\s+|my\s+|the\s+)*(?:class(?:es)?|lectures?)$/i.test(rest),
      name = all ? null : classNamed(rest, items);
    if (!all && !name) return null;
    const mine = items.filter((c) => all || c.name === name),
      at = now.getHours() * 60 + now.getMinutes();
    const fits = (d) => mine.filter((c) => (act === 'back' ? planned(c, d) && c.off?.includes(keyOf(d)) : meets(c, d)));
    let when = day;
    if (!when)
      for (let i = 0; i < 28 && !when; i++) {
        const d = on(now, i);
        if (fits(d).some((c) => i || act === 'back' || minutes(c.to) > at)) when = d;
      }
    const hit = when ? fits(when) : [],
      what = all ? (hit.length === 1 ? hit[0]?.name : 'Every class') : name;
    if (!hit.length)
      return {
        needs:
          act === 'back'
            ? 'It was not cancelled'
            : `${all ? 'No classes' : 'Not'} ${when ? dayWord(when, now) : 'in the next four weeks'}`,
        what: all ? 'Classes' : name,
      };
    return { act, hit, day: when, what };
  }
  m = /^(extra|add)\s+(.+)$/i.exec(text);
  if (!m) return null;
  let { day, rest } = takeDay(m[2], now),
    room = '',
    time = null;
  rest = rest.replace(
    /\s+(?:in|at|room)\s+((?:room\s+)?[a-z]{0,4}\s?-?\d*[a-z]*\s?-?\d{2,4}[a-z]?|lab\s?\d+)$/i,
    (all, r) => {
      if (/^\d{1,2}$|^\d{1,2}\s*[ap]m$/i.test(r)) return all;
      room = r.replace(/^[a-z]{2,4}(?=\s?-?\d)/i, (x) => (/room/i.test(x) ? x : x.toUpperCase()));
      return '';
    },
  );
  const T = '\\d{1,2}(?:[:.]\\d{2})?\\s*(?:[ap]m)?';
  rest = ` ${rest} `
    .replace(
      new RegExp(
        `\\s(?:(?:at|from)\\s+(${T}(?:\\s*(?:-|–|to)\\s*${T})?)|(${T}\\s*(?:-|–|to)\\s*${T})|(\\d{1,2}(?:[:.]\\d{2})?\\s*[ap]m|\\d{1,2}:\\d{2}))(?=\\s)`,
        'i',
      ),
      (all, a, b, c) => {
        const s = a || b || c,
          got = timesIn(/^\d{1,2}$/.test(s.trim()) ? `${s.trim()}:00` : s);
        if (!got.length) return all;
        if (got.length > 1 && got[1] - got[0] > 240 && got[0] < 720 && /pm\s*$/i.test(s) && !/[ap]m.*[ap]m/i.test(s))
          got[0] += 720; // 9-10pm
        time = got;
        return ' ';
      },
    )
    .replace(/\s+/g, ' ')
    .trim();
  const name = classNamed(rest, items),
    about = /\b(class|lab|lecture|tutorial)\b/i.test(rest) || /^(class|lab|lecture|tutorial)$/i.test(rest);
  if (!name && !(about && (time || day))) return null;
  if (/^add$/i.test(m[1]) && !time && !day) return null; // "add ds" could be anything
  const what =
    name ||
    capital(`${/^extra$/i.test(m[1]) && /^(class|lab|lecture|tutorial)$/i.test(rest) ? 'extra ' : ''}${rest}`).slice(
      0,
      50,
    );
  if (!time) return { needs: 'Add a time, such as 4pm or 4-5pm', what };
  const like = items.find((c) => c.name === name),
    long = like ? minutes(like.to) - minutes(like.from) : 60;
  const from = time[0],
    to = Math.min(1439, time[1] > from ? time[1] : from + long);
  if (!day) day = on(now, from > now.getHours() * 60 + now.getMinutes() ? 0 : 1);
  return { act: 'add', day, what, from: clockOf(from), to: clockOf(to), room: room || like?.room || '' };
}

// "open ds", "open ds notes" (its folder only), "open ds link" (its link only). Gives { name, kind }, or null.
export function readOpen(text, items) {
  const m = /^open\s+(.+)$/i.exec(text);
  if (!m) return null;
  const whole = classNamed(m[1], items);
  if (whole) return { name: whole, kind: '' };
  const part = /^(.+?)\s+(?:(folder|notes|files|slides)|link|page|site|teams|classroom)$/i.exec(m[1]),
    name = part && classNamed(part[1], items);
  return name ? { name, kind: part[2] ? 'folder' : 'link' } : null;
}

/* ---------- the laptop ---------- */
// "volume 30", "mute", "brightness up", "turn off wifi", "bluetooth on", "lock", "sleep". Gives { what, to } or null.
export function readControl(text) {
  const t = text
    .toLowerCase()
    .replace(/[%.!]+$/, '')
    .replace(/\bwi-?\s?fi\b/g, 'wifi')
    .replace(/\s+/g, ' ')
    .trim();
  let m = /^(?:set (?:the )?)?(volume|vol|sound|brightness)(?: to)? (\d{1,3})$/.exec(t);
  if (m) return +m[2] <= 100 ? { what: m[1] === 'brightness' ? 'brightness' : 'volume', to: String(+m[2]) } : null;
  m =
    /^(?:turn )?(?:the )?(volume|vol|sound|brightness) (up|down|max|full)$/.exec(t) ||
    /^turn (up|down) (?:the )?(volume|vol|sound|brightness)$/.exec(t);
  if (m) {
    const [a, b] = /^(up|down)$/.test(m[1]) ? [m[2], m[1]] : [m[1], m[2]];
    return {
      what: a === 'brightness' ? 'brightness' : 'volume',
      to: b === 'up' ? '+10' : b === 'down' ? '-10' : '100',
    };
  }
  if (/^(mute|unmute)$/.test(t)) return { what: 'mute', to: t === 'mute' ? 'on' : 'off' };
  m =
    /^(?:turn |switch )?(?:the )?(wifi|bluetooth) (on|off)$/.exec(t) ||
    /^(?:turn|switch) (on|off) (?:the )?(wifi|bluetooth)$/.exec(t);
  if (m) return /^o/.test(m[1]) ? { what: m[2], to: m[1] } : { what: m[1], to: m[2] };
  m = /^(lock|sleep)(?: (?:the |my )?(?:laptop|pc|computer|screen))?$/.exec(t);
  return m ? { what: m[1] } : null;
}
const LAPTOP = { volume: 'Volume', brightness: 'Brightness', mute: 'Sound', wifi: 'Wi-Fi', bluetooth: 'Bluetooth' };
const isNow = (what, v) =>
  what === 'mute'
    ? v === 'on'
      ? 'Sound is off'
      : 'Sound is on'
    : `${LAPTOP[what]} ${typeof v === 'number' ? `${v}%` : v}`;
function controlLine(c, desk) {
  const icon = ICON[c.what === 'mute' ? 'volume' : c.what],
    step = /^[+-]/.test(c.to || '');
  if (c.what === 'lock' || c.what === 'sleep')
    return {
      icon,
      title: c.what === 'lock' ? 'Lock the laptop' : 'Put the laptop to sleep',
      detail: '',
      sure: true,
      verb: c.what === 'lock' ? 'lock it' : 'make it sleep',
      run: async () => {
        const r = await desk.control(c);
        return { icon, title: r.error || (c.what === 'lock' ? 'Locked' : 'Going to sleep'), detail: '' };
      },
    };
  return {
    icon,
    title:
      c.what === 'mute'
        ? c.to === 'on'
          ? 'Mute the sound'
          : 'Turn the sound back on'
        : step
          ? `${LAPTOP[c.what]} ${c.to[0] === '+' ? 'up' : 'down'}`
          : isNow(c.what, /^\d/.test(c.to) ? +c.to : c.to),
    detail: c.what === 'wifi' && c.to === 'off' ? 'You will be offline until you type wifi on' : '',
    sure: true,
    verb: 'do it',
    run: async () => {
      const r = await desk.control(c);
      if (r.error) return { icon, title: r.error, detail: '' };
      return {
        icon,
        title: isNow(c.what, r.now),
        detail: r.was === r.now ? 'It already was' : '',
        act:
          r.was === r.now
            ? null
            : {
                label: 'Undo',
                run: async () => {
                  await desk.control({ what: c.what, to: String(r.was) });
                  if (r.muted) desk.control({ what: 'mute', to: 'on' });
                },
              },
      };
    },
  };
}

/* ---------- one line for the search bar ---------- */
const svg = (d) =>
  `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${d}</svg>`;
const ICON = {
  money: svg('<path d="M7 5h10M7 9.500h10M7 5h3.500a4.500 4.500 0 0 1 0 9H7l7 6"/>'),
  bell: svg('<path d="M6 10a6 6 0 0 1 12 0c0 5 2 6 2 6H4s2-1 2-6M10 19.500a2.200 2.200 0 0 0 4 0"/>'),
  timer: svg('<circle cx="12" cy="13.500" r="7"/><path d="M12 9.500v4l2.500 1.500M9.500 3.500h5"/>'),
  classes: svg('<path d="M3 9l9-4.500L21 9l-9 4.500z"/><path d="M7 11.500V16c3 2 7 2 10 0v-4.500"/>'),
  volume: svg(
    '<path d="M4 9.500v5h3.500L12 18V6L7.500 9.500zM15.500 9a4.500 4.500 0 0 1 0 6M18 6.500a8 8 0 0 1 0 11"/>',
  ),
  brightness: svg(
    '<circle cx="12" cy="12" r="4"/><path d="M12 3v2M12 19v2M3 12h2M19 12h2M5.600 5.600L7 7M17 17l1.400 1.400M5.600 18.400L7 17M17 7l1.400-1.400"/>',
  ),
  wifi: svg(
    '<path d="M3 9.500a13 13 0 0 1 18 0M6 13a8.500 8.500 0 0 1 12 0M9 16.300a4.200 4.200 0 0 1 6 0M12 19.500h.01"/>',
  ),
  bluetooth: svg('<path d="M7 8l10 8-5 4V4l5 4L7 16"/>'),
  lock: svg('<rect x="5.500" y="11" width="13" height="9" rx="2"/><path d="M8.500 11V8a3.500 3.500 0 0 1 7 0v3"/>'),
  sleep: svg('<path d="M19.500 14.500A8 8 0 1 1 9.500 4.500a6.500 6.500 0 0 0 10 10z"/>'),
  dates: svg(
    '<rect x="4" y="5.500" width="16" height="14.500" rx="2.500"/><path d="M4 10h16M8.500 3.500v4M15.500 3.500v4"/>',
  ),
  sum: svg('<path d="M6 9.500h12M6 14.500h12"/>'),
};
export function dayWord(d, now = new Date()) {
  const n = Math.round((on(d, 0) - on(now, 0)) / DAY);
  return n === 0
    ? 'today'
    : n === 1
      ? 'tomorrow'
      : n === -1
        ? 'yesterday'
        : d.toLocaleDateString(undefined, { weekday: 'short', day: 'numeric', month: 'short' });
}

// Gives { icon, title, detail, sure, verb, run } or null. run() gives the line shown afterwards, with a way back.
export function readCommand(raw, desk, now = new Date()) {
  const text = raw.trim();
  if (!text || text.length > 120) return null;
  const timer = desk.timer.get();
  if (/^(stop|cancel|end)\s+(the\s+)?timer$/i.test(text))
    return timer ? stopLine(desk, now) : { icon: ICON.timer, title: 'No timer is running', detail: '', sure: true };
  const t = /^(?:(?:set\s+(?:a\s+)?)?timer(?:\s+for)?\s+(.+)|(.+?)\s+timer)$/i.exec(text),
    ms = t ? readLength(t[1] || t[2]) : 0;
  if (ms >= 1000 && ms <= DAY)
    return {
      icon: ICON.timer,
      title: `Timer for ${sayLength(ms)}`,
      detail: timer ? 'Replaces the one running now' : `Ends at ${desk.time(new Date(+now + ms))}`,
      sure: true,
      verb: 'start it',
      run: () => {
        desk.timer.set({ end: Date.now() + ms, ms });
        return { ...stopLine(desk), said: `Timer set for ${sayLength(ms)}` };
      },
    };
  const c = readControl(text);
  if (c) return controlLine(c, desk);
  const o = readOpen(text, desk.classes.items());
  if (o) {
    const s = spotOf(o.name),
      has = s && (!o.kind || s[o.kind]);
    if (!has)
      return {
        icon: ICON.classes,
        title: o.name,
        detail: `No ${o.kind || 'folder or link'} yet`,
        sure: false,
        verb: 'add one',
        run: () => {
          desk.classes.places();
          return { icon: ICON.classes, title: o.name, detail: 'Add it in the window that opened' };
        },
      };
    return {
      icon: ICON.classes,
      title: `Open ${o.name}`,
      detail: saySpot(s, o.kind),
      sure: true,
      verb: 'open it',
      run: async () => {
        const bad = await openClass(o.name, o.kind);
        return bad
          ? { icon: ICON.classes, title: bad, detail: '', act: { label: 'Fix', run: desk.classes.places } }
          : { icon: ICON.classes, title: `Opened ${o.name}`, detail: saySpot(s, o.kind) };
      },
    };
  }
  const a = readAnswer(text, desk.facts(), now);
  if (a)
    return {
      icon: ICON[a.icon],
      title: a.title,
      detail: a.detail,
      sure: true,
      ...(a.see && {
        verb: 'see more',
        run: () => {
          desk.see(a.see);
          return { icon: ICON[a.icon], title: a.title, detail: a.detail };
        },
      }),
    };
  const k = readClass(text, desk.classes.items(), now);
  if (k?.needs) return { icon: ICON.classes, title: k.what, detail: k.needs, sure: true };
  if (k) {
    const when = dayWord(k.day, now),
      key = keyOf(k.day),
      times = (x) =>
        `${desk.time(on(k.day, 0, ...x.from.split(':').map(Number)))} to ${desk.time(on(k.day, 0, ...x.to.split(':').map(Number)))}`;
    if (k.act === 'add')
      return {
        icon: ICON.classes,
        title: k.what,
        detail: [`${capital(when)}, ${times(k)}`, k.room, holidayOn(k.day)?.name].filter(Boolean).join(', '),
        sure: true,
        verb: 'add the class',
        run: () => {
          const undo = desk.classes.add({ name: k.what, room: k.room, days: [], only: key, from: k.from, to: k.to });
          return {
            icon: ICON.classes,
            title: `${k.what} added`,
            detail: `${capital(when)}, ${times(k)}`,
            act: { label: 'Undo', run: undo },
          };
        },
      };
    const off = k.act === 'cancel';
    return {
      icon: ICON.classes,
      title: `${off ? 'Cancel' : 'Put back'} ${k.what === 'Every class' ? 'every class' : k.what}`,
      detail: `${capital(when)}${k.hit.length === 1 ? `, ${times(k.hit[0])}` : `, ${k.hit.length} classes`}`,
      sure: true,
      verb: off ? 'cancel for that day' : 'put it back',
      run: () => {
        const undo = desk.classes.cancel(k.hit, k.day, off);
        return {
          icon: ICON.classes,
          title: `${k.what} ${off ? (k.hit.length > 1 && k.what === 'Every class' ? 'is cancelled' : 'cancelled') : 'is back on'}`,
          detail: `${capital(when)} only`,
          act: { label: 'Undo', run: undo },
        };
      },
    };
  }
  const r = readRemind(text, now);
  if (r?.needs) return { icon: ICON.bell, title: r.what || 'Reminder', detail: r.needs, sure: true };
  if (r)
    return {
      icon: ICON.bell,
      title: r.what,
      detail: `${capital(dayWord(r.when, now))} at ${desk.time(r.when)}`,
      sure: true,
      verb: 'set the reminder',
      run: () => {
        const e = {
          id: Math.random().toString(36).slice(2, 10),
          title: r.what,
          date: keyOf(r.when),
          time: `${pad(r.when.getHours())}:${pad(r.when.getMinutes())}`,
          exact: true,
        };
        desk.events.add(e);
        return {
          icon: ICON.bell,
          title: 'Reminder set',
          detail: `${r.what}, ${dayWord(r.when)} at ${desk.time(r.when)}`,
          act: { label: 'Undo', run: () => desk.events.drop(e.id) },
        };
      },
    };
  const sum = readSum(text);
  if (sum != null) {
    const shown = sum.toLocaleString('en-IN', { maximumFractionDigits: Math.abs(sum) < 1 ? 8 : 4 });
    return {
      icon: ICON.sum,
      title: shown,
      detail: '',
      big: true,
      sure: true,
      verb: 'copy it',
      run: async () => {
        try {
          await navigator.clipboard.writeText(String(sum));
          return { icon: ICON.sum, title: shown, detail: 'Copied', big: true };
        } catch {
          return { icon: ICON.sum, title: shown, detail: 'Could not copy', big: true };
        }
      },
    };
  }
  const b = readBuy(text, now);
  if (!b) return null;
  const as = typeKnown(b.what) || 'Other',
    where = `${as}${b.date && b.date !== keyOf(now) ? `, ${dayWord(new Date(...b.date.split('-').map((n, i) => (i === 1 ? n - 1 : +n))), now)}` : ''}`;
  return {
    icon: ICON.money,
    title: `${showMoney(b.amt)} ${b.what}`,
    detail: `Spending, ${where}`,
    sure: b.sure,
    verb: 'add it',
    run: () => {
      const e = addSpend(b);
      return {
        icon: ICON.money,
        title: `Added ${showMoney(b.amt)}`,
        detail: `${b.what}, ${where}`,
        act: { label: 'Undo', run: () => dropSpend(e.id) },
      };
    },
  };
}
export function stopLine(desk, now = new Date()) {
  const t = desk.timer.get();
  return t && t.end > now
    ? {
        icon: ICON.timer,
        title: `${clockLeft(t.end - now)} left`,
        detail: `Ends at ${desk.time(new Date(t.end))}`,
        sure: true,
        verb: 'stop it',
        act: { label: 'Stop', run: () => desk.timer.set(null) },
        run: () => {
          desk.timer.set(null);
          return { icon: ICON.timer, title: 'Timer stopped', detail: '' };
        },
        live: true,
      }
    : null;
}
export const TIP = 'Try <b>120 lunch</b>, <b>timer 25</b> or <b>remind me at 6 to call home</b>';
