// Turns a repeating calendar event into its separate dates, from two months back to about a year ahead.
const DAYS = { SU: 0, MO: 1, TU: 2, WE: 3, TH: 4, FR: 5, SA: 6 };
const DAY = 86400000;

function starts(ev, until, last) {
  const r = Object.fromEntries(ev.rule.split(';').map((x) => x.split('='))),
    s = ev.start,
    out = [];
  const step = Math.max(1, +r.INTERVAL || 1),
    limit = +r.COUNT || Infinity;
  const by = (r.BYDAY || '')
    .split(',')
    .filter(Boolean)
    .map((x) => ({ n: parseInt(x, 10) || 0, d: DAYS[x.slice(-2)] }));
  const monthDays = (r.BYMONTHDAY || '').split(',').filter(Boolean).map(Number);
  const at = (y, m, d) => new Date(y, m, d, s.getHours(), s.getMinutes());
  const inMonth = (y, m) => {
    const len = new Date(y, m + 1, 0).getDate(),
      days = [];
    if (by.length) {
      for (const { n, d } of by) {
        const all = [];
        for (let i = 1; i <= len; i++) if (new Date(y, m, i).getDay() === d) all.push(i);
        if (!n) days.push(...all);
        else {
          const x = all.at(n > 0 ? n - 1 : n);
          if (x) days.push(x);
        }
      }
    } else
      for (const x of monthDays.length ? monthDays : [s.getDate()]) {
        const v = x < 0 ? len + x + 1 : x;
        if (v >= 1 && v <= len) days.push(v);
      }
    return days.sort((a, b) => a - b).map((x) => at(y, m, x));
  };
  let count = 0;
  for (let i = 0; i < 6000; i++) {
    let batch;
    if (r.FREQ === 'DAILY') {
      const x = at(s.getFullYear(), s.getMonth(), s.getDate() + i * step);
      batch = !by.length || by.some((b) => b.d === x.getDay()) ? [x] : [];
      if (x > last) return out;
    } else if (r.FREQ === 'WEEKLY') {
      const monday = s.getDate() - ((s.getDay() + 6) % 7) + i * 7 * step;
      batch = (by.length ? by.map((b) => b.d) : [s.getDay()])
        .map((d) => (d + 6) % 7)
        .sort((a, b) => a - b)
        .map((d) => at(s.getFullYear(), s.getMonth(), monday + d));
      if (at(s.getFullYear(), s.getMonth(), monday) > last) return out;
    } else if (r.FREQ === 'MONTHLY') {
      const m = new Date(s.getFullYear(), s.getMonth() + i * step, 1);
      batch = inMonth(m.getFullYear(), m.getMonth());
      if (m > last) return out;
    } else if (r.FREQ === 'YEARLY') {
      const y = s.getFullYear() + i * step;
      batch = inMonth(y, r.BYMONTH ? +r.BYMONTH.split(',')[0] - 1 : s.getMonth());
      if (new Date(y, 0, 1) > last) return out;
    } else return [s];
    for (const x of batch) {
      if (x < s) continue;
      if (x > until || x > last || ++count > limit) return out;
      out.push(x);
    }
  }
  return out;
}

export function spreadRepeats(events, parseWhen, now = Date.now()) {
  const from = now - 62 * DAY,
    to = new Date(now + 400 * DAY),
    out = [];
  const moved = new Set(events.filter((e) => e.recur).map((e) => `${e.uid}|${+e.recur}`)); // single dates changed on their own
  for (const ev of events) {
    if (ev.off) continue;
    if (!ev.rule || ev.recur) {
      out.push(ev);
      continue;
    }
    const u = (ev.rule.match(/UNTIL=([^;]+)/) || [])[1],
      stop = u && parseWhen('', u);
    const until = stop ? new Date(+stop.date + (stop.allDay ? DAY - 1 : 0)) : new Date(8.64e15);
    const long = ev.end ? ev.end - ev.start : 0,
      skip = new Set((ev.ex || []).map(Number));
    for (const s of starts(ev, until, to)) {
      if (+s + long < from || skip.has(+s) || moved.has(`${ev.uid}|${+s}`)) continue;
      out.push({ ...ev, start: s, end: ev.end ? new Date(+s + long) : null });
    }
  }
  return out;
}
