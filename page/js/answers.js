// Questions typed in the search bar, answered from what is already saved in Desk: classes, attendance, spending and dates.
// readAnswer() gives { icon, title, detail, see } or null when the text is not a question Desk can answer, so it stays a search.
import { keyOf, meets, holidayOn, timesIn } from './classes.js';
import { tally, standing, sayStanding } from './attendance.js';
import { tally as spendBy, budgetFor, showMoney } from './money.js';
import { takeDay, classNamed, dayWord } from './commands.js';

const mins = (t) => {
  const [h, m] = t.split(':').map(Number);
  return h * 60 + m;
};
const day = (d, n = 0) => new Date(d.getFullYear(), d.getMonth(), d.getDate() + n);
const away = (d, now) => Math.round((day(d) - day(now)) / 86400000);
const capital = (t) => (t ? t[0].toUpperCase() + t.slice(1) : t);
const plain = (t) =>
  t
    .toLowerCase()
    .replace(/[^\p{L}\p{N}]+/gu, ' ')
    .trim();
const total = (list) => Math.round(list.reduce((a, e) => a + e.amt, 0) * 100) / 100;
const span = (m) =>
  [Math.floor(m / 60) && `${Math.floor(m / 60)} h`, m % 60 && `${m % 60} min`].filter(Boolean).join(' ');
const listed = (all, most = 4) =>
  all.slice(0, most).join(', ') + (all.length > most ? ` and ${all.length - most} more` : '');
const inDays = (n) => (n === 0 ? 'today' : n === 1 ? 'tomorrow' : `in ${n} days`);
const EXAM = /\b(exams?|examinations?|sessionals?|mid ?sems?|end ?sems?|mid ?terms?|tests?|quiz(zes)?|vivas?)\b/i;

// data: { items, sheets (each timetable's data), events, book, time (writes a clock time) }
export function readAnswer(raw, given, now = new Date()) {
  // The same timetable can be in both modes, so a class on the same day and time counts once.
  const same = (c) => `${c.name.trim().toLowerCase()}|${c.from}|${c.only || [...c.days].sort()}|${c.off || ''}`;
  const data = { ...given, items: [...new Map(given.items.map((c) => [same(c), c])).values()] };
  const text = raw
    .trim()
    .toLowerCase()
    .replace(/[’‘]/g, "'")
    .replace(/[?.!]+$/, '')
    .replace(/\s+/g, ' ')
    .trim();
  return classes(text, data, now) || attendance(text, data) || spending(text, data, now) || dates(text, data, now);
}

