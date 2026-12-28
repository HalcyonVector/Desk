// Pictures from folders on this laptop, from a Google Photos album shared by link, or both.
// Google has no official way to read a shared album, so this reads the page a browser gets.
import * as store from './store.js';

const FRESH = 6 * 3600000;
const keyFor = (url) => 'album:' + url;
const el = (tag, cls = '', text) => {
  const e = document.createElement(tag);
  if (cls) e.className = cls;
  if (text != null) e.textContent = text;
  return e;
};
const icon =
  '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="3.500" y="5" width="17" height="14" rx="2.500"/><circle cx="8.500" cy="10" r="1.500"/><path d="M4 17l5-4 3 2.500 3.500-4 5 4.500"/></svg>';

export function albumLink(text) {
  try {
    const u = new URL(text.trim());
    const ok =
      u.protocol === 'https:' &&
      (u.hostname === 'photos.app.goo.gl'
        ? u.pathname.length > 1
        : u.hostname === 'photos.google.com' && u.pathname.includes('/share/'));
    return ok ? u.href : '';
  } catch {
    return '';
  }
}

export function readAlbum(html) {
  const seen = new Set(),
    photos = [];
  for (const m of html.matchAll(
    /\["(AF1Qip[\w-]+)",\s*\["(https:\/\/lh3\.googleusercontent\.com\/[\w/.-]+)",\s*\d+,\s*\d+/g,
  )) {
    if (!seen.has(m[1])) {
      seen.add(m[1]);
      photos.push(m[2]);
    }
  }
  const head = new DOMParser().parseFromString(html.slice(0, 200000), 'text/html');
  const title = (head.querySelector('meta[property="og:title"]')?.content || '').split(' · ')[0].trim();
  return { title: title === 'Google Photos' ? '' : title.slice(0, 60), photos };
}

async function loadAlbum(url, force = false) {
  const key = keyFor(url),
    saved = (await store.get(key))[key];
  if (saved && !force && Date.now() - saved.at < FRESH) return saved;
  try {
    const r = await fetch(url);
    if (!r.ok) throw new Error('album answered ' + r.status);
    const album = { ...readAlbum(await r.text()), at: Date.now() };
    if (!album.photos.length) throw new Error('no pictures found');
    await store.set({ [key]: album });
    return album;
  } catch (e) {
    if (saved && !force) return saved; // offline: keep the last list
    throw e;
  }
}

async function loadFolder(folder) {
  const r = await fetch('/__photos?d=' + encodeURIComponent(folder), { headers: { 'X-Desk': '1' } });
  if (!r.ok) throw new Error('folder answered ' + r.status);
  return r.json();
}
// Mixed so the folders take turns, in an order that stays put when Desk restarts.
const mix = (s) => {
  let h = 2166136261;
  for (let i = 0; i < s.length; i++) h = Math.imul(h ^ s.charCodeAt(i), 16777619);
  h ^= h >>> 15;
  h = Math.imul(h, 2246822507);
  return (h ^ (h >>> 13)) >>> 0;
};
async function loadAll({ url, folders = [] }, force) {
  const parts = await Promise.allSettled([
    ...(url ? [loadAlbum(url, force).then((a) => a.photos)] : []),
    ...folders.map(loadFolder),
  ]);
  const photos = [...new Set(parts.flatMap((p) => p.value || []))]
    .map((p) => [mix(p), p])
    .sort((a, b) => a[0] - b[0])
    .map((p) => p[1]);
  if (!photos.length) throw new Error(parts.some((p) => p.status === 'rejected') ? 'unreachable' : 'empty');
  return { photos, at: Date.now() };
}
// The whole picture is shown, so a small, soft, dimmed copy of it fills the space left around it.
function layer(img) {
  const box = el('span', 'gp-pic'),
    soft = el('canvas'),
    c = soft.getContext('2d');
  soft.width = soft.height = 48;
  soft.setAttribute('aria-hidden', 'true');
  c.filter = 'blur(4px) brightness(.55)'; // drawn once here, so nothing is blurred while scrolling
  c.drawImage(img, -8, -8, 64, 64);
  box.append(soft, img);
  return box;
}
// Seconds each picture stays. Older settings were kept in minutes, with an hour and a day as choices.
const secondsFor = (w) => w.data.secs || (w.data.every === 1 ? 60 : 600);
// Pictures taken on today's date in earlier years: { path: year }.
async function loadThisDay(folders = []) {
  const d = new Date(),
    all = await Promise.allSettled(
      folders.map(async (f) => {
        const r = await fetch(`/__photodays?d=${encodeURIComponent(f)}&m=${d.getMonth() + 1}&n=${d.getDate()}`, {
          headers: { 'X-Desk': '1' },
        });
        if (!r.ok) throw new Error('folder answered ' + r.status);
        return r.json();
      }),
    );
  return Object.assign({}, ...all.map((a) => a.value || {}));
}
// Which picture a turn shows. The fewer pictures from this day there are, the less often they come round.
export function pickFor(turn, photos, special) {
  const every = special.length > 8 ? 2 : special.length > 2 ? 3 : 5;
  return special.length && turn % every === 0 ? special[(turn / every) % special.length] : photos[turn % photos.length];
}
const nameOf = (path) => path.split('\\').filter(Boolean).pop();
// Changing a setting builds every widget again. What each photo widget has is kept here by its id,
// so the same picture is there at once instead of being read again.
const kept = new Map();
const sourceOf = (w) => JSON.stringify([w.data.url, w.data.folders, w.data.thisDay]);

export const photosWidget = {
  name: 'Photos',
  group: 'day',
  icon,
  hideName: true,
  description: 'Pictures from folders on this laptop or a shared Google Photos album.',
  size: '4x4',
  sizes: ['2x2', '4x2', '4x4'],
  create: () => ({ secs: 600 }),
  mount(body, w, api) {
    const say = (text, button) => {
      const box = el('div', 'dk-empty'),
        b = el('button', '', button);
      b.type = 'button';
      b.addEventListener('click', () => api.openSettings());
      box.append(el('p', '', text), b);
      body.replaceChildren(box);
    };
    if (!w.data.url && !w.data.folders?.length)
      return say('Show pictures from your folders or a Google Photos album.', 'Choose pictures');
    const source = sourceOf(w);
    if (kept.get(w.id)?.source !== source)
      kept.set(w.id, { source, album: null, special: [], years: {}, dayRead: '', step: 0, shown: '', size: '' });
    const has = kept.get(w.id);
    let busy = false,
      again = false,
      retryAt = 0;
    const frame = el('button', 'gp');
    frame.type = 'button';
    frame.title = 'Next picture';
    if (has.box) {
      has.box.classList.add('gp-still');
      frame.append(has.box);
      frame.setAttribute('aria-label', has.label);
      body.replaceChildren(frame);
    }
    const turn = () => Math.floor(Date.now() / (secondsFor(w) * 1000)) + has.step;
    async function draw() {
      if (busy) {
        again = true;
        return;
      }
      if (document.hidden || body.closest('.hidden-widgets')) return;
      busy = true;
      try {
        await null; // the widget joins the page right after this, and only then has a size
        if (!has.album || Date.now() - has.album.at > 30 * 60000) has.album = await loadAll(w.data);
        const n = has.album.photos.length,
          today = new Date().toDateString();
        if (has.dayRead !== today) {
          // read beside the pictures: the first look through a large folder takes a while
          has.dayRead = today;
          has.special = [];
          has.years = {};
          if (w.data.thisDay !== false && w.data.folders?.length)
            loadThisDay(w.data.folders)
              .then((got) => {
                if (has.dayRead === today) {
                  has.years = got;
                  has.special = Object.keys(got)
                    .map((p) => [mix(p), p])
                    .sort((a, b) => a[0] - b[0])
                    .map((p) => p[1]);
                }
              })
              .catch(() => {});
        }
        const scale = Math.min(devicePixelRatio || 1, 2),
          size = `${body.clientWidth}x${body.clientHeight}`;
        if (pickFor(turn(), has.album.photos, has.special) === has.shown && size === has.size) return;
        const img = new Image();
        img.alt = '';
        img.referrerPolicy = 'no-referrer';
        img.draggable = false;
        const pw = Math.round((body.clientWidth || 320) * scale),
          ph = Math.round((body.clientHeight || 320) * scale);
        let pic = pickFor(turn(), has.album.photos, has.special),
          file = null;
        for (let left = 8; !pic.startsWith('https:'); left--) {
          const r = await fetch(`/__photo?f=${encodeURIComponent(pic)}&w=${pw}&h=${ph}`, {
            headers: { 'X-Desk': '1' },
          });
          if (r.ok) {
            file = await r.blob();
            break;
          }
          if (!left) throw new Error('unreadable');
          has.step++;
          pic = pickFor(turn(), has.album.photos, has.special); // damaged or gone: try the next one
        }
        if (!file) {
          img.src = `${pic}=w${pw}-h${ph}`;
          await img.decode();
        } else {
          img.src = URL.createObjectURL(file);
          try {
            await img.decode();
          } finally {
            URL.revokeObjectURL(img.src);
          }
        }
        if (!body.isConnected) return;
        has.shown = pic;
        has.size = size;
        const year = has.years[pic],
          box = layer(img);
        if (year) {
          const tag = el('span', 'gp-year');
          tag.append(el('b', '', year), el('small', '', 'On this day'));
          box.append(tag);
        }
        frame.setAttribute(
          'aria-label',
          `Picture ${has.album.photos.indexOf(pic) + 1} of ${n}${year ? `, taken on this day in ${year}` : ''}. Show the next one`,
        );
        has.label = frame.getAttribute('aria-label');
        has.box = box;
        const old = [...frame.children];
        frame.append(box);
        setTimeout(() => old.forEach((o) => o.remove()), 700);
        if (!frame.isConnected) body.replaceChildren(frame);
      } catch (e) {
        // Picture addresses can expire: read the album again, but not over and over.
        if (has.album && Date.now() > retryAt) {
          retryAt = Date.now() + 10 * 60000;
          has.album = await loadAll(w.data, true).catch(() => has.album);
        }
        if (!has.shown && body.isConnected)
          say(
            e.message === 'empty'
              ? 'No pictures found in those folders.'
              : w.data.url
                ? 'Couldn’t load these pictures. Check that you’re online and link sharing is still on.'
                : 'Couldn’t open those folders. They may have moved.',
            'Choose pictures',
          );
      } finally {
        busy = false;
        if (again) {
          again = false;
          draw();
        }
      }
    }
    frame.addEventListener('click', () => {
      has.step++;
      draw();
    });
    // Wakes right after the next change is due, and at least every 15 seconds to try again after a failure.
    let timer = 0;
    const plan = () => {
      draw();
      const every = secondsFor(w) * 1000;
      clearTimeout(timer);
      timer = setTimeout(tick, Math.min(every - (Date.now() % every) + 20, 15000));
    };
    const tick = () => {
      if (body.isConnected) plan();
      else {
        clearTimeout(timer);
        document.removeEventListener('visibilitychange', tick);
      }
    };
    document.addEventListener('visibilitychange', tick);
    plan();
  },
  settings: (w) => [
    {
      label: 'Folders on this laptop',
      hint: w.data.folders?.length ? 'Folders inside them are included' : 'Pick as many as you like',
      custom(box, changed, redraw) {
        box.className = 'gp-set';
        const list = el('ul', 'dk-saved');
        for (const f of w.data.folders || []) {
          const li = el('li'),
            t = el('span'),
            b = el('button', 'dk-x', '×');
          t.append(el('b', '', nameOf(f)), el('small', '', f));
          t.title = f;
          b.type = 'button';
          b.title = 'Stop using this folder';
          b.setAttribute('aria-label', `Stop using ${nameOf(f)}`);
          b.addEventListener('click', () => {
            w.data.folders = w.data.folders.filter((x) => x !== f);
            changed();
            redraw();
          });
          li.append(t, b);
          list.append(li);
        }
        const add = el('button', 'w-menu-btn', w.data.folders?.length ? 'Add more folders' : 'Choose folders');
        add.type = 'button';
        add.addEventListener('click', async () => {
          add.disabled = true;
          const got = await window.desk.ask('pickfolders', 'folders').catch(() => []);
          add.disabled = false;
          if (!got.length) return;
          w.data.folders = [...new Set([...(w.data.folders || []), ...got])];
          changed();
          redraw();
        });
        if (list.children.length) box.append(list);
        box.append(add);
      },
    },
    {
      label: 'Google Photos album',
      hint: w.data.url
        ? `${w.data.title || 'Shared album'}, ${w.data.count} pictures`
        : 'In Google Photos, open an album, choose Share, then Create link',
      custom(box, changed, redraw) {
        box.className = 'gp-set';
        const input = Object.assign(el('input', 'w-input'), {
          type: 'url',
          placeholder: 'https://photos.app.goo.gl/…',
          autocomplete: 'off',
          spellcheck: false,
        });
        input.setAttribute('aria-label', 'Album link');
        const go = el('button', 'w-menu-btn', w.data.url ? 'Change album' : 'Use this album');
        go.type = 'button';
        const note = el(
          'p',
          'gp-note',
          'Anyone who has the link can see the album, so share only what you’re happy with.',
        );
        note.setAttribute('role', 'status');
        const fail = (t) => {
          note.textContent = t;
          note.classList.add('err');
          go.disabled = false;
          go.textContent = w.data.url ? 'Change album' : 'Use this album';
          input.focus();
        };
        const use = async () => {
          const url = albumLink(input.value);
          if (!url) return fail('Paste an album link that starts with https://photos.app.goo.gl/');
          go.disabled = true;
          go.textContent = 'Opening album…';
          try {
            const a = await loadAlbum(url, true);
            if (w.data.url && w.data.url !== url) store.remove(keyFor(w.data.url));
            Object.assign(w.data, { url, title: a.title, count: a.photos.length });
            changed();
            redraw();
          } catch {
            fail('No pictures found there. Check that link sharing is on and the album isn’t empty.');
          }
        };
        go.addEventListener('click', use);
        input.addEventListener('keydown', (e) => {
          if (e.key === 'Enter') {
            e.preventDefault();
            use();
          }
        });
        box.append(input, go, note);
        if (w.data.url) {
          const off = el('button', 'w-chip', 'Stop using this album');
          off.type = 'button';
          off.addEventListener('click', () => {
            store.remove(keyFor(w.data.url));
            for (const k of ['url', 'title', 'count']) delete w.data[k];
            changed();
            redraw();
          });
          box.append(off);
        }
      },
    },
    {
      label: 'On this day',
      hint: 'Mixes in pictures from your folders taken on today’s date in earlier years',
      choice: [
        ['on', 'On'],
        ['off', 'Off'],
      ],
      get: () => (w.data.thisDay === false ? 'off' : 'on'),
      set: (v) => {
        w.data.thisDay = v === 'on';
      },
    },
    {
      label: 'New picture every',
      choice: [
        [10, '10 sec'],
        [30, '30 sec'],
        [60, '1 min'],
        [600, '10 min'],
      ],
      get: () => secondsFor(w),
      set: (v) => {
        w.data.secs = +v;
      },
    },
  ],
};
