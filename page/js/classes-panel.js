// The classes panel: change one day (cancel a class, or add one), fill the timetable from a picture,
// see attendance, keep the holidays and exam dates, and give each class a folder and a link.
import { keyOf, planned, findClasses, toItems, holidayOn } from './classes.js';
import { tally, standing, sayStanding, changeDay, NEED } from './attendance.js';
import { findDates } from './dates.js';
import { setSpot, folderName, readLink } from './shortcuts.js';
import { fmtTime } from './timefmt.js';

const el = (tag, cls = '', text) => {
  const e = document.createElement(tag);
  if (cls) e.className = cls;
  if (text != null) e.textContent = text;
  return e;
};
const input = (type, props = {}) => Object.assign(el('input', 'w-input'), { type, autocomplete: 'off', ...props });
const field = (label, i) => {
  const l = el('label', 'dk-field');
  l.append(el('span', '', label), i);
  return l;
};
const button = (cls, text, go) => {
  const b = el('button', cls, text);
  b.type = 'button';
  b.addEventListener('click', go);
  return b;
};
const mins = (t) => {
  const [h, m] = t.split(':').map(Number);
  return h * 60 + m;
};
const clock = (t) => fmtTime(new Date(2026, 0, 1, ...t.split(':').map(Number)));
const uid = () => Math.random().toString(36).slice(2, 10);
const step = (d, n) => new Date(d.getFullYear(), d.getMonth(), d.getDate() + n);
const WEEK = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];
const longDay = (d) => d.toLocaleDateString('en-GB', { weekday: 'long', day: 'numeric', month: 'long' });

