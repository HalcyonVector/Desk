// The classes panel: change one day (cancel a class, or add one), or fill the timetable from a picture.
import { keyOf, planned, findClasses, toItems } from './classes.js';
import { fmtTime } from './timefmt.js';

const el = (tag, cls = '', text) => { const e = document.createElement(tag); if (cls) e.className = cls; if (text != null) e.textContent = text; return e; };
const input = (type, props = {}) => Object.assign(el('input', 'w-input'), { type, autocomplete: 'off', ...props });
const field = (label, i) => { const l = el('label', 'dk-field'); l.append(el('span', '', label), i); return l; };
const button = (cls, text, go) => { const b = el('button', cls, text); b.type = 'button'; b.addEventListener('click', go); return b; };
const mins = (t) => { const [h, m] = t.split(':').map(Number); return h * 60 + m; };
const clock = (t) => fmtTime(new Date(2026, 0, 1, ...t.split(':').map(Number)));
const uid = () => Math.random().toString(36).slice(2, 10);
const step = (d, n) => new Date(d.getFullYear(), d.getMonth(), d.getDate() + n);
const WEEK = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];
const longDay = (d) => d.toLocaleDateString('en-GB', { weekday: 'long', day: 'numeric', month: 'long' });

let open = null;
// w: the timetable widget. changed(): saves and redraws it. what: 'day', 'file' or 'clipboard'.
export function openClasses(w, changed, what = 'day', day = new Date()) {
  open?.();
  const back = document.activeElement, veil = el('div', 'cs-veil'), box = el('div', 'cs');
  box.setAttribute('role', 'dialog'); box.setAttribute('aria-modal', 'true'); box.tabIndex = -1;
  veil.append(box); document.body.append(veil);
  const close = () => { veil.remove(); document.removeEventListener('keydown', keys, true); open = null; if (back?.isConnected) back.focus({ preventScroll: true }); };
  const keys = (e) => {
    if (e.key === 'Escape') { e.stopPropagation(); e.preventDefault(); return close(); }
    if (e.key !== 'Tab') return;
    const all = [...box.querySelectorAll('button, input, select')].filter((x) => !x.disabled && x.offsetParent), first = all[0], last = all.at(-1);
    if (e.shiftKey ? document.activeElement === first || document.activeElement === box : document.activeElement === last) { e.preventDefault(); (e.shiftKey ? last : first)?.focus(); }
  };
  document.addEventListener('keydown', keys, true);
  veil.addEventListener('pointerdown', (e) => { e.stopPropagation(); if (e.target === veil && !box.classList.contains('cs-wide')) close(); }); // a list being checked is not lost to a stray click
  open = close;
  const save = () => {
    const old = keyOf(step(new Date(), -7));
    w.data.items = w.data.items.filter((c) => !c.only || c.only >= old);
    for (const c of w.data.items) if (c.off) { c.off = c.off.filter((k) => k >= old); if (!c.off.length) delete c.off; }
    changed();
  };
  const head = (title, ...rest) => { const h = el('header'), x = button('cs-x', '×', close); x.setAttribute('aria-label', 'Close'); h.append(el('h2', '', title), ...rest, x); box.setAttribute('aria-label', title); return h; };

  /* ---------- one day ---------- */
  function showDay(say = '', focus = '') {
    box.className = 'cs';
    const key = keyOf(day), list = w.data.items.filter((c) => planned(c, day)).sort((a, b) => mins(a.from) - mins(b.from)), on = list.filter((c) => !c.off?.includes(key));
    const go = (n) => { day = step(day, n); showDay('', n < 0 ? 'prev' : 'next'); };
    const nav = el('div', 'cs-nav');
    for (const [k, name, n, t] of [['prev', 'Day before', -1, '‹'], ['next', 'Day after', 1, '›']]) { const b = button('cs-step', t, () => go(n)); b.setAttribute('aria-label', name); b.dataset.f = k; nav.append(b); }
    const ul = el('ul', 'cs-list');
    for (const c of list) {
      const off = c.off?.includes(key), li = el('li', off ? 'off' : ''), t = el('span');
      t.append(el('b', '', c.name), el('small', '', off ? 'Cancelled for this day' : [`${clock(c.from)} to ${clock(c.to)}`, c.room, c.only && 'this day only'].filter(Boolean).join(', ')));
      const b = button('cs-act', c.only ? 'Remove' : off ? 'Put back' : 'Cancel', () => {
        if (c.only) w.data.items = w.data.items.filter((x) => x !== c);
        else if (off) c.off = c.off.filter((k) => k !== key);
        else c.off = [...(c.off || []), key];
        save(); showDay(c.only ? `${c.name} removed.` : off ? `${c.name} is back on.` : `${c.name} is cancelled. Other weeks stay the same.`, c.only ? 'add' : c.id);
      });
      b.setAttribute('aria-label', `${b.textContent} ${c.name}`); b.dataset.f = c.id;
      li.append(el('time', '', clock(c.from)), t, b); ul.append(li);
    }
    const parts = [head(longDay(day), nav)];
    parts.push(list.length ? ul : el('p', 'cs-none', 'No classes on this day.'));
    const weekly = on.filter((c) => !c.only);
    if (weekly.length > 1) parts.push(button('cs-link', 'Cancel every class on this day', () => { for (const c of weekly) c.off = [...(c.off || []), key]; save(); showDay('Every class is cancelled. Other weeks stay the same.', weekly[0].id); }));

    const form = el('form', 'cs-add'), names = [...new Set(w.data.items.map((c) => c.name))], known = el('datalist');
    known.id = 'cs-names'; for (const n of names) known.append(Object.assign(el('option'), { value: n }));
    const name = input('text', { placeholder: 'Extra lab', maxLength: 50 }), room = input('text', { placeholder: 'Optional', maxLength: 30 }), from = input('time', { value: '16:00' }), to = input('time', { value: '17:00' });
    name.setAttribute('list', 'cs-names'); name.dataset.f = 'add';
    name.addEventListener('change', () => { const c = w.data.items.find((x) => x.name === name.value); if (c && !room.value) room.value = c.room || ''; });
    // Moving the start keeps the length.
    let was = from.value; from.addEventListener('change', () => { if (!from.value) return; const end = Math.min(1439, mins(from.value) + Math.max(5, mins(to.value || '00:00') - mins(was))); to.value = `${String(Math.floor(end / 60)).padStart(2, '0')}:${String(end % 60).padStart(2, '0')}`; was = from.value; });
    const note = el('p', 'cs-say', say); note.setAttribute('role', 'status');
    const add = el('button', 'cs-main', 'Add class'); add.type = 'submit';
    form.append(el('h3', '', 'Add a class for this day only'), field('Class', name), field('Room', room), field('Starts', from), field('Ends', to), known);
    const foot = el('footer'); foot.append(note, add); form.append(foot);
    form.addEventListener('submit', (e) => {
      e.preventDefault();
      const bad = !name.value.trim() ? 'Add the class name.' : !from.value || !to.value || mins(to.value) <= mins(from.value) ? 'The class has to end after it starts.' : '';
      if (bad) { note.textContent = bad; note.classList.add('bad'); (name.value.trim() ? to : name).focus(); return; }
      w.data.items.push({ id: uid(), name: name.value.trim(), room: room.value.trim(), days: [], only: key, from: from.value, to: to.value });
      save(); showDay(`${name.value.trim()} added for this day.`, 'add');
    });
    parts.push(form); box.replaceChildren(...parts);
    (focus && box.querySelector(`[data-f="${focus}"]`) || box).focus({ preventScroll: true });
  }

  /* ---------- from a picture ---------- */
  let turn = 0;
  async function read(from) {
    const mine = ++turn;
    box.className = 'cs';
    const p = el('p', 'cs-none', from === 'file' ? 'Choose a picture of your timetable.' : 'Reading the picture.'); p.setAttribute('role', 'status');
    box.replaceChildren(head('Timetable from a picture'), p); box.focus({ preventScroll: true });
    const got = await window.desk.ask('timetable', 'timetable', from).catch(() => ({ error: 'Desk could not open the picture' }));
    if (!box.isConnected || mine !== turn) return;
    if (got.none === 'file') return close();
    if (got.none) return failed('There is no picture to paste. Take a screenshot of the timetable with Windows + Shift + S, then try again.');
    if (got.error) return failed(`${got.error}.`);
    const { classes, why } = findClasses(got.words, got.cells);
    if (!classes.length) return failed({ days: 'No days could be read. The names of the days need to be in the picture, along the top or down the side.', times: 'No class times could be read. The row or column with the hours needs to be in the picture.' }[why] || 'The days and hours were found, but no classes.', got.picture);
    check(classes, got.picture);
  }
  const again = () => { const d = el('div', 'cs-two'); d.append(button('cs-act', 'Choose a picture', () => read('file')), button('cs-act', 'Paste a screenshot', () => read('clipboard'))); return d; };
  function failed(text, picture) {
    const p = el('p', 'cs-none', text); p.setAttribute('role', 'alert');
    const parts = [head('Timetable from a picture'), p];
    if (picture) parts.push(Object.assign(el('img', 'cs-seen'), { src: picture, alt: 'The picture that was read' }), el('p', 'cs-none', 'A straight, sharp screenshot works better than a photo of a screen or paper.'));
    parts.push(again()); box.replaceChildren(...parts); box.querySelector('.cs-act').focus();
  }

  function check(classes, picture) {
    box.className = 'cs cs-wide';
    const had = w.data.items.filter((c) => !c.only).length, rows = [];
    const list = el('div', 'cs-check'), note = el('p', 'cs-say'); note.setAttribute('role', 'status');
    const done = button('cs-main', '', () => {
      for (const r of rows) for (const i of [r.name, r.from, r.to]) i.classList.remove('bad');
      const bad = rows.map((r) => (!r.name.value.trim() ? [r.name, 'Every class needs a name.'] : !r.from.value || !r.to.value || mins(r.to.value) <= mins(r.from.value) ? [r.to, 'A class has to end after it starts.'] : null)).find(Boolean);
      if (bad) { note.textContent = bad[1]; note.classList.add('bad'); bad[0].classList.add('bad'); bad[0].focus(); return; }
      const fresh = toItems(rows.map((r) => ({ name: r.name.value.trim(), room: r.room.value.trim(), day: r.day, from: r.from.value, to: r.to.value })), uid);
      w.data.items = [...(replace.checked ? w.data.items.filter((c) => c.only) : w.data.items), ...fresh];
      save(); day = new Date(); close();
    });
    const replace = Object.assign(el('input'), { type: 'checkbox', checked: had > 0 });
    const count = () => { done.textContent = `Save ${rows.length} ${rows.length === 1 ? 'class' : 'classes'}`; done.disabled = !rows.length; };
    for (const d of [1, 2, 3, 4, 5, 6, 0]) {
      const of = classes.filter((c) => c.day === d); if (!of.length) continue;
      const sec = el('section'); sec.append(el('h3', '', WEEK[d]));
      for (const c of of) {
        const row = el('div', 'cs-row'), at = `on ${WEEK[d]}`, name = input('text', { value: c.name, maxLength: 50 }), room = input('text', { value: c.room, maxLength: 30, placeholder: 'Room' }), from = input('time', { value: c.from }), to = input('time', { value: c.to });
        name.setAttribute('aria-label', `Class ${at}`); room.setAttribute('aria-label', `Room of ${c.name} ${at}`); from.setAttribute('aria-label', `${c.name} starts ${at}`); to.setAttribute('aria-label', `${c.name} ends ${at}`);
        const r = { name, room, from, to, day: d, was: c.name };
        name.addEventListener('change', () => { // a code turned into a real name is turned everywhere
          const same = rows.filter((x) => x !== r && x.was === r.was && x.name.value === r.was);
          for (const x of same) { x.name.value = name.value; x.was = name.value; }
          r.was = name.value; note.classList.remove('bad'); note.textContent = same.length ? `Also renamed ${same.length} more.` : '';
        });
        const x = button('dk-x', '×', () => { const next = row.nextElementSibling || row.previousElementSibling; rows.splice(rows.indexOf(r), 1); row.remove(); if (!sec.querySelector('.cs-row')) sec.remove(); count(); (next?.querySelector('.dk-x') || done).focus(); });
        x.setAttribute('aria-label', `Leave out ${c.name} ${at}`); x.title = 'Leave out';
        row.append(from, to, name, room, x); rows.push(r); sec.append(row);
      }
      list.append(sec);
    }
    const seen = el('div', 'cs-pic'), img = Object.assign(el('img'), { src: picture, alt: 'Your timetable, to compare with the list' });
    seen.append(img, again());
    const cols = el('div', 'cs-cols'); cols.append(seen, list);
    const foot = el('footer'); foot.append(note);
    if (had) { const l = el('label', 'cs-keep'); l.append(replace, `Replace the ${had} ${had === 1 ? 'class' : 'classes'} saved now`); foot.append(l); }
    foot.append(done); count();
    box.replaceChildren(head('Check your classes'), el('p', 'cs-none', 'Compare these with the picture and fix anything that was misread. Renaming a class renames it on every day.'), cols, foot);
    box.focus({ preventScroll: true });
  }

  if (what === 'day') showDay(); else read(what);
}
