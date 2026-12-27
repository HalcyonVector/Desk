// One calendar, shown two ways: as a widget, and as the panel that opens from the Calendar icon in the dock.
// It holds what you type here, your Google Calendar if you connect it, and the dates in your Countdown widgets.
import { extraWidgets, loadEvents, onDay } from './widgets-more.js';
import { fmtTime } from './timefmt.js';

const pad = (n) => String(n).padStart(2, '0');
const keyOf = (d) => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
const dateOf = (k) => {
  const [y, m, d] = k.split('-').map(Number);
  return new Date(y, m - 1, d);
};
const plus = (d, n) => new Date(d.getFullYear(), d.getMonth(), d.getDate() + n);
const el = (tag, cls = '', text) => {
  const e = document.createElement(tag);
  if (cls) e.className = cls;
  if (text != null) e.textContent = text;
  return e;
};
const long = (d, year) =>
  d.toLocaleDateString(undefined, { weekday: 'long', day: 'numeric', month: 'long', ...(year && { year: 'numeric' }) });
const changed = () => document.dispatchEvent(new Event('desk-calendar'));

// "Dentist 4pm", "Lab 14:00", "Study 5-6:30pm": pulls the time out, the rest is the title.
export function readEntry(text) {
  const t = text.trim().replace(/\s+/g, ' ');
  for (const m of t.matchAll(
    /(?:\b(?:at|from)\s+)?\b(\d{1,2})(?::(\d{2}))?\s*(am|pm)?(?:\s*(?:-|–|to)\s*(\d{1,2})(?::(\d{2}))?\s*(am|pm)?)?\b/gi,
  )) {
    const [all, h1, m1, a1, h2, m2, a2] = m;
    if (!(a1 || a2 || m1 || m2)) continue; // a bare number is part of the title
    const read = (h, min, half) => {
      let x = +h;
      const half2 = half?.toLowerCase();
      if (half2 && (x < 1 || x > 12)) return null;
      if (half2 === 'pm' && x < 12) x += 12;
      if (half2 === 'am' && x === 12) x = 0;
      return x > 23 || +(min || 0) > 59 ? null : x * 60 + +(min || 0);
    };
    let from = read(h1, m1, a1 || a2),
      to = h2 ? read(h2, m2, a2 || a1) : null;
    if (from == null || (h2 && to == null)) continue;
    if (to != null && !a1 && a2 && from >= to) from = read(h1, m1, 'am'); // 11-1pm
    if (to != null && to <= from) to = null;
    const hm = (x) => `${pad(Math.floor(x / 60))}:${pad(x % 60)}`;
    return {
      title: (t.slice(0, m.index) + t.slice(m.index + all.length)).replace(/\s+/g, ' ').trim() || 'Event',
      time: hm(from),
      ...(to != null && { end: hm(to) }),
    };
  }
  return { title: t };
}

const clockOn = (key, hm) => {
  const d = dateOf(key),
    [h, m] = hm.split(':');
  d.setHours(+h, +m);
  return d;
};
export function ownEvents() {
  const mine = window.desk.calendar().events.map((e) => ({
    id: e.id,
    kind: 'mine',
    title: e.title,
    allDay: !e.time,
    start: e.time ? clockOn(e.date, e.time) : dateOf(e.date),
    end: e.end ? clockOn(e.date, e.end) : null,
    exact: e.exact,
  }));
  const free = window.desk
    .holidays()
    .map((h) => ({
      kind: 'free',
      title: h.name,
      allDay: true,
      start: dateOf(h.from),
      end: plus(dateOf(h.to), 1),
      note: h.off ? 'No classes' : 'All day',
    }));
  const due = window.desk
    .countdowns()
    .map((i) => ({
      kind: 'due',
      title: i.name,
      allDay: true,
      start: dateOf(i.date),
      end: null,
      note: 'From Countdown',
    }));
  return [...free, ...due, ...mine];
}

