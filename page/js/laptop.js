// Installed programs: finding them, their icons, the "On this laptop" tab, and the Desk settings.
import { letterTile } from './icons.js';

const LAUNCH = location.origin + '/launch?id=';
const urlOf = (id) => LAUNCH + encodeURIComponent(id);
const idOf = (url) => decodeURIComponent(url.slice(LAUNCH.length));
export const isLaptop = (app) => app.url.startsWith(LAUNCH);

// Desk.exe opens these in the default browser, or starts the program for a /launch link.
export function openOutside(url) {
  window.open(url, '_blank', 'noopener');
}

const list = () =>
  window.desk.ask('apps', 'apps').then((all) => {
    learn(all);
    return all;
  });

/* ---------- a site's tile opens its laptop app, when that is installed ---------- */
const SAME = [
  [/^((www|web)\.)?whatsapp\.com$/, /^whatsapp$/i],
  [/^(www\.)?netflix\.com$/, /^netflix$/i],
  [/^((www|app)\.)?primevideo\.com$/, /^(amazon )?prime video( for windows)?$/i],
  [/^(open\.)?spotify\.com$/, /^spotify$/i],
  [/^(www\.)?discord\.com$/, /^discord$/i, /^discord (canary|ptb)$/i],
  [/^(www\.)?instagram\.com$/, /^instagram$/i],
  [/^web\.telegram\.org$/, /^telegram( desktop)?$/i],
  [/^(www\.)?disneyplus\.com$/, /^disney\+$/i],
  [/^(www\.)?hotstar\.com$/, /^(jio|disney\+ )?hotstar$/i],
  [/^(www\.)?crunchyroll\.com$/, /^crunchyroll$/i],
  [/^tv\.apple\.com$/, /^apple tv$/i],
  [/^(www\.)?tiktok\.com$/, /^tiktok$/i],
  [/^(www\.)?linkedin\.com$/, /^linkedin$/i],
  [/^(www\.|app\.)?notion\.(so|com)$/, /^notion$/i],
  [/^(app\.)?slack\.com$/, /^slack$/i],
  [/^teams\.(microsoft|live)\.com$/, /^microsoft teams$/i],
  [/^outlook\.(office|live|office365)\.com$/, /^outlook$/i, /^outlook \((new|classic)\)$/i],
  [/^(www\.)?figma\.com$/, /^figma$/i],
  [/^(app\.)?zoom\.us$/, /^zoom( workplace)?$/i],
  [/^claude\.ai$/, /^claude$/i],
  [/^chatgpt\.com$/, /^chatgpt$/i],
];
const HOME = /^\/(app|browse|feed|mail)?\/?$/; // a page deeper in the site stays a website
let here = [],
  wanted = () => true;
try {
  here = JSON.parse(localStorage.getItem('laptop-apps')) || [];
} catch {
  /* first start */
}
function learn(all) {
  here = SAME.map(([, ...names]) => names.map((n) => all.find((a) => n.test(a.name))).find(Boolean)?.id || '');
  localStorage.setItem('laptop-apps', JSON.stringify(here));
  document.dispatchEvent(new Event('laptop-apps'));
}
export function laptopFor(url) {
  if (!wanted()) return url;
  try {
    const u = new URL(url),
      i = SAME.findIndex(([host]) => host.test(u.hostname));
    return here[i] && HOME.test(u.pathname) && !u.search ? urlOf(here[i]) : url;
  } catch {
    return url;
  }
}
export function startSame(on) {
  wanted = on;
  // Swapped at the moment of the click, so tiles keep their own address, name and icon.
  const swap = (e) => {
    const a = e.target.closest?.('a[href^="https:"]');
    const to = a && laptopFor(a.href);
    if (!a || to === a.href) return;
    const was = a.href;
    a.href = to;
    setTimeout(() => {
      a.href = was;
    });
  };
  document.addEventListener('click', swap, true);
  document.addEventListener('auxclick', swap, true);
  setTimeout(() => list().catch(() => {}), 8000); // after start-up, notice apps added or removed
}

