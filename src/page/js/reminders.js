// Works out which reminders are due in the next week. Desk.exe shows them, so they arrive on time
// even while another window covers the desktop and this page is resting.
import { meets } from './classes.js';

export const DEFAULTS = { events: true, classes: true, days: true, early: 10 };
const MIN = 60000;

const midnight = (d, n = 0) => new Date(d.getFullYear(), d.getMonth(), d.getDate() + n);
const clockOn = (d, hm) => {
  const [h, m] = hm.split(':').map(Number);
  return new Date(d.getFullYear(), d.getMonth(), d.getDate(), h, m);
};

// events: { title, start, end, allDay, loc }, classes: { name, room, days, from, to }
// untilOver: keeps each one until it ends, not only while a late reminder is still worth showing.
// Gives { at, start, until, title, note, allDay }: shown from `at`, and still worth showing late up to `until`.
export function dueSoon({
  events = [],
  classes = [],
  settings = {},
  timer = null,
  now = new Date(),
  fmt,
  untilOver = false,
}) {
  const s = { ...DEFAULTS, ...settings },
    early = s.early * MIN,
    end = midnight(now, 8),
    out = new Map();
  const add = (r) => {
    if (r.until > now && r.start < end)
      out.set(`${+r.start}|${r.title.trim().toLowerCase()}`, { ...r, at: +r.at, start: +r.start, until: +r.until });
  };
  const range = (a, b) => fmt(a) + (b ? ` to ${fmt(b)}` : '');
  const timed = (start, stop, title, place) =>
    add({
      at: start - early,
      start,
      until: untilOver && stop ? stop : +start + 5 * MIN,
      title,
      note: [range(start, stop), place].filter(Boolean).join(', '),
      allDay: false,
    });
  if (timer)
    add({
      at: timer.end,
      start: timer.end,
      until: timer.end + 60 * MIN,
      title: `timer ${timer.end}`,
      say: 'Time is up',
      note: `Your ${timer.said} timer`,
      allDay: false,
    });
  for (const e of events) {
    // Asked for with "remind me": shown at that minute whatever the settings say, and still shown if the laptop was asleep then.
    if (e.exact) {
      add({
        at: e.start,
        start: e.start,
        until: +e.start + (untilOver ? 0 : 12 * 60) * MIN,
        title: e.title,
        say: e.title,
        note: `Reminder for ${fmt(e.start)}`,
        allDay: false,
      });
      continue;
    }
    if (!e.allDay) {
      if (s.events) timed(e.start, e.end, e.title, e.loc);
    } else if (s.days) {
      const d = midnight(e.start);
      add({
        at: new Date(d.getFullYear(), d.getMonth(), d.getDate(), 9),
        start: d,
        until: midnight(d, 1),
        title: e.title,
        note: e.note || 'All day',
        allDay: true,
      });
    }
  }
  if (s.classes)
    for (let i = 0; i < 8; i++) {
      const d = midnight(now, i);
      for (const c of classes) if (meets(c, d)) timed(clockOn(d, c.from), clockOn(d, c.to), c.name, c.room);
    }
  return [...out.values()].sort((a, b) => a.at - b.at).slice(0, 300);
}

// Keeps Desk.exe's list current: after every change, and once a minute as time moves on.
export function startReminders({ own, feedUrl, loadFeed, classes, settings, timer, fmt, tell }) {
  let feed = [],
    url = null,
    read = 0,
    sent = '';
  const send = () => {
    tell?.({ events: [...own(), ...feed], classes: classes(), timer: timer() });
    const list = dueSoon({
        events: [...own(), ...feed],
        classes: classes(),
        settings: settings(),
        timer: timer(),
        fmt,
      }),
      text = JSON.stringify(list);
    if (text !== sent) {
      sent = text;
      window.desk.send('reminders', list);
    }
  };
  const update = async () => {
    send();
    const u = feedUrl();
    if (u !== url) {
      url = u;
      feed = [];
      read = 0;
      send();
    }
    if (!u || Date.now() - read < 15 * MIN) return;
    read = Date.now();
    try {
      const got = await loadFeed(u);
      if (u === url) {
        feed = got;
        send();
      }
    } catch {
      read = Date.now() - 13 * MIN;
    } // no connection: keep the last list, try again in two minutes
  };
  document.addEventListener('desk-calendar', update);
  setInterval(update, MIN);
  update();
  update.events = () => [...own(), ...feed];
  return update;
}