// size: '2x2', '4x2', '4x4' or 'panel'
export function mountCalendar(box, { size, day = new Date(), openPanel, close }) {
  const small = size === '2x2';
  let sel = plus(day, 0),
    month = new Date(sel.getFullYear(), sel.getMonth(), 1),
    google = [],
    failed = false,
    today = keyOf(new Date());
  const root = el('div', `cl cl-${size === 'panel' ? 'full' : size}`);
  root.innerHTML = small
    ? '<button type="button" class="cl-big"><b></b><span><strong></strong><small></small></span></button><div class="cl-grid cl-week"></div><button type="button" class="cl-next"></button>'
    : `<section class="cl-left"><header><h2></h2><button type="button" class="cl-today">Today</button><button type="button" class="cl-step" data-n="-1" aria-label="Previous month">‹</button><button type="button" class="cl-step" data-n="1" aria-label="Next month">›</button></header><div class="cl-grid"></div></section>
       <section class="cl-right"><h3></h3><ul class="cl-list"></ul><form class="cl-add"><input class="w-input" type="text" name="event" maxlength="80" autocomplete="off"><button type="submit" aria-label="Add event">+</button></form><p class="cl-foot"></p></section>`;
  box.replaceChildren(root);
  const $ = (s) => root.querySelector(s),
    grid = $('.cl-grid');
  const all = () => [...ownEvents(), ...google];
  const on = (list, d) => list.filter((e) => onDay(e, d)).sort((a, b) => b.allDay - a.allDay || a.start - b.start);
  const when = (e) => (e.allDay ? 'All day' : fmtTime(e.start) + (e.end ? ` to ${fmtTime(e.end)}` : ''));

  function pick(d, focus) {
    sel = d;
    month = new Date(d.getFullYear(), d.getMonth(), 1);
    draw();
    if (focus) grid.querySelector('[aria-pressed="true"]')?.focus();
  }
  function cell(list, d, out) {
    const k = keyOf(d),
      got = on(list, d),
      b = el('button', `cl-d${out ? ' out' : ''}${k === today ? ' now' : ''}`),
      n = el('span', '', String(d.getDate())),
      dots = el('i');
    b.type = 'button';
    b.tabIndex = k === keyOf(sel) ? 0 : -1;
    b.setAttribute('aria-pressed', String(k === keyOf(sel)));
    b.setAttribute('aria-label', long(d) + (got.length ? `, ${got.length} event${got.length === 1 ? '' : 's'}` : ''));
    dots.setAttribute('aria-hidden', 'true');
    for (const e of got.slice(0, 3)) dots.append(el('em', e.kind || 'google'));
    b.append(n, dots);
    b.addEventListener('click', () => (small ? openPanel(d) : pick(d, true)));
    return b;
  }
  function drawGrid(list) {
    const week = small ? plus(sel, -((sel.getDay() + 6) % 7)) : plus(month, -((month.getDay() + 6) % 7));
    const cells = small
      ? 7
      : Math.ceil((((month.getDay() + 6) % 7) + new Date(month.getFullYear(), month.getMonth() + 1, 0).getDate()) / 7) *
        7;
    grid.replaceChildren(
      ...[0, 1, 2, 3, 4, 5, 6].map((i) => {
        const s = el(
          'span',
          'cl-l',
          plus(week, i).toLocaleDateString(undefined, { weekday: small || size !== 'panel' ? 'narrow' : 'short' }),
        );
        s.setAttribute('aria-hidden', 'true');
        return s;
      }),
      ...Array.from({ length: cells }, (_, i) => {
        const d = plus(week, i);
        return cell(list, d, !small && d.getMonth() !== month.getMonth());
      }),
    );
  }
  function row(e) {
    const li = el('li', e.kind || 'google'),
      past = !e.allDay && (e.end || e.start) < Date.now() && keyOf(e.start) === today;
    if (past) li.classList.add('past');
    const text = e.kind
      ? el('span', 'cl-ev')
      : Object.assign(el('a', 'cl-ev'), {
          href: /^https:/.test(e.url)
            ? e.url
            : 'https://calendar.google.com/calendar/r/day/' + keyOf(sel).split('-').map(Number).join('/'),
          target: '_blank',
          rel: 'noopener noreferrer',
        });
    text.append(el('b', '', e.title), el('small', '', [when(e), e.loc || e.note].filter(Boolean).join(', ')));
    li.append(text);
    if (e.kind === 'mine') {
      const x = el('button', 'cl-x', '×');
      x.type = 'button';
      x.setAttribute('aria-label', `Remove ${e.title}`);
      x.addEventListener('click', () => {
        if (!x.classList.contains('sure')) {
          x.classList.add('sure');
          x.textContent = 'Remove';
          return;
        }
        const c = window.desk.calendar();
        c.events = c.events.filter((o) => o.id !== e.id);
        window.desk.saveCalendar();
        changed();
        $('input').focus();
      });
      x.addEventListener('blur', () => {
        x.classList.remove('sure');
        x.textContent = '×';
      });
      li.append(x);
    }
    return li;
  }
  function draw() {
    const list = all();
    drawGrid(list);
    if (small) {
      const now = new Date(),
        next = list
          .filter((e) => (e.allDay ? keyOf(e.start) >= today : e.start > now) && e.start < plus(now, 60))
          .sort((a, b) => a.start - b.start)[0];
      $('.cl-big b').textContent = sel.getDate();
      $('.cl-big strong').textContent = sel.toLocaleDateString(undefined, { weekday: 'long' });
      $('.cl-big small').textContent = sel.toLocaleDateString(undefined, { month: 'long' });
      const k = next && keyOf(next.start),
        rel = !next
          ? ''
          : k === today
            ? next.allDay
              ? 'Today'
              : fmtTime(next.start)
            : k === keyOf(plus(now, 1))
              ? 'Tomorrow'
              : next.start.toLocaleDateString(undefined, { weekday: 'short', day: 'numeric', month: 'short' });
      $('.cl-next').replaceChildren(
        ...(next
          ? [el('b', '', next.title), el('small', '', rel)]
          : [el('small', '', 'Nothing coming up. Add something')]),
      );
      $('.cl-next').onclick = () => openPanel(next ? next.start : new Date());
      $('.cl-big').onclick = () => openPanel(new Date());
      return;
    }
    $('h2').textContent = month.toLocaleDateString(undefined, { month: 'long', year: 'numeric' });
    $('.cl-today').hidden = keyOf(sel) === today && month.getMonth() === new Date().getMonth();
    $('h3').textContent = keyOf(sel) === today ? 'Today' : long(sel);
    const items = on(list, sel),
      ul = $('.cl-list');
    ul.replaceChildren(...(items.length ? items.map(row) : [el('li', 'cl-none', 'Nothing planned')]));
    $('input').placeholder = size === '4x2' ? 'Lab 2pm…' : 'Lab 2pm, Study 5-6:30pm…';
    $('input').setAttribute('aria-label', `Add an event on ${long(sel)}`);
    const url = window.desk.calendarUrl(),
      foot = $('.cl-foot');
    if (size === '4x2' || size === '4x4') {
      foot.hidden = (!!url && !failed) || (size === '4x2' && items.length > 0);
    }
    const b = el('button', '', failed ? 'Couldn’t reach Google' : url ? 'Google connected' : 'Connect Google Calendar');
    b.type = 'button';
    b.addEventListener('click', () => openPanel(sel, true));
    foot.replaceChildren(b);
    if (size === 'panel')
      foot.append(
        Object.assign(el('a', '', 'Open website'), {
          href: 'https://calendar.google.com/',
          target: '_blank',
          rel: 'noopener noreferrer',
        }),
      );
    if (size === 'panel') {
      const r = el('button', '', window.desk.reminderText());
      r.type = 'button';
      r.addEventListener('click', () => {
        closeCalendar();
        window.desk.openSection('reminders');
      });
      foot.append(r);
    }
  }
  async function load() {
    const url = window.desk.calendarUrl();
    try {
      google = url ? await loadEvents(url) : [];
      failed = false;
    } catch {
      failed = true;
    }
    if (root.isConnected && !root.querySelector('.sure')) draw();
  }

  if (!small) {
    root.querySelectorAll('.cl-step').forEach((b) =>
      b.addEventListener('click', () => {
        month = new Date(month.getFullYear(), month.getMonth() + +b.dataset.n, 1);
        sel =
          month.getMonth() === new Date().getMonth() && month.getFullYear() === new Date().getFullYear()
            ? plus(new Date(), 0)
            : month;
        draw();
      }),
    );
    $('.cl-today').addEventListener('click', () => pick(plus(new Date(), 0), true));
    grid.addEventListener('keydown', (e) => {
      const n = { ArrowLeft: -1, ArrowRight: 1, ArrowUp: -7, ArrowDown: 7 }[e.key];
      if (n) {
        e.preventDefault();
        e.stopPropagation();
        pick(plus(sel, n), true);
      }
    });
    $('form').addEventListener('submit', (e) => {
      e.preventDefault();
      const i = $('input');
      if (!i.value.trim()) return i.focus();
      window.desk
        .calendar()
        .events.push({ id: Math.random().toString(36).slice(2, 10), date: keyOf(sel), ...readEntry(i.value) });
      i.value = '';
      window.desk.saveCalendar();
      changed();
      i.focus();
    });
  }
  const refresh = () => {
    if (!root.isConnected) return stop();
    load();
  };
  const minute = () => {
    if (!root.isConnected) return stop();
    if (document.hidden || root.querySelector('.sure')) return;
    const k = keyOf(new Date());
    if (k !== today) {
      const follow = keyOf(sel) === today;
      today = k;
      if (follow) {
        sel = plus(new Date(), 0);
        month = new Date(sel.getFullYear(), sel.getMonth(), 1);
      }
    }
    if (!root.contains(document.activeElement)) load(); // the feed itself is read again every 10 minutes at most
  };
  const timer = setInterval(minute, 60000);
  const stop = () => {
    clearInterval(timer);
    document.removeEventListener('desk-calendar', refresh);
  };
  document.addEventListener('desk-calendar', refresh);
  draw();
  load();
  return { focus: () => grid.querySelector('[aria-pressed="true"]')?.focus() };
}

