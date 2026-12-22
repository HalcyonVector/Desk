// Pictures from folders on this laptop, from a Google Photos album shared by link, or both.
// Google has no official way to read a shared album, so this reads the page a browser gets.
import * as store from './store.js';

const FRESH = 6 * 3600000;
const keyFor = (url) => 'album:' + url;
const el = (tag, cls = '', text) => { const e = document.createElement(tag); if (cls) e.className = cls; if (text != null) e.textContent = text; return e; };
const icon = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="3.500" y="5" width="17" height="14" rx="2.500"/><circle cx="8.500" cy="10" r="1.500"/><path d="M4 17l5-4 3 2.500 3.500-4 5 4.500"/></svg>';

export function albumLink(text) {
  try {
    const u = new URL(text.trim());
    const ok = u.protocol === 'https:' && (u.hostname === 'photos.app.goo.gl' ? u.pathname.length > 1 : u.hostname === 'photos.google.com' && u.pathname.includes('/share/'));
    return ok ? u.href : '';
  } catch { return ''; }
}

export function readAlbum(html) {
  const seen = new Set(), photos = [];
  for (const m of html.matchAll(/\["(AF1Qip[\w-]+)",\s*\["(https:\/\/lh3\.googleusercontent\.com\/[\w\/.-]+)",\s*\d+,\s*\d+/g)) {
    if (!seen.has(m[1])) { seen.add(m[1]); photos.push(m[2]); }
  }
  const head = new DOMParser().parseFromString(html.slice(0, 200000), 'text/html');
  const title = (head.querySelector('meta[property="og:title"]')?.content || '').split(' · ')[0].trim();
  return { title: title === 'Google Photos' ? '' : title.slice(0, 60), photos };
}

async function loadAlbum(url, force = false) {
  const key = keyFor(url), saved = (await store.get(key))[key];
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
const mix = (s) => { let h = 2166136261; for (let i = 0; i < s.length; i++) h = Math.imul(h ^ s.charCodeAt(i), 16777619); h ^= h >>> 15; h = Math.imul(h, 2246822507); return (h ^ (h >>> 13)) >>> 0; };
async function loadAll({ url, folders = [] }, force) {
  const parts = await Promise.allSettled([...(url ? [loadAlbum(url, force).then((a) => a.photos)] : []), ...folders.map(loadFolder)]);
  const photos = [...new Set(parts.flatMap((p) => p.value || []))].map((p) => [mix(p), p]).sort((a, b) => a[0] - b[0]).map((p) => p[1]);
  if (!photos.length) throw new Error(parts.some((p) => p.status === 'rejected') ? 'unreachable' : 'empty');
  return { photos, at: Date.now() };
}
const nameOf = (path) => path.split('\\').filter(Boolean).pop();

export const photosWidget = {
  name: 'Photos', group: 'day', icon, hideName: true,
  description: 'Pictures from folders on this laptop or a shared Google Photos album.',
  size: '4x4', sizes: ['2x2', '4x2', '4x4'],
  create: () => ({ every: 10 }),
  mount(body, w, api) {
    const say = (text, button) => {
      const box = el('div', 'dk-empty'), b = el('button', '', button);
      b.type = 'button'; b.addEventListener('click', () => api.openSettings());
      box.append(el('p', '', text), b); body.replaceChildren(box);
    };
    if (!w.data.url && !w.data.folders?.length) return say('Show pictures from your folders or a Google Photos album.', 'Choose pictures');
    let album = null, step = 0, shown = '', busy = false, retryAt = 0;
    const frame = el('button', 'gp'); frame.type = 'button'; frame.title = 'Next picture';
    const turn = () => Math.floor(Date.now() / ((w.data.every || 10) * 60000)) + step;
    async function draw() {
      if (busy || document.hidden || body.closest('.hidden-widgets')) return;
      busy = true;
      try {
        if (!album || Date.now() - album.at > 30 * 60000) album = await loadAll(w.data);
        const n = album.photos.length;
        if (album.photos[turn() % n] === shown) return;
        const scale = Math.min(devicePixelRatio || 1, 2), img = new Image();
        img.alt = ''; img.referrerPolicy = 'no-referrer'; img.draggable = false;
        const pw = Math.round((body.clientWidth || 320) * scale), ph = Math.round((body.clientHeight || 320) * scale);
        let i = turn() % n, pic = album.photos[i], file = null;
        for (let left = 8; !pic.startsWith('https:'); left--) {
          const r = await fetch(`/__photo?f=${encodeURIComponent(pic)}&w=${pw}&h=${ph}`, { headers: { 'X-Desk': '1' } });
          if (r.ok) { file = await r.blob(); break; }
          if (!left) throw new Error('unreadable');
          step++; i = turn() % n; pic = album.photos[i]; // damaged or gone: try the next one
        }
        if (!file) { img.src = `${pic}=w${pw}-h${ph}-c`; await img.decode(); } else {
          img.src = URL.createObjectURL(file);
          try { await img.decode(); } finally { URL.revokeObjectURL(img.src); }
        }
        if (!body.isConnected) return;
        shown = album.photos[i];
        frame.setAttribute('aria-label', `Picture ${i + 1} of ${n}. Show the next one`);
        const old = [...frame.children];
        frame.append(img);
        setTimeout(() => old.forEach((o) => o.remove()), 700);
        if (!frame.isConnected) body.replaceChildren(frame);
      } catch (e) {
        // Picture addresses can expire: read the album again, but not over and over.
        if (album && Date.now() > retryAt) { retryAt = Date.now() + 10 * 60000; album = await loadAll(w.data, true).catch(() => album); }
        if (!shown && body.isConnected) say(e.message === 'empty' ? 'No pictures found in those folders.' : w.data.url ? 'Couldn’t load these pictures. Check that you’re online and link sharing is still on.' : 'Couldn’t open those folders. They may have moved.', 'Choose pictures');
      } finally { busy = false; }
    }
    frame.addEventListener('click', () => { step++; draw(); });
    const tick = () => { if (body.isConnected) draw(); else { clearInterval(timer); document.removeEventListener('visibilitychange', tick); } };
    const timer = setInterval(tick, 15000);
    document.addEventListener('visibilitychange', tick);
    draw();
  },
  settings: (w) => [
    {
      label: 'Folders on this laptop', hint: w.data.folders?.length ? 'Folders inside them are included' : 'Pick as many as you like', custom(box, changed, redraw) {
        box.className = 'gp-set';
        const list = el('ul', 'dk-saved');
        for (const f of w.data.folders || []) {
          const li = el('li'), t = el('span'), b = el('button', 'dk-x', '×');
          t.append(el('b', '', nameOf(f)), el('small', '', f)); t.title = f;
          b.type = 'button'; b.title = 'Stop using this folder'; b.setAttribute('aria-label', `Stop using ${nameOf(f)}`);
          b.addEventListener('click', () => { w.data.folders = w.data.folders.filter((x) => x !== f); changed(); redraw(); });
          li.append(t, b); list.append(li);
        }
        const add = el('button', 'w-menu-btn', w.data.folders?.length ? 'Add more folders' : 'Choose folders'); add.type = 'button';
        add.addEventListener('click', async () => {
          add.disabled = true;
          const got = await window.desk.ask('pickfolders', 'folders').catch(() => []);
          add.disabled = false;
          if (!got.length) return;
          w.data.folders = [...new Set([...(w.data.folders || []), ...got])]; changed(); redraw();
        });
        if (list.children.length) box.append(list);
        box.append(add);
      },
    },
    {
      label: 'Google Photos album', hint: w.data.url ? `${w.data.title || 'Shared album'}, ${w.data.count} pictures` : 'In Google Photos, open an album, choose Share, then Create link', custom(box, changed, redraw) {
        box.className = 'gp-set';
        const input = Object.assign(el('input', 'w-input'), { type: 'url', placeholder: 'https://photos.app.goo.gl/…', autocomplete: 'off', spellcheck: false });
        input.setAttribute('aria-label', 'Album link');
        const go = el('button', 'w-menu-btn', w.data.url ? 'Change album' : 'Use this album'); go.type = 'button';
        const note = el('p', 'gp-note', 'Anyone who has the link can see the album, so share only what you’re happy with.'); note.setAttribute('role', 'status');
        const fail = (t) => { note.textContent = t; note.classList.add('err'); go.disabled = false; go.textContent = w.data.url ? 'Change album' : 'Use this album'; input.focus(); };
        const use = async () => {
          const url = albumLink(input.value);
          if (!url) return fail('Paste an album link that starts with https://photos.app.goo.gl/');
          go.disabled = true; go.textContent = 'Opening album…';
          try {
            const a = await loadAlbum(url, true);
            if (w.data.url && w.data.url !== url) store.remove(keyFor(w.data.url));
            Object.assign(w.data, { url, title: a.title, count: a.photos.length }); changed(); redraw();
          } catch { fail('No pictures found there. Check that link sharing is on and the album isn’t empty.'); }
        };
        go.addEventListener('click', use);
        input.addEventListener('keydown', (e) => { if (e.key === 'Enter') { e.preventDefault(); use(); } });
        box.append(input, go, note);
        if (w.data.url) {
          const off = el('button', 'w-chip', 'Stop using this album'); off.type = 'button';
          off.addEventListener('click', () => { store.remove(keyFor(w.data.url)); for (const k of ['url', 'title', 'count']) delete w.data[k]; changed(); redraw(); });
          box.append(off);
        }
      },
    },
    { label: 'New picture every', choice: [[1, '1 min'], [10, '10 min'], [60, 'Hour'], [1440, 'Day']], get: () => w.data.every || 10, set: (v) => { w.data.every = +v; } },
  ],
};