const load = async (id, small) => {
  const r = await fetch('/__icon?small=' + small + '&id=' + encodeURIComponent(id), { headers: { 'X-Desk': '1' } });
  if (!r.ok) throw new Error('no icon');
  return createImageBitmap(await r.blob());
};
const icons = new Map(); // app id -> promise of a PNG data URL
function iconFor(id) {
  if (!icons.has(id)) icons.set(id, (async () => draw(await load(id, 0)) || draw(await load(id, 1), true))());
  return icons.get(id);
}
// A cover for players that share no picture: the app's icon on a dark shade of its own colour.
// high: smaller and near the top, for the small widget, where the words lie over the lower half.
const covers = new Map();
export function coverFor(id, high) {
  const key = id + (high ? '|high' : '');
  if (!covers.has(key))
    covers.set(
      key,
      (async () => {
        const bmp = await load(id, 0),
          size = 360,
          c = document.createElement('canvas');
        c.width = c.height = size;
        const g = c.getContext('2d', { willReadFrequently: true });
        g.drawImage(bmp, 0, 0, size, size);
        const d = g.getImageData(0, 0, size, size).data,
          sum = [0, 0, 0];
        let weight = 0,
          x0 = size,
          y0 = size,
          x1 = 0,
          y1 = 0;
        for (let i = 0, p = 0; i < d.length; i += 4, p++) {
          if (d[i + 3] < 40) continue;
          const x = p % size,
            y = (p / size) | 0,
            w = Math.max(d[i], d[i + 1], d[i + 2]) - Math.min(d[i], d[i + 1], d[i + 2]);
          x0 = Math.min(x0, x);
          x1 = Math.max(x1, x);
          y0 = Math.min(y0, y);
          y1 = Math.max(y1, y);
          weight += w;
          for (let k = 0; k < 3; k++) sum[k] += d[i + k] * w;
        }
        if (x1 <= x0 || y1 <= y0) throw new Error('blank icon');
        const tone = weight > size * size ? sum.map((v) => v / weight) : [120, 130, 135],
          top = Math.max(...tone);
        const shade = (to) => `rgb(${tone.map((v) => Math.round((v * to) / top)).join(' ')})`;
        const back = g.createLinearGradient(0, 0, 0, size);
        back.addColorStop(0, shade(88));
        back.addColorStop(1, shade(34));
        g.fillStyle = back;
        g.fillRect(0, 0, size, size);
        const w = x1 - x0 + 1,
          h = y1 - y0 + 1,
          s = (size * (high ? 0.3 : 0.5)) / Math.max(w, h),
          k = bmp.width / size;
        g.imageSmoothingQuality = 'high';
        g.drawImage(
          bmp,
          x0 * k,
          y0 * k,
          w * k,
          h * k,
          (size - w * s) / 2,
          high ? size * 0.08 : (size - h * s) / 2,
          w * s,
          h * s,
        );
        return c.toDataURL('image/png');
      })(),
    );
  return covers.get(key);
}
// Windows icons have clear edges; the bar's tiles are solid squares.
function draw(bmp, last = false) {
  const size = 160,
    c = document.createElement('canvas');
  c.width = c.height = size;
  const g = c.getContext('2d', { willReadFrequently: true });
  g.drawImage(bmp, 0, 0, size, size);
  const d = g.getImageData(0, 0, size, size).data;
  let seen = 0,
    n = 0,
    x0 = size,
    y0 = size,
    x1 = 0,
    y1 = 0;
  for (let i = 3, p = 0; i < d.length; i += 4, p++) {
    if (d[i] < 40) continue;
    const x = p % size,
      y = (p / size) | 0;
    x0 = Math.min(x0, x);
    x1 = Math.max(x1, x);
    y0 = Math.min(y0, y);
    y1 = Math.max(y1, y);
    if (Math.max(d[i - 3], d[i - 2], d[i - 1]) > 0.3 * 255) seen++;
    n++;
  }
  if (!n) throw new Error('blank icon');
  // Windows pads old, small icons into a mostly empty square: use the small version instead.
  if (!last && n / (size * size) < 0.12) return null;
  g.fillStyle = seen > n * 0.08 ? '#293035' : '#f3f1ec'; // a black logo wouldn't show on the dark tile
  g.fillRect(0, 0, size, size);
  const w = x1 - x0 + 1,
    h = y1 - y0 + 1,
    s = (size * 0.68) / Math.max(w, h);
  g.imageSmoothingQuality = 'high';
  g.drawImage(
    bmp,
    (x0 * bmp.width) / size,
    (y0 * bmp.height) / size,
    (w * bmp.width) / size,
    (h * bmp.height) / size,
    (size - w * s) / 2,
    (size - h * s) / 2,
    w * s,
    h * s,
  );
  return c.toDataURL('image/png');
}
// Tiles drawn before they were dark are light in the corner. A picture you chose yourself isn't exactly that shade.
export async function isLightTile(dataUrl) {
  const c = document.createElement('canvas');
  c.width = c.height = 1;
  const g = c.getContext('2d');
  g.drawImage(await createImageBitmap(await (await fetch(dataUrl)).blob()), 0, 0);
  return [...g.getImageData(0, 0, 1, 1).data.slice(0, 3)].join() === '243,241,236';
}
export async function laptopIcon(app) {
  return { kind: 'data', source: 'custom', dataUrl: await iconFor(idOf(app.url)).catch(() => letterTile(app.name)) };
}

const make = (a) => ({
  id: Math.random().toString(36).slice(2, 10),
  name: a.name.slice(0, 28),
  url: urlOf(a.id),
  icon: null,
});