/* ---------- the panel ---------- */
let panel, opener;
export function closeCalendar() {
  if (!panel) return;
  panel.remove();
  panel = null;
  opener?.setAttribute('aria-expanded', 'false');
  if (opener?.isConnected) opener.focus({ preventScroll: true });
}
export function openCalendar(from, day = new Date(), connect = false) {
  const again = panel && opener === from && from;
  if (panel) {
    panel.remove();
    panel = null;
  }
  if (again && !connect) return closeCalendar();
  opener = from || null;
  opener?.setAttribute('aria-expanded', 'true');
  panel = el('div', 'cl-panel');
  panel.setAttribute('role', 'dialog');
  panel.setAttribute('aria-label', 'Calendar');
  const box = el('div');
  panel.append(box);
  document.body.append(panel);
  const reopen = (d, c) => {
    if (c) setup();
    else show(d);
  };
  const show = (d) => {
    panel.classList.remove('cl-setup');
    const c = mountCalendar(box, { size: 'panel', day: d, openPanel: reopen });
    c.focus();
  };
  const setup = () => {
    panel.classList.add('cl-setup');
    const head = el('h2', '', 'Connect Google Calendar'),
      body = el('div', 'w-connect');
    box.replaceChildren(head, body);
    const c = window.desk.calendar(),
      data = { url: window.desk.calendarUrl() };
    extraWidgets.agenda.connect.render(
      body,
      { data },
      {
        close: () => show(day),
        done: () => {
          c.url = data.url || '';
          window.desk.saveCalendar();
          show(day);
          changed();
        },
      },
    );
  };
  if (connect) setup();
  else show(day);
  const r = from?.getBoundingClientRect(),
    w = panel.offsetWidth,
    bottom = document.querySelector('#dock').getBoundingClientRect().top;
  panel.style.left = `${Math.max(12, Math.min(innerWidth - w - 12, r ? r.left + r.width / 2 - w / 2 : (innerWidth - w) / 2))}px`;
  panel.style.bottom = `${innerHeight - bottom + 12}px`;
}
document.addEventListener('pointerdown', (e) => {
  if (panel && !panel.contains(e.target) && !opener?.contains(e.target)) {
    opener = null;
    closeCalendar();
  }
});
document.addEventListener(
  'keydown',
  (e) => {
    if (e.key === 'Escape' && panel) {
      e.stopPropagation();
      closeCalendar();
    }
  },
  true,
);

const icon =
  '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="4" y="5" width="16" height="15" rx="3"/><path d="M4 10h16M8.500 3v4M15.500 3v4"/></svg>';
export const calendarWidget = {
  name: 'Calendar',
  icon,
  hideName: true,
  description: 'The month and your plans. Type events in, or connect Google Calendar.',
  size: '4x2',
  sizes: ['2x2', '4x2', '4x4'],
  create: () => ({}),
  mount(body, w, api) {
    // Days marked in the first calendar become events, so nothing is lost.
    const marks = Object.keys(w.data.marks || {});
    if (marks.length) {
      window.desk.calendar().events.push(...marks.map((date) => ({ id: 'mark' + date, date, title: 'Marked day' })));
      delete w.data.marks;
      api.save();
      window.desk.saveCalendar();
    }
    mountCalendar(body, { size: w.size, openPanel: (d, connect) => openCalendar(null, d, connect) });
  },
  settings: () => [
    {
      actions: [
        {
          label: window.desk.calendarUrl() ? 'Change Google Calendar' : 'Connect Google Calendar',
          run: () => openCalendar(null, new Date(), true),
        },
      ],
    },
  ],
};