let open = null;
// w: the timetable widget. changed(): saves and redraws it. what: 'day', 'file', 'clipboard', 'attendance', 'dates' or 'places'. say: a line to show first in 'places'.
export function openClasses(w, changed, what = 'day', day = new Date(), say = '') {
  open?.();
  const back = document.activeElement,
    veil = el('div', 'cs-veil'),
    box = el('div', 'cs');
  box.setAttribute('role', 'dialog');
  box.setAttribute('aria-modal', 'true');
  box.tabIndex = -1;
  veil.append(box);
  document.body.append(veil);
  const close = () => {
    if (box.contains(document.activeElement)) document.activeElement.blur(); // so a link just typed is kept
    veil.remove();
    document.removeEventListener('keydown', keys, true);
    open = null;
    if (back?.isConnected) back.focus({ preventScroll: true });
  };
  const keys = (e) => {
    if (e.key === 'Escape') {
      e.stopPropagation();
      e.preventDefault();
      return close();
    }
    if (e.key !== 'Tab') return;
    const all = [...box.querySelectorAll('button, input, select')].filter((x) => !x.disabled && x.offsetParent),
      first = all[0],
      last = all.at(-1);
    if (
      e.shiftKey ? document.activeElement === first || document.activeElement === box : document.activeElement === last
    ) {
      e.preventDefault();
      (e.shiftKey ? last : first)?.focus();
    }
  };
  document.addEventListener('keydown', keys, true);
  veil.addEventListener('pointerdown', (e) => {
    e.stopPropagation();
    if (e.target === veil && !box.classList.contains('cs-wide')) close();
  }); // a list being checked is not lost to a stray click
  open = close;
  const save = () => {
    const old = keyOf(step(new Date(), -7));
    w.data.items = w.data.items.filter((c) => !c.only || c.only >= old);
    for (const c of w.data.items)
      if (c.off) {
        c.off = c.off.filter((k) => k >= old);
        if (!c.off.length) delete c.off;
      }
    changed();
  };
  const head = (title, ...rest) => {
    const h = el('header'),
      x = button('cs-x', '×', close);
    x.setAttribute('aria-label', 'Close');
    h.append(el('h2', '', title), ...rest, x);
    box.setAttribute('aria-label', title);
    return h;
  };

  /* ---------- one day ---------- */
  function showDay(say = '', focus = '') {
    box.className = 'cs';
    const key = keyOf(day),
      list = w.data.items.filter((c) => planned(c, day)).sort((a, b) => mins(a.from) - mins(b.from)),
      on = list.filter((c) => !c.off?.includes(key));
    const go = (n) => {
      day = step(day, n);
      showDay('', n < 0 ? 'prev' : 'next');
    };
    const nav = el('div', 'cs-nav');
    for (const [k, name, n, t] of [
      ['prev', 'Day before', -1, '‹'],
      ['next', 'Day after', 1, '›'],
    ]) {
      const b = button('cs-step', t, () => go(n));
      b.setAttribute('aria-label', name);
      b.dataset.f = k;
      nav.append(b);
    }
    const ul = el('ul', 'cs-list');
    for (const c of list) {
      const off = c.off?.includes(key),
        li = el('li', off ? 'off' : ''),
        t = el('span');
      t.append(
        el('b', '', c.name),
        el(
          'small',
          '',
          off
            ? 'Cancelled for this day'
            : [`${clock(c.from)} to ${clock(c.to)}`, c.room, c.only && 'this day only'].filter(Boolean).join(', '),
        ),
      );
      const b = button('cs-act', c.only ? 'Remove' : off ? 'Put back' : 'Cancel', () => {
        if (c.only) w.data.items = w.data.items.filter((x) => x !== c);
        else changeDay([w.data], [c], day, !off);
        save();
        showDay(
          c.only
            ? `${c.name} removed.`
            : off
              ? `${c.name} is back on.`
              : `${c.name} is cancelled. Other weeks stay the same.`,
          c.only ? 'add' : c.id,
        );
      });
      b.setAttribute('aria-label', `${b.textContent} ${c.name}`);
      b.dataset.f = c.id;
      li.append(el('time', '', clock(c.from)), t, b);
      ul.append(li);
    }
    const parts = [head(longDay(day), nav)],
      free = holidayOn(day);
    if (free) {
      const p = el('div', 'cs-free');
      p.append(
        el('p', '', `${free.name}. Weekly classes are off.`),
        button('cs-act', 'Classes are on', () => {
          free.but = [...(free.but || []), key];
          save();
          showDay('Classes are on for this day.', 'next');
        }),
      );
      parts.push(p);
    }
    if (free)
      for (const [i, c] of list.entries())
        if (!c.only) {
          ul.children[i].className = 'off';
          ul.children[i].querySelector('small').textContent = 'Holiday';
          ul.children[i].querySelector('button').remove();
        }
    parts.push(list.length ? ul : el('p', 'cs-none', 'No classes on this day.'));
    const weekly = on.filter((c) => !c.only);
    if (weekly.length > 1 && !free)
      parts.push(
        button('cs-link', 'Cancel every class on this day', () => {
          changeDay([w.data], weekly, day, true);
          save();
          showDay('Every class is cancelled. Other weeks stay the same.', weekly[0].id);
        }),
      );

    const form = el('form', 'cs-add'),
      names = [...new Set(w.data.items.map((c) => c.name))],
      known = el('datalist');
    known.id = 'cs-names';
    for (const n of names) known.append(Object.assign(el('option'), { value: n }));
    const name = input('text', { placeholder: 'Extra lab', maxLength: 50 }),
      room = input('text', { placeholder: 'Optional', maxLength: 30 }),
      from = input('time', { value: '16:00' }),
      to = input('time', { value: '17:00' });
    name.setAttribute('list', 'cs-names');
    name.dataset.f = 'add';
    name.addEventListener('change', () => {
      const c = w.data.items.find((x) => x.name === name.value);
      if (c && !room.value) room.value = c.room || '';
    });
    // Moving the start keeps the length.
    let was = from.value;
    from.addEventListener('change', () => {
      if (!from.value) return;
      const end = Math.min(1439, mins(from.value) + Math.max(5, mins(to.value || '00:00') - mins(was)));
      to.value = `${String(Math.floor(end / 60)).padStart(2, '0')}:${String(end % 60).padStart(2, '0')}`;
      was = from.value;
    });
    const note = el('p', 'cs-say', say);
    note.setAttribute('role', 'status');
    const add = el('button', 'cs-main', 'Add class');
    add.type = 'submit';
    form.append(
      el('h3', '', 'Add a class for this day only'),
      field('Class', name),
      field('Room', room),
      field('Starts', from),
      field('Ends', to),
      known,
    );
    const foot = el('footer');
    foot.append(note, add);
    form.append(foot);
    form.addEventListener('submit', (e) => {
      e.preventDefault();
      const bad = !name.value.trim()
        ? 'Add the class name.'
        : !from.value || !to.value || mins(to.value) <= mins(from.value)
          ? 'The class has to end after it starts.'
          : '';
      if (bad) {
        note.textContent = bad;
        note.classList.add('bad');
        (name.value.trim() ? to : name).focus();
        return;
      }
      w.data.items.push({
        id: uid(),
        name: name.value.trim(),
        room: room.value.trim(),
        days: [],
        only: key,
        from: from.value,
        to: to.value,
      });
      save();
      showDay(`${name.value.trim()} added for this day.`, 'add');
    });
    parts.push(form);
    box.replaceChildren(...parts);
    ((focus && box.querySelector(`[data-f="${focus}"]`)) || box).focus({ preventScroll: true });
  }

  /* ---------- from a picture ---------- */
  let turn = 0;
  async function read(from) {
    const mine = ++turn;
    box.className = 'cs';
    const p = el('p', 'cs-none', from === 'file' ? 'Choose a picture of your timetable.' : 'Reading the picture.');
    p.setAttribute('role', 'status');
    box.replaceChildren(head('Timetable from a picture'), p);
    box.focus({ preventScroll: true });
    const got = await window.desk
      .ask('timetable', 'timetable', from)
      .catch(() => ({ error: 'Desk could not open the picture' }));
    if (!box.isConnected || mine !== turn) return;
    if (got.none === 'file') return close();
    if (got.none)
      return failed(
        'There is no picture to paste. Take a screenshot of the timetable with Windows + Shift + S, then try again.',
      );
    if (got.error) return failed(`${got.error}.`);
    const { classes, why } = findClasses(got.words, got.cells);
    if (!classes.length)
      return failed(
        {
          days: 'No days could be read. The names of the days need to be in the picture, along the top or down the side.',
          times: 'No class times could be read. The row or column with the hours needs to be in the picture.',
        }[why] || 'The days and hours were found, but no classes.',
        got.picture,
      );
    check(classes, got.picture);
  }
  const again = (get = read) => {
    const d = el('div', 'cs-two');
    d.append(
      button('cs-act', 'Choose a picture', () => get('file')),
      button('cs-act', 'Paste a screenshot', () => get('clipboard')),
    );
    return d;
  };
  function failed(text, picture, title = 'Timetable from a picture', get = read) {
    const p = el('p', 'cs-none', text);
    p.setAttribute('role', 'alert');
    const parts = [head(title), p];
    if (picture)
      parts.push(
        Object.assign(el('img', 'cs-seen'), { src: picture, alt: 'The picture that was read' }),
        el('p', 'cs-none', 'A straight, sharp screenshot works better than a photo of a screen or paper.'),
      );
    parts.push(again(get));
    box.replaceChildren(...parts);
    box.querySelector('.cs-act').focus();
  }

  function check(classes, picture) {
    box.className = 'cs cs-wide';
    const had = w.data.items.filter((c) => !c.only).length,
      rows = [];
    const list = el('div', 'cs-check'),
      note = el('p', 'cs-say');
    note.setAttribute('role', 'status');
    const done = button('cs-main', '', () => {
      for (const r of rows) for (const i of [r.name, r.from, r.to]) i.classList.remove('bad');
      const bad = rows
        .map((r) =>
          !r.name.value.trim()
            ? [r.name, 'Every class needs a name.']
            : !r.from.value || !r.to.value || mins(r.to.value) <= mins(r.from.value)
              ? [r.to, 'A class has to end after it starts.']
              : null,
        )
        .find(Boolean);
      if (bad) {
        note.textContent = bad[1];
        note.classList.add('bad');
        bad[0].classList.add('bad');
        bad[0].focus();
        return;
      }
      const fresh = toItems(
        rows.map((r) => ({
          name: r.name.value.trim(),
          room: r.room.value.trim(),
          day: r.day,
          from: r.from.value,
          to: r.to.value,
        })),
        uid,
      );
      w.data.items = [...(replace.checked ? w.data.items.filter((c) => c.only) : w.data.items), ...fresh];
      save();
      day = new Date();
      close();
    });
    const replace = Object.assign(el('input'), { type: 'checkbox', checked: had > 0 });
    const count = () => {
      done.textContent = `Save ${rows.length} ${rows.length === 1 ? 'class' : 'classes'}`;
      done.disabled = !rows.length;
    };
    for (const d of [1, 2, 3, 4, 5, 6, 0]) {
      const of = classes.filter((c) => c.day === d);
      if (!of.length) continue;
      const sec = el('section');
      sec.append(el('h3', '', WEEK[d]));
      for (const c of of) {
        const row = el('div', 'cs-row'),
          at = `on ${WEEK[d]}`,
          name = input('text', { value: c.name, maxLength: 50 }),
          room = input('text', { value: c.room, maxLength: 30, placeholder: 'Room' }),
          from = input('time', { value: c.from }),
          to = input('time', { value: c.to });
        name.setAttribute('aria-label', `Class ${at}`);
        room.setAttribute('aria-label', `Room of ${c.name} ${at}`);
        from.setAttribute('aria-label', `${c.name} starts ${at}`);
        to.setAttribute('aria-label', `${c.name} ends ${at}`);
        const r = { name, room, from, to, day: d, was: c.name };
        name.addEventListener('change', () => {
          // a code turned into a real name is turned everywhere
          const same = rows.filter((x) => x !== r && x.was === r.was && x.name.value === r.was);
          for (const x of same) {
            x.name.value = name.value;
            x.was = name.value;
          }
          r.was = name.value;
          note.classList.remove('bad');
          note.textContent = same.length ? `Also renamed ${same.length} more.` : '';
        });
        const x = button('dk-x', '×', () => {
          const next = row.nextElementSibling || row.previousElementSibling;
          rows.splice(rows.indexOf(r), 1);
          row.remove();
          if (!sec.querySelector('.cs-row')) sec.remove();
          count();
          (next?.querySelector('.dk-x') || done).focus();
        });
        x.setAttribute('aria-label', `Leave out ${c.name} ${at}`);
        x.title = 'Leave out';
        row.append(from, to, name, room, x);
        rows.push(r);
        sec.append(row);
      }
      list.append(sec);
    }
    const seen = el('div', 'cs-pic'),
      img = Object.assign(el('img'), { src: picture, alt: 'Your timetable, to compare with the list' });
    seen.append(img, again());
    const cols = el('div', 'cs-cols');
    cols.append(seen, list);
    const foot = el('footer');
    foot.append(note);
    if (had) {
      const l = el('label', 'cs-keep');
      l.append(replace, `Replace the ${had} ${had === 1 ? 'class' : 'classes'} saved now`);
      foot.append(l);
    }
    foot.append(done);
    count();
    box.replaceChildren(
      head('Check your classes'),
      el(
        'p',
        'cs-none',
        'Compare these with the picture and fix anything that was misread. Renaming a class renames it on every day.',
      ),
      cols,
      foot,
    );
    box.focus({ preventScroll: true });
  }

  /* ---------- attendance ---------- */
  function showAttendance(open = '', focus = '') {
    box.className = 'cs';
    const need = w.data.need ?? NEED,
      all = tally(w.data),
      rank = (s) => (s ? s.percent : 1000);
    const ul = el('ul', 'at-list'),
      keep = box.scrollTop;
    for (const s of all.sort(
      (a, b) => rank(standing(a, need)) - rank(standing(b, need)) || a.name.localeCompare(b.name),
    )) {
      const st = standing(s, need),
        li = el('li', st && !st.ok ? 'low' : ''),
        row = button('at-row', '', () => showAttendance(open === s.id ? '' : s.id, s.id));
      row.dataset.f = s.id;
      row.setAttribute('aria-expanded', String(open === s.id));
      const words = el('span', 'at-words'),
        strip = el('span', 'at-strip');
      words.append(
        el('b', '', s.name),
        el('small', '', st ? `${s.went} of ${s.held} attended, ${sayStanding(st)}` : 'No classes counted yet'),
      );
      strip.setAttribute('aria-hidden', 'true');
      for (const m of s.marks.slice(-28)) strip.append(el('i', m.went ? 'in' : ''));
      if (s.marks.length) words.append(strip);
      row.append(words, el('span', 'at-pc', st ? `${st.percent}%` : ''));
      li.append(row);
      if (open === s.id) {
        const more = el('div', 'at-more'),
          before = w.data.before?.[s.id] || { went: 0, held: 0 };
        const went = input('number', { value: before.went, min: 0, max: 500 }),
          held = input('number', { value: before.held, min: 0, max: 500 }),
          put = () => {
            const h = Math.max(0, Math.min(500, Math.round(+held.value) || 0)),
              g = Math.max(0, Math.min(h, Math.round(+went.value) || 0));
            (w.data.before = w.data.before || {})[s.id] = { went: g, held: h };
            if (!h) delete w.data.before[s.id];
            const next = document.activeElement === went ? 'went' : document.activeElement === held ? 'held' : '';
            save();
            showAttendance(s.id, next || s.id);
          };
        went.dataset.f = 'went';
        held.dataset.f = 'held';
        held.addEventListener('change', put);
        went.addEventListener('change', () => {
          if (+held.value >= +went.value) put();
        });
        const pair = el('div', 'dk-pair');
        pair.append(field('Held before Desk', held), field('Attended of those', went));
        more.append(pair);
        if (s.marks.length) {
          const list = el('ul', 'at-days');
          for (const m of s.marks.slice(-12).reverse()) {
            const d = new Date(`${m.date}T${m.from}`),
              b = button('cs-act' + (m.went ? '' : ' no'), m.went ? 'Went' : 'Missed', () => {
                w.data.marks[m.key] = m.went ? 0 : 1;
                save();
                showAttendance(s.id, m.key);
              });
            b.dataset.f = m.key;
            b.setAttribute('aria-label', `${longDay(d)}: ${m.went ? 'went' : 'missed'}. Change`);
            const l = el('li');
            l.append(
              el(
                'span',
                '',
                `${d.toLocaleDateString('en-GB', { weekday: 'short', day: 'numeric', month: 'short' })}, ${fmtTime(d)}`,
              ),
              b,
            );
            list.append(l);
          }
          more.append(list);
        }
        li.append(more);
      }
      ul.append(li);
    }
    const min = input('number', { value: need, min: 1, max: 100 }),
      foot = el('div', 'at-foot'),
      l = el('label', 'cs-keep'),
      track = Object.assign(el('input'), { type: 'checkbox', checked: w.data.track !== false });
    min.addEventListener('change', () => {
      w.data.need = Math.max(1, Math.min(100, Math.round(+min.value) || NEED));
      save();
      showAttendance(open, 'need');
    });
    min.dataset.f = 'need';
    track.addEventListener('change', () => {
      w.data.track = track.checked;
      if (track.checked) w.data.since = keyOf(new Date());
      save();
    }); // while it was off, nothing was asked, so nothing is asked about later
    const lm = el('label', 'at-need');
    lm.append('Minimum', min, '%');
    l.append(track, 'Ask after each class');
    foot.append(lm, l);
    const parts = [head('Attendance')];
    parts.push(all.length ? ul : el('p', 'cs-none', 'Add your classes first.'), foot);
    box.replaceChildren(...parts);
    box.scrollTop = keep;
    ([...box.querySelectorAll('[data-f]')].find((x) => focus && x.dataset.f === focus) || box).focus({
      preventScroll: true,
    });
  }

  /* ---------- holidays and exams ---------- */
  async function readDates(from) {
    const mine = ++turn,
      title = 'Dates from a picture';
    box.className = 'cs';
    const p = el(
      'p',
      'cs-none',
      from === 'file' ? 'Choose a picture of your college calendar.' : 'Reading the picture.',
    );
    p.setAttribute('role', 'status');
    box.replaceChildren(head(title), p);
    box.focus({ preventScroll: true });
    const got = await window.desk
      .ask('timetable', 'timetable', from)
      .catch(() => ({ error: 'Desk could not open the picture' }));
    if (!box.isConnected || mine !== turn) return;
    if (got.none === 'file') return showDates();
    if (got.none)
      return failed(
        'There is no picture to paste. Take a screenshot of the calendar with Windows + Shift + S, then try again.',
        null,
        title,
        readDates,
      );
    if (got.error) return failed(`${got.error}.`, null, title, readDates);
    const found = findDates(got.words, got.cells);
    if (!found.length)
      return failed(
        'No dates with a name beside them could be read. It works with a list, such as 26 January, Republic Day, and not with a month grid.',
        got.picture,
        title,
        readDates,
      );
    showDates(found, got.picture);
  }
  function showDates(found = null, picture = null) {
    const saved = window.desk.holidays(),
      rows = [],
      list = el('div', 'cs-check dt-list'),
      note = el('p', 'cs-say');
    note.setAttribute('role', 'status');
    box.className = picture ? 'cs cs-wide' : 'cs dt';
    const addRow = (h, focus) => {
      const row = el('div', 'dt-row'),
        from = input('date', { value: h.from }),
        to = input('date', { value: h.to }),
        name = input('text', { value: h.name, maxLength: 60, placeholder: 'Name' }),
        off = el('select', 'w-input'),
        of = h.name || 'new date';
      for (const [v, t] of [
        ['1', 'No classes'],
        ['', 'Date only'],
      ])
        off.append(Object.assign(el('option', '', t), { value: v, selected: !!h.off === !!v }));
      from.setAttribute('aria-label', `First day of ${of}`);
      to.setAttribute('aria-label', `Last day of ${of}`);
      name.setAttribute('aria-label', 'Name');
      off.setAttribute('aria-label', `Classes on ${of}`);
      let was = h.from;
      from.addEventListener('change', () => {
        if (!to.value || to.value === was || to.value < from.value) to.value = from.value;
        was = from.value;
      });
      const r = { from, to, name, off, h },
        x = button('dk-x', '×', () => {
          const next = row.nextElementSibling || row.previousElementSibling;
          rows.splice(rows.indexOf(r), 1);
          row.remove();
          count();
          (next?.querySelector('.dk-x') || done).focus();
        });
      x.setAttribute('aria-label', `Remove ${of}`);
      x.title = 'Remove';
      row.append(from, to, name, off, x);
      rows.push(r);
      list.append(row);
      if (focus) {
        name.focus();
        row.scrollIntoView({ block: 'nearest' });
      }
    };
    const done = button('cs-main', '', () => {
      for (const r of rows) for (const i of [r.name, r.from, r.to]) i.classList.remove('bad');
      const bad = rows
        .map((r) =>
          !r.name.value.trim()
            ? [r.name, 'Every date needs a name.']
            : !r.from.value
              ? [r.from, 'Add the date.']
              : r.to.value && r.to.value < r.from.value
                ? [r.to, 'The last day is before the first.']
                : null,
        )
        .find(Boolean);
      if (bad) {
        note.textContent = bad[1];
        note.classList.add('bad');
        bad[0].classList.add('bad');
        bad[0].focus();
        return;
      }
      const fresh = rows.map((r) => ({
        id: r.h.id || uid(),
        name: r.name.value.trim(),
        from: r.from.value,
        to: r.to.value || r.from.value,
        off: !!r.off.value,
        ...(r.h.but && { but: r.h.but }),
      }));
      const keep = found ? saved.filter((h) => !fresh.some((f) => f.from === h.from && f.to === h.to)) : [];
      saved.splice(0, saved.length, ...[...keep, ...fresh].sort((a, b) => a.from.localeCompare(b.from)));
      save();
      close();
    });
    const count = () => {
      done.textContent = found ? `Save ${rows.length} ${rows.length === 1 ? 'date' : 'dates'}` : 'Save';
      done.disabled = !!found && !rows.length;
    };
    const more = button('cs-link', 'Add a date', () => {
      const t = keyOf(new Date());
      addRow({ name: '', from: t, to: t, off: true }, true);
      count();
    });
    const foot = el('footer');
    foot.append(note, done);
    const top = el(
      'p',
      'cs-none',
      found
        ? 'Compare these with the picture. On days marked “No classes”, the weekly timetable, reminders and attendance all pause.'
        : saved.length
          ? 'On days marked “No classes”, the weekly timetable, reminders and attendance all pause.'
          : 'Add your college’s holidays and exam dates, or read them from a picture of its calendar.',
    );
    const body = el('div', 'dt-body');
    body.append(list, more);
    for (const h of found || saved) addRow(h);
    if (picture) {
      const seen = el('div', 'cs-pic'),
        cols = el('div', 'cs-cols');
      seen.append(
        Object.assign(el('img'), { src: picture, alt: 'The calendar, to compare with the list' }),
        again(readDates),
      );
      cols.append(seen, body);
      box.replaceChildren(head('Check the dates'), top, cols, foot);
    } else box.replaceChildren(head('Holidays and exams'), top, again(readDates), body, foot);
    count();
    box.focus({ preventScroll: true });
  }

  /* ---------- folders and links ---------- */
  function showPlaces(focus = '', text = '', bad = false) {
    box.className = 'cs pl';
    const keep = box.scrollTop,
      all = window.desk.shortcuts(),
      ul = el('ul', 'pl-list'),
      note = el('p', 'cs-say' + (bad ? ' bad' : ''), text);
    note.setAttribute('role', 'status');
    const names = [...new Map(w.data.items.map((c) => [c.name.trim().toLowerCase(), c.name.trim()]))].sort((a, b) =>
      a[1].localeCompare(b[1]),
    );
    const done = () => {
      save();
      document.dispatchEvent(new Event('desk-classes'));
    };
    for (const [id, name] of names) {
      const s = all[id] || {},
        li = el('li'),
        dir = el('div', 'pl-dir'),
        link = input('text', {
          value: s.link || '',
          placeholder: 'Paste a link',
          maxLength: 2000,
          spellcheck: false,
          inputMode: 'url',
        });
      const pick = button('cs-act', s.folder ? folderName(s.folder) : 'Choose a folder', async () => {
        pick.disabled = true;
        const got = await window.desk.ask('pickfolder', 'folder').catch(() => []);
        if (!box.isConnected) return;
        if (!got.length) {
          pick.disabled = false;
          return pick.focus();
        }
        if (got[0].startsWith('\\\\'))
          return showPlaces(`${id}|folder`, 'Choose a folder on this laptop, not on a network.', true);
        setSpot(name, 'folder', got[0]);
        done();
        showPlaces(`${id}|folder`);
      });
      pick.title = s.folder || '';
      pick.dataset.f = `${id}|folder`;
      pick.setAttribute(
        'aria-label',
        s.folder ? `Folder for ${name}: ${folderName(s.folder)}. Change` : `Choose a folder for ${name}`,
      );
      dir.append(pick);
      if (s.folder) {
        const x = button('dk-x', '×', () => {
          setSpot(name, 'folder', '');
          done();
          showPlaces(`${id}|folder`);
        });
        x.title = 'Remove';
        x.setAttribute('aria-label', `Remove the folder for ${name}`);
        dir.append(x);
      }
      link.dataset.f = `${id}|link`;
      link.setAttribute('aria-label', `Link for ${name}`);
      link.addEventListener('change', () => {
        const url = link.value.trim() ? readLink(link.value) : '';
        link.classList.toggle('bad', url === null);
        note.classList.toggle('bad', url === null);
        if (url === null) {
          note.textContent = `The link for ${name} has to be a web address, such as https://teams.microsoft.com.`;
          return;
        }
        note.textContent = '';
        link.value = url;
        setSpot(name, 'link', url);
        done();
      });
      li.append(el('b', '', name), dir, link);
      ul.append(li);
    }
    const top = el(
      'p',
      'cs-none',
      names.length
        ? `Click a class on the timetable to open its folder and link, or type “open ${names[0][1].toLowerCase()}” in the search bar.`
        : 'Add your classes first.',
    );
    const foot = el('footer');
    foot.append(note, button('cs-main', 'Done', close));
    box.replaceChildren(head('Folders and links'), top, ul, foot);
    box.scrollTop = keep;
    ([...box.querySelectorAll('[data-f]')].find((x) => focus && x.dataset.f === focus) || box).focus({
      preventScroll: true,
    });
  }

  if (what === 'places') showPlaces('', say, !!say);
  else if (what === 'day') showDay();
  else if (what === 'attendance') showAttendance();
  else if (what === 'dates') showDates();
  else read(what);
}