/* ---------- classes and free time ---------- */
function classes(text, { items, events, time }, now) {
  const clock = (m) => time(new Date(now.getFullYear(), now.getMonth(), now.getDate(), 0, m)),
    at = now.getHours() * 60 + now.getMinutes();
  const on = (d) => items.filter((c) => meets(c, d)).sort((a, b) => mins(a.from) - mins(b.from));
  const next = (fits) => {
    for (let i = 0; i < 28; i++) {
      const d = day(now, i),
        c = on(d).find((x) => fits(x) && (i || mins(x.to) > at));
      if (c) return { c, d, i };
    }
    return null;
  };
  const when = ({ c, d, i }) =>
    !i && mins(c.from) <= at
      ? `Now, until ${clock(mins(c.to))}`
      : !i && mins(c.from) - at < 60
        ? `In ${span(mins(c.from) - at)}`
        : `${capital(i > 1 && i < 7 ? d.toLocaleDateString('en-GB', { weekday: 'long' }) : dayWord(d, now))} at ${clock(mins(c.from))}`;
  const icon = 'classes';
  let m;
  if (
    items.length &&
    /^(?:(?:what's |what is |when's |when is |where's |where is )?(?:my |the )?next (?:class|lecture)|what's next|what is next)$/.test(
      text,
    )
  ) {
    const n = next(() => true);
    if (!n) return { icon, title: 'No classes', detail: 'In the next four weeks' };
    return { icon, title: n.c.name, detail: [when(n), n.c.room].filter(Boolean).join(', ') };
  }
  m = /^(?:when's|when is|when do i have|when's my|how long (?:till|until)|next) (.+)$/.exec(text);
  const where = /^(?:where's|where is) (.+)$/.exec(text) || /^(.+) room$/.exec(text),
    name = (m || where) && classNamed((m || where)[1].replace(/^next /, ''), items);
  if (name) {
    const n = next((c) => c.name === name);
    if (!n) return { icon, title: name, detail: 'Not in the next four weeks' };
    return where
      ? {
          icon,
          title: n.c.room || 'No room saved',
          detail: `${name}, ${when(n)
            .replace(/^[A-Z]/, (x) => x.toLowerCase())
            .replace(/^(mon|tues|wednes|thurs|fri|satur|sun)/, capital)}`,
        }
      : { icon, title: when(n), detail: [name, n.c.room].filter(Boolean).join(', ') };
  }
  // A day's classes
  m =
    /^(?:do i have |any |what |my |what's my |how many )*(?:class(?:es)?|lectures?|timetable|schedule)(?: do i have)? (.+)$/.exec(
      text,
    ) ||
    /^what do i have (.+)$/.exec(text) ||
    /^(.+?) (?:class(?:es)?|timetable|schedule)$/.exec(text);
  if (m && items.length) {
    const got = takeDay(m[1], now);
    if (got.day && !got.rest) {
      const list = on(got.day),
        off = holidayOn(got.day),
        say = capital(dayWord(got.day, now));
      if (!list.length) return { icon, title: 'No classes', detail: off ? `${say}, ${off.name}` : say };
      return {
        icon,
        title: `${list.length} ${list.length === 1 ? 'class' : 'classes'}`,
        detail: `${say}, ${clock(mins(list[0].from))} to ${clock(Math.max(...list.map((c) => mins(c.to))))}: ${listed(list.map((c) => c.name))}`,
      };
    }
  }
  // Free time, with events that have a time counted too
  m = /^(?:when )?(?:am i |i'm )?(free|busy)(?: on)? (.+)$/.exec(text);
  if (!m || !(items.length || events.length)) return null;
  let { day: d, rest } = takeDay(m[2], now),
    t = null;
  if (rest) {
    const got = timesIn(rest.replace(/^(at|from) /, '').replace(/^(\d{1,2})$/, '$1:00'));
    if (!got.length || !/^(?:at |from )?\d/.test(rest)) return null;
    t = got;
  }
  if (!d) d = day(now, t && t[0] <= at ? 1 : 0);
  const say = capital(dayWord(d, now)),
    start = +day(d),
    end = +day(d, 1);
  const busy = [
    ...on(d).map((c) => ({ name: c.name, a: mins(c.from), b: mins(c.to) })),
    ...events
      .filter((e) => !e.allDay && !e.exact && +e.start < end && +(e.end || +e.start + 36e5) > start)
      .map((e) => ({
        name: e.title,
        a: Math.max(0, (e.start - start) / 6e4),
        b: Math.min(1440, ((e.end || +e.start + 36e5) - start) / 6e4),
      })),
  ].sort((a, b) => a.a - b.a);
  if (t) {
    const b = t[1] > t[0] ? t[1] : t[0] + 1,
      hit = busy.filter((x) => x.a < b && x.b > t[0]);
    if (hit.length)
      return {
        icon,
        title: `Busy until ${clock(Math.max(...hit.map((x) => x.b)))}`,
        detail: `${say}, ${listed(hit.map((x) => x.name))}`,
      };
    const then = busy.find((x) => x.a >= b);
    return {
      icon,
      title: `Free at ${clock(t[0])}`,
      detail: then ? `${say}, until ${then.name} at ${clock(then.a)}` : `${say}, for the rest of the day`,
    };
  }
  const left = busy.filter((x) => away(d, now) || x.b > at);
  if (!left.length)
    return {
      icon,
      title: away(d, now) ? 'Free all day' : 'Free for the rest of today',
      detail: [away(d, now) && say, holidayOn(d)?.name].filter(Boolean).join(', '),
    };
  const gaps = [];
  let last = 0;
  for (const x of left) {
    if (last && x.a - last >= 30) gaps.push([last, x.a]);
    last = Math.max(last, x.b);
  }
  return {
    icon,
    title: last >= 1440 ? 'Busy all day' : `Free after ${clock(last)}`,
    detail: [
      `${say}, busy from ${!away(d, now) && left[0].a <= at ? 'now' : clock(left[0].a)}`,
      gaps.length &&
        `also free ${listed(
          gaps.map(([a, b]) => `${clock(a)} to ${clock(b)}`),
          2,
        )}`,
    ]
      .filter(Boolean)
      .join(', '),
  };
}

/* ---------- attendance ---------- */
function attendance(text, { items, sheets }) {
  if (!items.length) return null;
  const icon = 'classes',
    see = 'attendance';
  const skip = /^can i (?:miss|skip|bunk) (.+)$/.exec(text),
    m =
      skip ||
      /^(?:what's |what is |how is |how's )?(?:my )?attendance(?: (?:in|for|of))? (.+)$/.exec(text) ||
      /^(.+) attendance$/.exec(text);
  const best = new Map(); // per subject, from the timetable where most of its classes were answered
  for (const s of sheets)
    for (const x of tally(s))
      if (!best.has(x.id) || x.held > best.get(x.id).held) best.set(x.id, { ...x, st: standing(x, s.need) });
  const all = [...best.values()];
  if (m) {
    const name = classNamed(m[1].replace(/ (today|tomorrow)$/, ''), items);
    if (name) {
      const s = all.find((x) => x.name.toLowerCase() === name.trim().toLowerCase());
      if (!s?.st) return { icon, see, title: name, detail: 'No classes counted yet' };
      if (skip)
        return {
          icon,
          see,
          title: s.st.ok && s.st.miss > 0 ? 'Yes' : 'Better not',
          detail: `${name} is at ${s.st.percent}%, ${sayStanding(s.st)}`,
        };
      return {
        icon,
        see,
        title: `${s.st.percent}%`,
        detail: `${name}, ${s.went} of ${s.held} attended, ${sayStanding(s.st)}`,
      };
    }
  }
  if (!/^(?:(?:what's |what is |how is |how's )?(?:my )?attendance|(?:lowest|worst) attendance)$/.test(text))
    return null;
  const known = all.filter((s) => s.st).sort((a, b) => a.st.percent - b.st.percent),
    low = known.filter((s) => !s.st.ok);
  if (!known.length) return { icon, see, title: 'Attendance', detail: 'No classes counted yet' };
  return low.length
    ? {
        icon,
        see,
        title: `${low.length} below your minimum`,
        detail: listed(low.map((s) => `${s.name} ${s.st.percent}%`)),
      }
    : {
        icon,
        see,
        title: 'All above your minimum',
        detail: `Lowest is ${known[0].name} at ${known[0].st.percent}%, ${sayStanding(known[0].st)}`,
      };
}

/* ---------- spending ---------- */
function spending(text, { book }, now) {
  const entries = book.entries || [],
    icon = 'money',
    see = 'money';
  if (!entries.length && !Object.keys(book.budgets || {}).length) return null;
  const month = keyOf(now).slice(0, 7),
    spentIn = (a, b) => entries.filter((e) => e.date >= keyOf(a) && e.date <= keyOf(b));
  if (
    /^(?:how much (?:money )?(?:is |do i have )?left(?: this month)?|money left|(?:my )?budget(?: left)?|left this month)$/.test(
      text,
    )
  ) {
    const budget = budgetFor(book.budgets || {}, month),
      spent = total(entries.filter((e) => e.date.startsWith(month)));
    if (!budget) return { icon, see, title: `${showMoney(spent)} spent`, detail: 'This month, with no budget set' };
    const left = Math.round((budget - spent) * 100) / 100,
      days = new Date(now.getFullYear(), now.getMonth() + 1, 0).getDate() - now.getDate() + 1;
    return left >= 0
      ? {
          icon,
          see,
          title: `${showMoney(left)} left`,
          detail: `${showMoney(Math.floor(left / days))} a day until the month ends`,
        }
      : { icon, see, title: `${showMoney(-left)} over`, detail: `Of your ${showMoney(budget)} budget this month` };
  }
  const m =
    /^(?:how much (?:have i |did i |i )?(spent|spend)|what (?:have i |did i )(spent|spend)|(spent)|(spending|expenses))(.*)$/.exec(
      text,
    );
  if (!m) return null;
  let rest = ` ${m[5]} `,
    from = null,
    to = day(now),
    said = 'This month';
  const monday = day(now, -((now.getDay() + 6) % 7));
  rest = rest
    .replace(/ (?:in |so far )?(today|yesterday|(?:this|last) (?:week|month)) /, (all, w) => {
      said = capital(w);
      if (w === 'today') from = to;
      else if (w === 'yesterday') from = to = day(now, -1);
      else if (w === 'this week') from = monday;
      else if (w === 'last week') {
        from = day(monday, -7);
        to = day(monday, -1);
      } else if (w === 'this month') from = new Date(now.getFullYear(), now.getMonth(), 1);
      else {
        from = new Date(now.getFullYear(), now.getMonth() - 1, 1);
        to = new Date(now.getFullYear(), now.getMonth(), 0);
      }
      return ' ';
    })
    .trim();
  const asked = !!(m[1] || m[2]),
    about = /^(?:on|for|at) (.+)$/.exec(rest)?.[1];
  if ((rest && !about) || (!from && !about && !asked && !m[4])) return null;
  let list = spentIn(from || new Date(now.getFullYear(), now.getMonth(), 1), to);
  if (about) {
    const t = plain(about),
      known = (e) => e.type.toLowerCase() === t || ` ${plain(e.what)} `.includes(` ${t} `);
    if (!asked && !entries.some(known)) return null;
    list = list.filter(known);
  }
  const top = spendBy(list, about ? 'place' : 'type')[0],
    sum = total(list);
  if (!list.length)
    return { icon, see, title: showMoney(0), detail: `${said}${about ? ` on ${about}` : ', nothing added'}` };
  return {
    icon,
    see,
    title: showMoney(sum),
    detail: [
      `${said}${about ? ` on ${about}` : ''}`,
      !about && top.amt < sum
        ? `most on ${top.name}, ${showMoney(top.amt)}`
        : `${list.length} ${list.length === 1 ? 'purchase' : 'purchases'}`,
    ].join(', '),
  };
}

/* ---------- holidays, exams and other dates ---------- */
function dates(text, { events, time }, now) {
  const icon = 'dates',
    today = day(now),
    stop = (e) => (e.end ? +e.end : e.allDay ? +day(e.start, 1) : +e.start);
  const ahead = events.filter((e) => stop(e) > +(e.allDay ? today : now)).sort((a, b) => a.start - b.start);
  const show = (e, count) => {
    const n = away(e.start, now),
      last = e.end && e.allDay ? day(e.end, -1) : null,
      long = last && +last > +day(e.start),
      short = (d) => d.toLocaleDateString('en-GB', { weekday: 'short', day: 'numeric', month: 'short' });
    const on = short(e.start) + (long ? ` to ${short(last)}` : '') + (e.allDay ? '' : `, ${time(e.start)}`);
    if (n < 0 || (n === 0 && e.allDay))
      return { icon, title: e.title, detail: long && +last > +today ? `On now, until ${short(last)}` : 'Today' };
    return count
      ? { icon, title: n === 0 ? 'Today' : n === 1 ? '1 day' : `${n} days`, detail: `${e.title}, ${on}` }
      : { icon, title: e.title, detail: `${on}, ${inDays(n)}` };
  };
  if (/^(?:(?:what's |what is |when's |when is )?(?:my |the )?next holiday|(?:upcoming |my )?holidays)$/.test(text)) {
    const e = ahead.find((x) => x.kind === 'free' && x.note === 'No classes');
    return e ? show(e) : null;
  }
  if (
    /^(?:(?:what's |what is |when's |when is |when are )?(?:my |the )?(?:next )?(?:exams?|test)|days (?:till|until|to) (?:my |the )?exams?)$/.test(
      text,
    )
  ) {
    const e = ahead.find((x) => EXAM.test(x.title));
    return e ? show(e, /^days/.test(text)) : null;
  }
  let m = /^is (.+?) (?:a )?holiday$/.exec(text);
  if (m) {
    const { day: d, rest } = takeDay(m[1], now);
    if (!d || (rest && rest !== 'it')) return null;
    if (!events.some((x) => x.kind === 'free')) return null;
    const h = holidayOn(d);
    return {
      icon,
      title: h ? 'Yes' : 'No',
      detail: `${capital(dayWord(d, now))}${h ? `, ${h.name}` : ' is not in your saved holidays'}`,
    };
  }
  m =
    /^(?:when's|when is|when are)(?: my| the)? (.+)$/.exec(text) ||
    /^(?:how many )?days (?:till|until|to|left for)(?: my| the)? (.+)$/.exec(text);
  if (!m) return null;
  const t = plain(m[1]);
  if (t.length < 3) return null;
  const fits = (all) => ahead.find((e) => ` ${plain(e.title)}${all ? ' ' : ''}`.includes(` ${t}${all ? ' ' : ''}`)),
    e = fits(true) || (t.length > 4 && fits(false));
  return e ? show(e, /days/.test(text.slice(0, 13))) : null;
}
