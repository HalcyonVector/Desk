// Two places you live in, such as home and college. Desk checks which one the laptop is near and moves the
// weather, air, sun and wallpaper there. Where you are is only compared here: it is never saved or sent.
import { searchCities } from './weather.js';

const TAGS = ['Home', 'College'],
  NEAR = 120,
  EVERY = 30 * 60000;
export function kmBetween(a, b) {
  const r = Math.PI / 180,
    x =
      Math.sin(((b.lat - a.lat) * r) / 2) ** 2 +
      Math.cos(a.lat * r) * Math.cos(b.lat * r) * Math.sin(((b.lon - a.lon) * r) / 2) ** 2;
  return 12742 * Math.asin(Math.sqrt(x));
}
// Which of the two is near, or -1 when neither is: on a trip the last one stays.
export function nearest(pos, list) {
  const km = list.map((p) => (p ? kmBetween(pos, p) : Infinity)),
    i = km[0] <= km[1] ? 0 : 1;
  return km[i] <= NEAR ? i : -1;
}

// Asked fresh each time: a remembered answer could still be the other town.
const locateNow = (timeout) =>
  new Promise((yes, no) =>
    navigator.geolocation.getCurrentPosition((p) => yes({ lat: p.coords.latitude, lon: p.coords.longitude }), no, {
      timeout,
      maximumAge: 0,
    }),
  );

const el = (tag, cls = '', text) => {
  const e = document.createElement(tag);
  if (cls) e.className = cls;
  if (text != null) e.textContent = text;
  return e;
};
const button = (cls, text, run) => {
  const b = el('button', cls, text);
  b.type = 'button';
  b.addEventListener('click', run);
  return b;
};

export function startPlaces({ get, save, go, refresh, locate = locateNow }) {
  let last = 0,
    busy = false,
    failed = false,
    editing = -1;
  const both = () => {
    const p = get();
    return !!(p.list[0] && p.list[1]);
  };
  const move = (i) => {
    const p = get(),
      to = p.list[i];
    if (!to) return;
    p.now = i;
    go(to, p.list);
  };
  async function check(force) {
    const p = get();
    if (!both() || p.mode !== 'auto' || busy || (!force && Date.now() - last < EVERY)) return;
    busy = true;
    try {
      const i = nearest(await locate(15000), p.list);
      failed = false;
      last = Date.now();
      if (get().mode === 'auto' && i >= 0 && i !== get().now) move(i);
    } catch {
      failed = true;
      last = Date.now() - EVERY + 5 * 60000;
    } finally {
      busy = false;
    }
    refresh();
  }
  setInterval(check, 5 * 60000);
  document.addEventListener('visibilitychange', () => {
    if (!document.hidden) check();
  });
  addEventListener('online', () => check(true)); // a new network is often a new place
  setTimeout(check, 4000);

  function draw(box) {
    const p = get();
    box.replaceChildren();
    const head = el('div', 's-label');
    head.append(
      el('div', 's-title', 'Home and college'),
      el(
        'div',
        's-hint',
        !both()
          ? 'Choose both, and Desk shows the weather for the one you are in'
          : p.mode !== 'auto'
            ? `Stays on ${p.list[p.mode].name} until you change it`
            : failed
              ? `Windows could not say where you are. Showing ${p.list[p.now ?? 0].name}`
              : `Desk checks where the laptop is. Showing ${p.list[p.now ?? 0].name}`,
      ),
    );
    box.append(head);
    TAGS.forEach((tag, i) => {
      const row = el('div', 'pl-row'),
        at = p.list[i];
      if (at && editing !== i) {
        const b = button('btn sm ghost', 'Change', () => {
          editing = i;
          draw(box);
          box.querySelector('input')?.focus();
        });
        b.setAttribute('aria-label', `Change ${tag.toLowerCase()}`);
        const name = el('span', 'pl-name', at.name);
        name.title = at.detail || '';
        row.append(el('span', 'pl-tag', tag), name, b);
        return box.append(row);
      }
      const f = el('form', 'pl-find'),
        input = Object.assign(el('input', 's-input'), {
          type: 'text',
          name: `place${i}`,
          placeholder: 'Search a town…',
          spellcheck: false,
          autocomplete: 'off',
        }),
        out = el('div', 'city-results');
      input.setAttribute('aria-label', `${tag}: search a town`);
      out.setAttribute('aria-live', 'polite');
      const find = el('button', 'btn sm ghost', 'Search');
      find.type = 'submit';
      f.append(input, find);
      row.append(el('span', 'pl-tag', tag), f);
      box.append(row, out);
      f.addEventListener('submit', async (e) => {
        e.preventDefault();
        if (input.value.trim().length < 2) return;
        out.replaceChildren(el('div', 'msg', 'Searching…'));
        try {
          const list = await searchCities(input.value);
          out.replaceChildren(
            ...(list.length
              ? list.slice(0, 4).map((c) => {
                  const b = button('', c.name, () => {
                    const q = get();
                    q.list[i] = { name: c.name, detail: c.detail, lat: c.lat, lon: c.lon };
                    editing = -1;
                    if (q.now === i) move(i);
                    else save();
                    if (both() && q.now == null) move(0);
                    draw(box);
                    refresh();
                    check(true);
                  });
                  b.append(el('span', '', c.detail));
                  return b;
                })
              : [el('div', 'msg', 'No places found')]),
          );
        } catch {
          out.replaceChildren(el('div', 'msg', 'Could not search right now. Check your connection.'));
        }
      });
    });
    if (!both()) return;
    const seg = el('div', 's-seg pl-seg');
    seg.setAttribute('role', 'radiogroup');
    seg.setAttribute('aria-label', 'Which place to show');
    for (const [v, n] of [
      ['auto', 'Automatic'],
      [0, 'Home'],
      [1, 'College'],
    ]) {
      const b = button('', n, () => {
        get().mode = v;
        if (v === 'auto') {
          save();
          check(true);
        } else move(v);
        draw(box);
        box.querySelector('.pl-seg [aria-checked="true"]')?.focus();
        refresh();
      });
      b.setAttribute('role', 'radio');
      b.setAttribute('aria-checked', String(p.mode === v));
      seg.append(b);
    }
    box.append(seg);
  }
  return { both, draw, check, editing: () => editing >= 0 };
}