const FIRST = {
  chill: [/^file explorer$/i, /^spotify$/i, /^discord( canary)?$/i],
  work: [/^file explorer$/i, /^visual studio code$/i, /^notion$/i, /^google chrome$/i],
};
export async function firstApps() {
  const all = await list();
  const pick = (tests) =>
    tests
      .map((t) => all.find((a) => t.test(a.name)))
      .filter(Boolean)
      .map(make);
  return { chill: pick(FIRST.chill), work: pick(FIRST.work) };
}

export function startLaptop({ has, add, remove, bounce }) {
  const grid = document.querySelector('#lapGrid'),
    find = document.querySelector('#lapFind'),
    note = document.querySelector('#lapNote');
  let all = [];
  const seen = new IntersectionObserver(
    (entries) => {
      for (const e of entries)
        if (e.isIntersecting) {
          seen.unobserve(e.target);
          const img = e.target.querySelector('img');
          img.src = letterTile(e.target.title.replace(/^(Add|Remove) | from your bar$/g, '')); // drawn only for apps in view: all at once froze the window
          iconFor(e.target.dataset.app)
            .then((src) => {
              img.src = src;
            })
            .catch(() => {});
        }
    },
    { rootMargin: '120px' },
  );

  function item(a) {
    const b = document.createElement('button');
    b.type = 'button';
    b.dataset.app = a.id;
    b.innerHTML =
      '<span class="pop-icon full"><img alt="" width="52" height="52"></span><span class="pop-name" translate="no"></span><span class="pop-tick" aria-hidden="true"><svg viewBox="0 0 24 24" width="12" height="12"><path fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round" d="M5 12.5l4.5 4.5L19 7.5"/></svg></span>';
    b.querySelector('.pop-name').textContent = a.name;
    const sync = () => {
      const on = has(urlOf(a.id));
      b.className = 'pop-item' + (on ? ' added' : '');
      b.setAttribute('aria-pressed', String(on));
      b.title = on ? `Remove ${a.name} from your bar` : `Add ${a.name}`;
    };
    b.addEventListener('click', async () => {
      const on = !has(urlOf(a.id));
      bounce(b, on);
      if (on) await add(make(a));
      else await remove(urlOf(a.id));
      sync();
    });
    sync();
    seen.observe(b);
    return b;
  }
  function show() {
    const q = find.value.trim().toLowerCase();
    const hits = q ? all.filter((a) => a.name.toLowerCase().includes(q)) : all;
    grid.replaceChildren(...hits.map(item));
    note.textContent = hits.length
      ? `${hits.length} ${hits.length === 1 ? 'app' : 'apps'}. Choose one to put it on your bar.`
      : `No app called “${find.value.trim()}” in your Start menu.`;
  }
  find.addEventListener('input', show);
  return {
    keep: (app) => add(make(app)),
    async open() {
      find.value = '';
      try {
        all = await list();
        show();
      } catch {
        note.textContent = 'Desk could not read your Start menu. Close this and try again.';
      }
    },
  };
}

export function laptopSettings(icon, refresh, same) {
  let on = false;
  const ask = (type, value) =>
    window.desk
      .ask(type, 'autostart', value)
      .then((v) => {
        on = !!v;
        refresh();
      })
      .catch(() => {});
  ask('autostart?');
  return {
    id: 'laptop',
    title: 'This laptop',
    icon,
    summary: () => (on ? 'Starts when you sign in' : 'Starts when you open it'),
    items: [
      {
        type: 'toggle',
        label: 'Start when I sign in',
        hint: 'Adds a Windows sign-in task, removed again when this is off',
        get: () => on,
        set: (v) => {
          ask('autostart', !!v);
        },
      },
      {
        type: 'toggle',
        label: 'Open apps instead of websites',
        hint: 'For tiles like WhatsApp and Netflix, when the app is installed',
        ...same,
      },
      {
        type: 'buttons',
        label: 'Go back to the normal desktop',
        hint: 'Turn it on again from the Desk icon by the Windows clock',
        buttons: [{ label: 'Turn off Desk', onClick: () => window.desk.send('off') }],
      },
    ],
  };
}

// The page's compact footer, at the end of Settings so the desktop itself stays clear.
export function aboutRow() {
  const f = document.createElement('footer');
  f.className = 'desk-foot';
  const link = (href, text) => `<a href="${href}" target="_blank" rel="noopener">${text}</a>`;
  f.innerHTML = `<p>Desk keeps your setup on this laptop. Weather and air quality are estimates from ${link('https://open-meteo.com/', 'Open-Meteo')}, so check official warnings.</p>
    <p>Built by <b>Sagnik</b> ${link('https://github.com/HalcyonVector', '@HalcyonVector')}. Adapted from ${link('https://github.com/rahul-codes-insta/better-tab', 'BetterTab')} by Rahul Codes, ${link('https://github.com/rahul-codes-insta/better-tab/blob/main/LICENSE', 'MIT license')}.</p>`;
  return f;
}
