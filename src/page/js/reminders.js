// Works out which reminders are due in the next week. Desk.exe shows them, so they arrive on time
// even while another window covers the desktop and this page is resting.
export const DEFAULTS = { events: true, classes: true, days: true, early: 10 };
const MIN = 60000;

const midnight = (d, n = 0) => new Date(d.getFullYear(), d.getMonth(), d.getDate() + n);
const clockOn = (d, hm) => { const [h, m] = hm.split(':').map(Number); return new Date(d.getFullYear(), d.getMonth(), d.getDate(), h, m); };

// events: { title, start, end, allDay, loc }, classes: { name, room, days, from, to }
// Gives { at, start, until, title, note, allDay }: shown from `at`, and still worth showing late up to `until`.
export function dueSoon({ events = [], classes = [], settings = {}, now = new Date(), fmt }) {
  const s = { ...DEFAULTS, ...settings }, early = s.early * MIN, end = midnight(now, 8), out = new Map();
  const add = (r) => { if (r.until > now && r.start < end) out.set(`${+r.start}|${r.title.trim().toLowerCase()}`, { ...r, at: +r.at, start: +r.start, until: +r.until }); };
  const range = (a, b) => fmt(a) + (b ? ` to ${fmt(b)}` : '');
  const timed = (start, stop, title, place) => add({ at: start - early, start, until: +start + 5 * MIN, title, note: [range(start, stop), place].filter(Boolean).join(', '), allDay: false });
  for (const e of events) {
    if (!e.allDay) { if (s.events) timed(e.start, e.end, e.title, e.loc); } else if (s.days) {
      const d = midnight(e.start);
      add({ at: new Date(d.getFullYear(), d.getMonth(), d.getDate(), 9), start: d, until: midnight(d, 1), title: e.title, note: e.note || 'All day', allDay: true });
    }
  }
  if (s.classes) for (let i = 0; i < 8; i++) {
    const d = midnight(now, i);
    for (const c of classes) if (c.days.includes(d.getDay())) timed(clockOn(d, c.from), clockOn(d, c.to), c.name, c.room);
  }
  return [...out.values()].sort((a, b) => a.at - b.at).slice(0, 300);
}

// Keeps Desk.exe's list current: after every change, and once a minute as time moves on.
export function startReminders({ own, feedUrl, loadFeed, classes, settings, fmt }) {
  let feed = [], url = null, read = 0, sent = '';
  const send = () => {
    const list = dueSoon({ events: [...own(), ...feed], classes: classes(), settings: settings(), fmt }), text = JSON.stringify(list);
    if (text !== sent) { sent = text; window.desk.send('reminders', list); }
  };
  const update = async () => {
    send();
    const u = feedUrl();
    if (u !== url) { url = u; feed = []; read = 0; send(); }
    if (!u || Date.now() - read < 15 * MIN) return;
    read = Date.now();
    try { const got = await loadFeed(u); if (u === url) { feed = got; send(); } } catch { read = Date.now() - 13 * MIN; } // no connection: keep the last list, try again in two minutes
  };
  document.addEventListener('desk-calendar', update);
  setInterval(update, MIN);
  update();
  return update;
}
