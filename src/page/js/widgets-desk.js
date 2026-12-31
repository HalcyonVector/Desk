// The widgets Desk adds: music, laptop readings, recent files, countdowns, classes, habits, air, sky and the year.
import { extraWidgets } from './widgets-more.js';
import { currentPosition } from './weather.js';
import { fmtTime } from './timefmt.js';
import { coverFor } from './laptop.js';
import { sunTimes, moonPhase, moonName } from './sky.js';
import { planned, meets } from './classes.js';
import { openClasses } from './classes-panel.js';
import { spotOf, saySpot, openClass } from './shortcuts.js';
import { unanswered, tally, standing, sayStanding, markKey, changeDay } from './attendance.js';

const uid = () => Math.random().toString(36).slice(2, 10);
const pad = (n) => String(n).padStart(2, '0');
const keyOf = (d) => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
const midnight = (d = new Date()) => new Date(d.getFullYear(), d.getMonth(), d.getDate());
const dateOf = (key) => {
  const [y, m, d] = key.split('-').map(Number);
  return new Date(y, m - 1, d);
};
const daysTo = (key) => Math.round((dateOf(key) - midnight()) / 86400000);
const el = (tag, cls = '', text) => {
  const e = document.createElement(tag);
  if (cls) e.className = cls;
  if (text != null) e.textContent = text;
  return e;
};
const stroke = (d) =>
  `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${d}</svg>`;
const solid = (d) => `<svg viewBox="0 0 24 24" fill="currentColor" aria-hidden="true"><path d="${d}"/></svg>`;

const I = {
  music: stroke('<path d="M9 18V6l10-2v12"/><circle cx="6.5" cy="18" r="2.5"/><circle cx="16.5" cy="16" r="2.5"/>'),
  laptop: stroke('<rect x="4" y="5" width="16" height="11" rx="2"/><path d="M2.5 19.5h19"/>'),
  files: stroke('<path d="M12 7.5V12l3 2"/><path d="M4.5 9A8 8 0 1 1 4 12.5"/><path d="M4 5v4h4"/>'),
  flag: stroke('<path d="M6 21V4M6 5h11l-2 3.5L17 12H6"/>'),
  classes: stroke('<path d="M3 9l9-4.5L21 9l-9 4.5z"/><path d="M7 11.5V16c3 2 7 2 10 0v-4.500"/>'),
  habit: stroke('<path d="M4 7l2 2 3-4M4 16l2 2 3-4M13 7.500h7M13 16.500h7"/>'),
  air: stroke(
    '<path d="M3 9h11a2.500 2.500 0 1 0-2.500-2.500M3 13h15a2.500 2.500 0 1 1-2.500 2.500M3 17h7a2 2 0 1 1-2 2"/>',
  ),
  sun: stroke('<path d="M3 18h18M6.500 18a5.500 5.500 0 0 1 11 0M12 5v3M4.500 9.500l2 2M19.500 9.500l-2 2"/>'),
  year: stroke(
    '<circle cx="6" cy="6" r="1.200"/><circle cx="12" cy="6" r="1.200"/><circle cx="18" cy="6" r="1.200"/><circle cx="6" cy="12" r="1.200"/><circle cx="12" cy="12" r="1.200"/><circle cx="18" cy="12" r="1.200"/><circle cx="6" cy="18" r="1.200"/>',
  ),
  play: solid('M8 5.200v13.600a.8.8 0 0 0 1.200.7l11-6.800a.8.8 0 0 0 0-1.400l-11-6.800a.8.8 0 0 0-1.200.7z'),
  pause: solid(
    'M7.500 5h2.200c.5 0 .8.300.8.800v12.400c0 .5-.3.800-.8.800H7.500c-.5 0-.8-.3-.8-.8V5.800c0-.5.300-.8.800-.8zm6.800 0h2.200c.5 0 .8.300.8.800v12.400c0 .5-.3.800-.8.800h-2.200c-.5 0-.8-.3-.8-.8V5.800c0-.5.300-.8.800-.8z',
  ),
  next: solid(
    'M6 6.100v11.800c0 .7.700 1.100 1.300.7l8.200-5.900v4.800c0 .4.300.7.700.7h1.100c.4 0 .7-.3.7-.7v-11c0-.4-.3-.7-.7-.7h-1.100c-.4 0-.7.300-.7.700v4.800L7.300 5.400C6.700 5 6 5.400 6 6.100z',
  ),
  check:
    '<svg viewBox="0 0 24 24" aria-hidden="true"><path fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round" d="M5 12.500l4.500 4.500L19 7.500"/></svg>',
};

// Runs work now and every `ms`, but only while the widget can be seen.
function live(body, ms, work) {
  const go = () => {
    if (!document.hidden && !body.closest('.hidden-widgets')) work();
  };
  const back = () => {
    if (body.isConnected) go();
    else stop();
  };
  const timer = setInterval(back, ms);
  const stop = () => {
    clearInterval(timer);
    document.removeEventListener('visibilitychange', back);
  };
  document.addEventListener('visibilitychange', back);
  go();
}
const blank = (body, text, button, onClick) => {
  const box = el('div', 'dk-empty');
  box.append(el('p', '', text));
  if (button) {
    const b = el('button', '', button);
    b.type = 'button';
    b.addEventListener('click', onClick);
    box.append(b);
  }
  body.replaceChildren(box);
};
const field = (label, input) => {
  const l = el('label', 'dk-field');
  l.append(el('span', '', label), input);
  return l;
};
const input = (type, props = {}) => Object.assign(el('input', 'w-input'), { type, autocomplete: 'off', ...props });
// "Did you go?", for the oldest class without an answer.
function askWent(open, w, saved, answered) {
  const { c, d } = open[0],
    n = Math.round((midnight() - d) / 86400000),
    box = el('div', 'tt-ask'),
    keys = el('div', 'tt-keys');
  box.setAttribute('role', 'group');
  box.setAttribute('aria-label', `Did you go to ${c.name}?`);
  const day = n === 0 ? 'today' : n === 1 ? 'yesterday' : WEEK[d.getDay()];
  const q = el('div', 'tt-q', 'Did you go?');
  if (open.length > 1) q.append(el('span', '', `1 of ${open.length}`));
  box.append(q, el('div', 'tt-qn', c.name), el('div', 'tt-qt', `${clock(c.from)} ${day}`));
  for (const [t, v] of [
    ['Yes', 1],
    ['No', 0],
  ]) {
    const b = el('button', '', t);
    b.type = 'button';
    b.addEventListener('click', () => {
      (w.data.marks = w.data.marks || {})[markKey(c, d)] = v;
      answered();
    });
    keys.append(b);
  }
  const off = el('button', 'tt-off', 'Cancelled');
  off.type = 'button';
  off.title = 'It was cancelled, so it doesn’t count';
  off.addEventListener('click', () => {
    changeDay([w.data], [c], d, true);
    saved();
  });
  keys.append(off);
  box.append(keys);
  return box;
}

// A list of saved things in the settings menu, each with a remove button.
function savedList(rows, onRemove) {
  const ul = el('ul', 'dk-saved');
  for (const r of rows) {
    const li = el('li'),
      b = el('button', 'dk-x', '×');
    b.type = 'button';
    b.setAttribute('aria-label', `Remove ${r.name}`);
    b.title = 'Remove';
    // The first click asks, the second removes: what's in it can't be brought back.
    b.addEventListener('click', () => {
      if (b.classList.contains('sure')) return onRemove(r);
      b.classList.add('sure');
      b.textContent = 'Remove';
      b.setAttribute('aria-label', `Remove ${r.name} for good`);
    });
    b.addEventListener('blur', () => {
      b.classList.remove('sure');
      b.textContent = '×';
      b.setAttribute('aria-label', `Remove ${r.name}`);
    });
    const t = el('span');
    t.append(el('b', '', r.name), el('small', '', r.sub));
    li.append(t, b);
    ul.append(li);
  }
  return ul;
}

/* ---------- places, for air and sky ---------- */
async function placeOf(w, api) {
  if (w.data.place) return w.data.place;
  const known = window.desk.place?.();
  if (known) return known;
  if (api.settings?.().weatherLoc?.auto) return { ...(await currentPosition()), name: 'My location' };
  return null;
}
const locationRow = (w) =>
  extraWidgets.forecast
    .settings(w)
    .filter((r) => r.label === 'Location')
    .map((r) => ({ ...r, hint: w.data.place ? w.data.place.name : 'Same as your weather' }));

/* ---------- air quality ---------- */
// India's own scale (CPCB): each day-average is placed between these limits, and the worse one counts.
const PM25 = [0, 30, 60, 90, 120, 250, 380],
  PM10 = [0, 50, 100, 250, 350, 430, 510],
  INDEX = [0, 50, 100, 200, 300, 400, 500];
const BANDS = {
  india: [
    [50, 'Good', '#4fb477'],
    [100, 'Satisfactory', '#a3c853'],
    [200, 'Moderate', '#f2c744'],
    [300, 'Poor', '#f08c3a'],
    [400, 'Very poor', '#e2504a'],
    [Infinity, 'Severe', '#a8324a'],
  ],
  us: [
    [50, 'Good', '#4fb477'],
    [100, 'Moderate', '#f2c744'],
    [150, 'Unhealthy if sensitive', '#f08c3a'],
    [200, 'Unhealthy', '#e2504a'],
    [300, 'Very unhealthy', '#9a5bb5'],
    [Infinity, 'Hazardous', '#8c2f45'],
  ],
};
function subIndex(v, limits) {
  if (v == null) return null;
  for (let i = 1; i < limits.length; i++)
    if (v <= limits[i])
      return INDEX[i - 1] + ((v - limits[i - 1]) / (limits[i] - limits[i - 1])) * (INDEX[i] - INDEX[i - 1]);
  return 500;
}
export const indiaAqi = (pm25, pm10) => {
  const p = [subIndex(pm25, PM25), subIndex(pm10, PM10)].filter((x) => x != null);
  return p.length ? Math.round(Math.max(...p)) : null;
};
export const bandOf = (v, scale) => BANDS[scale].find(([top]) => v <= top);
const airCache = new Map();
export async function loadAir(p) {
  const key = `${p.lat.toFixed(2)},${p.lon.toFixed(2)}`,
    hit = airCache.get(key);
  if (hit && Date.now() - hit.at < 30 * 60 * 1000) return hit.data;
  const u = new URL('https://air-quality-api.open-meteo.com/v1/air-quality');
  for (const [k, v] of Object.entries({
    latitude: p.lat.toFixed(3),
    longitude: p.lon.toFixed(3),
    hourly: 'pm2_5,pm10,us_aqi',
    past_days: 1,
    forecast_days: 2,
    timeformat: 'unixtime',
  }))
    u.searchParams.set(k, v);
  const r = await fetch(u, { credentials: 'omit' });
  if (!r.ok) throw new Error('air unavailable');
  const h = (await r.json()).hourly;
  const mean = (list, i) => {
    const v = list.slice(Math.max(0, i - 23), i + 1).filter((x) => x != null);
    return v.length >= 16 ? v.reduce((a, b) => a + b, 0) / v.length : null;
  };
  const data = h.time.map((t, i) => ({
    t: t * 1000,
    pm25: h.pm2_5[i],
    pm10: h.pm10[i],
    us: h.us_aqi[i],
    india: indiaAqi(mean(h.pm2_5, i), mean(h.pm10, i)),
  }));
  airCache.set(key, { at: Date.now(), data });
  return data;
}

/* ---------- classes ---------- */
const WEEK = ['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'];
const mins = (t) => {
  const [h, m] = t.split(':').map(Number);
  return h * 60 + m;
};
const clock = (t) => {
  const d = new Date();
  d.setHours(0, mins(t), 0, 0);
  return fmtTime(d);
};
const span = (m) => (m < 60 ? `${m} min` : m % 60 ? `${Math.floor(m / 60)} h ${m % 60} min` : `${m / 60} h`);

const GB = 1024 ** 3;

const NP = {
  shuffle:
    '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M4 7h3l9 10h4M4 17h3l2.500-2.800M13.500 9.800 16 7h4M17.500 4.500 20 7l-2.500 2.500M17.500 14.500 20 17l-2.500 2.500"/></svg>',
  repeat:
    '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M5 11V9.500A2.500 2.500 0 0 1 7.500 7H19M16.500 4.500 19 7l-2.500 2.500M19 13v1.500a2.500 2.500 0 0 1-2.500 2.500H5M7.500 19.500 5 17l2.500-2.500"/></svg>',
  back: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M8.500 3 5.500 5.800l3 2.700M5.800 5.800H12a7.500 7.500 0 1 1-7.500 7.500"/><text x="12.200" y="16.200" text-anchor="middle" font-size="7.500" font-weight="700" fill="currentColor" stroke="none">10</text></svg>',
  ahead:
    '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M15.500 3l3 2.800-3 2.700M18.200 5.800H12a7.500 7.500 0 1 0 7.500 7.500"/><text x="11.800" y="16.200" text-anchor="middle" font-size="7.500" font-weight="700" fill="currentColor" stroke="none">10</text></svg>',
};
// Turns the label of the record. A few steps a second look the same on something this small, and take far less
// drawing than a smooth animation.
const STEP = 90;
const still = matchMedia('(prefers-reduced-motion: reduce)');
function turn(label) {
  let timer = 0;
  let angle = 0;
  return (on) => {
    const wanted = on && !still.matches;
    if (wanted === !!timer) return;
    clearInterval(timer);
    timer = 0;
    if (!wanted) return;
    timer = setInterval(() => {
      if (!label.isConnected) {
        clearInterval(timer);
        return;
      }
      if (document.hidden) return;
      angle = (angle + 5) % 360;
      label.style.rotate = `${angle}deg`;
    }, STEP);
  };
}
// "Spotify.exe", "MSEdge" or "Company.App_id!Name" as people know it
function playerName(id) {
  const known = [
    [/spotify/i, 'Spotify'],
    [/msedge/i, 'Edge'],
    [/chrome/i, 'Chrome'],
    [/firefox|308046B0AF4A39CB/i, 'Firefox'],
    [/brave/i, 'Brave'],
    [/vlc/i, 'VLC'],
    [/zune/i, 'Media Player'],
    [/whatsapp/i, 'WhatsApp'],
  ].find(([r]) => r.test(id));
  if (known) return known[1];
  const [pack, entry = pack] = String(id).split('!');
  let n = entry
    .replace(/\.exe$/i, '')
    .split(/[\\/.]/)
    .pop();
  if (/^(app|main|application)$/i.test(n)) n = pack.split('_')[0].split('.').pop(); // "4DF9E0F8.Netflix_mcm4!Netflix.App"
  return /^[\w -]{2,18}$/.test(n) ? n : 'Other';
}

export const deskWidgets = {
  nowplaying: {
    name: 'Now playing',
    group: 'laptop',
    icon: I.music,
    hideName: true,
    description: 'The song or video playing on this laptop. Pause, skip or jump to any point.',
    size: '4x2',
    sizes: ['2x2', '4x2'],
    create: () => ({}),
    mount(body, w) {
      const wide = w.size === '4x2',
        small = (k, name, icon) =>
          wide ? `<button type="button" class="np-small" data-k="${k}" aria-label="${name}">${icon}</button>` : '';
      body.innerHTML = `<div class="np" hidden><div class="np-disc"><img class="np-art" alt=""><i class="np-arm"></i></div><div class="np-info"><div class="np-title"></div><div class="np-by"><span class="np-artist"></span><button type="button" class="np-from" hidden></button></div>
        <div class="np-times"><span aria-hidden="true"></span><input type="range" class="np-seek" min="0" step="1" value="0" aria-label="Position in the song"><span aria-hidden="true"></span></div>
        <div class="np-keys">${small('shuffle', 'Shuffle', NP.shuffle)}<button type="button" data-k="prev" aria-label="Previous">${I.next}</button><button type="button" data-k="toggle"></button><button type="button" data-k="next" aria-label="Next">${I.next}</button>${small('repeat', 'Repeat', NP.repeat)}</div></div></div>
        <div class="np-none"><span aria-hidden="true">${I.music}</span><p>Nothing is playing</p><small>Play something in Spotify or your browser</small></div>`;
      const $ = (s) => body.querySelector(s),
        box = $('.np'),
        none = $('.np-none'),
        art = $('.np-art'),
        arm = $('.np-arm'),
        turning = turn(art),
        card = body.closest('.widget'),
        toggle = $('[data-k="toggle"]'),
        seek = $('.np-seek'),
        from = $('.np-from');
      const time = (s) =>
        (s >= 3600 ? `${Math.floor(s / 3600)}:${pad(Math.floor((s % 3600) / 60))}` : Math.floor(s / 60)) +
        `:${pad(Math.floor(s % 60))}`;
      let key = '',
        now = null,
        got = 0,
        hold = 0,
        dragging = false,
        asked = 0,
        jumps = false;
      const where = () => Math.min(now.length, now.at + (now.playing ? (Date.now() - got) / 1000 : 0));
      const paint = (at) => {
        seek.style.setProperty('--at', `${(100 * at) / now.length}%`);
        arm.style.setProperty('--played', (Math.round((40 * at) / now.length) / 40).toString()); // moves in small steps
        seek.setAttribute('aria-valuetext', `${time(at)} of ${time(now.length)}`);
        $('.np-times').firstChild.textContent = time(at);
        $('.np-times').lastChild.textContent = time(now.length);
      };
      // Without an artist, say when it ends, or how long is left while paused.
      const rest = (at) => {
        if (now.artist) return;
        $('.np-artist').textContent = now.playing
          ? `Ends ${fmtTime(new Date(Date.now() + (now.length - at) * 1000))}`
          : `${span(Math.ceil((now.length - at) / 60))} left`;
      };
      const line = () => {
        if (now?.length && !dragging) {
          const at = where();
          seek.value = at;
          paint(at);
          rest(at);
        }
      };
      const press = (b, on) => {
        if (b) {
          b.hidden = on == null;
          b.setAttribute('aria-pressed', String(!!on));
        }
      };
      const draw = () => {
        const label = now.playing ? 'Pause' : 'Play';
        const record = wide && w.data.look !== 'cover' && !!now.artist; // films and videos keep their picture
        box.classList.toggle('record', record);
        card?.classList.toggle('has-record', record);
        box.classList.toggle('playing', now.playing);
        turning(record && now.playing);
        if (toggle.getAttribute('aria-label') !== label) {
          toggle.setAttribute('aria-label', label);
          toggle.innerHTML = now.playing ? I.pause : I.play;
        }
        // Videos have no next or previous: those two buttons move by 10 seconds instead.
        jumps = !now.prev && !now.next && now.seek && now.length > 0;
        for (const [k, name, icon, can] of [
          ['prev', 'Previous', 'back', now.prev],
          ['next', 'Next', 'ahead', now.next],
        ]) {
          const b = $(`[data-k="${k}"]`),
            say = jumps ? (k === 'prev' ? 'Back 10 seconds' : 'Forward 10 seconds') : name;
          b.disabled = !can && !jumps;
          if (b.getAttribute('aria-label') !== say) {
            b.setAttribute('aria-label', say);
            b.innerHTML = jumps ? NP[icon] : I.next;
            b.classList.toggle('np-jump', jumps);
          }
        }
        press($('[data-k="shuffle"]'), now.shuffle);
        const r = $('[data-k="repeat"]');
        press(r, now.repeat && now.repeat !== 'None');
        if (r) {
          r.hidden = !now.repeat;
          const one = now.repeat === 'Track';
          r.classList.toggle('one', one);
          r.setAttribute(
            'aria-label',
            one ? 'Repeat: this song' : now.repeat === 'List' ? 'Repeat: all' : 'Repeat: off',
          );
          r.title = r.getAttribute('aria-label');
        }
        from.hidden = !(now.players?.length > 1);
        from.textContent = playerName(now.app) === now.title ? 'Switch' : playerName(now.app);
        from.title = 'Show another player';
        from.setAttribute('aria-label', `Showing ${playerName(now.app)}. Show another player`);
        line();
      };
      const read = async () => {
        const mine = ++asked,
          m = await window.desk.ask('media', 'media', key).catch(() => null);
        if (mine !== asked || Date.now() < hold) return; // an answer from before you pressed something
        now = m;
        got = Date.now();
        box.hidden = !m;
        none.hidden = !!m;
        if (!m) {
          turning(false);
          card?.classList.remove('has-record');
          key = '';
          return;
        }
        if (m.key !== key) {
          key = m.key;
          dragging = false;
          $('.np-title').textContent = m.title;
          $('.np-artist').textContent = m.artist || '';
          $('.np-title').title = m.title;
          box.classList.toggle('no-art', !m.art);
          if (m.art) art.src = m.art;
          else {
            art.removeAttribute('src');
            coverFor(m.app, !wide)
              .then((src) => {
                if (key === m.key) {
                  art.src = src;
                  box.classList.remove('no-art');
                }
              })
              .catch(() => {});
          }
        }
        box.classList.toggle('no-line', !m.length);
        seek.max = Math.max(1, m.length);
        seek.disabled = !m.seek;
        draw();
      };
      // Show the change at once, then check what the player really did.
      const act = (what, guess) => {
        if (!now) return;
        const at = now.length ? where() : 0;
        now = { ...now, at, ...guess };
        got = Date.now();
        hold = got + 600;
        window.desk.send('mediakey', { app: now.app, key: what });
        draw();
        setTimeout(read, 650);
        setTimeout(read, 1600);
      };
      body.addEventListener('click', (e) => {
        const k = e.target.closest('button[data-k]')?.dataset.k;
        if (jumps && (k === 'prev' || k === 'next')) {
          const to = Math.max(0, Math.min(now.length, Math.round(where()) + (k === 'prev' ? -10 : 10)));
          act(`seek ${to}`, { at: to });
          return;
        }
        if (k)
          act(
            k,
            k === 'toggle'
              ? { playing: !now.playing }
              : k === 'shuffle'
                ? { shuffle: !now.shuffle }
                : k === 'repeat'
                  ? { repeat: { None: 'List', List: 'Track' }[now.repeat] || 'None' }
                  : {},
          );
      });
      from.addEventListener('click', () => {
        const p = now.players;
        window.desk.send('mediakey', { app: p[(p.indexOf(now.app) + 1) % p.length], key: 'use' });
        hold = 0;
        setTimeout(read, 60);
      });
      seek.addEventListener('input', () => {
        dragging = true;
        paint(+seek.value);
      });
      seek.addEventListener('change', () => {
        dragging = false;
        act(`seek ${+seek.value}`, { at: +seek.value });
      });
      seek.addEventListener('blur', () => {
        dragging = false;
      });
      live(body, 2500, read);
      live(body, 1000, line);
    },
    settings: (w) => [
      {
        label: 'Look',
        hint: 'The record shows for songs, on the wide size',
        choice: [
          ['record', 'Record'],
          ['cover', 'Cover'],
        ],
        get: () => w.data.look || 'record',
        set: (v) => {
          w.data.look = v;
        },
      },
    ],
  },

  laptop: {
    name: 'Laptop',
    group: 'laptop',
    icon: I.laptop,
    hideName: true,
    description: 'Battery, processor, memory, storage and download speed.',
    size: '4x2',
    sizes: ['2x2', '4x2'],
    create: () => ({}),
    mount(body, w) {
      const N = 40,
        past = [];
      body.innerHTML = `<div class="lp"><div class="lp-cpu"><div class="lp-num"><b>–</b><span>Processor</span></div><svg viewBox="0 0 ${N - 1} 100" preserveAspectRatio="none" aria-hidden="true"><path class="lp-fill"/><path class="lp-trace"/></svg></div>
        <dl class="lp-rows"></dl></div>`;
      const rows = body.querySelector('.lp-rows');
      const row = (name) => {
        const d = el('div', 'lp-row');
        d.innerHTML = '<dt></dt><dd></dd><span class="lp-ticks" aria-hidden="true"></span>';
        d.querySelector('dt').textContent = name;
        d.querySelector('.lp-ticks').innerHTML = '<i></i>'.repeat(24);
        rows.append(d);
        return d;
      };
      const bat = row('Battery'),
        mem = row('Memory'),
        disk = row('Storage'),
        net = el('div', 'lp-net');
      if (w.size === '4x2') rows.append(net);
      const fill = (r, pct, text, warn) => {
        r.querySelector('dd').textContent = text;
        r.classList.toggle('warn', warn);
        [...r.querySelector('.lp-ticks').children].forEach((t, i) =>
          t.classList.toggle('on', i < Math.round(pct * 0.24)),
        );
      };
      live(body, 2500, async () => {
        const s = await window.desk.ask('stats', 'stats').catch(() => null);
        if (!s) return;
        past.push(s.cpu);
        if (past.length > N) past.shift();
        body.querySelector('.lp-num b').textContent = `${s.cpu}%`;
        const x0 = N - past.length,
          d = past.map((v, i) => `${i ? 'L' : 'M'}${x0 + i} ${96 - v * 0.9}`).join('');
        body.querySelector('.lp-trace').setAttribute('d', d);
        body.querySelector('.lp-fill').setAttribute('d', `${d}L${N - 1} 100L${x0} 100Z`);
        bat.hidden = s.battery == null;
        const wide = w.size === '4x2';
        fill(
          bat,
          s.battery || 0,
          `${s.battery}%${wide && s.plugged ? (s.battery >= 99 ? ', plugged in' : ', charging') : wide && s.minutes ? `, ${span(s.minutes)} left` : ''}`,
          !s.plugged && s.battery <= 20,
        );
        const m = (100 * s.memUsed) / s.memTotal,
          k = 100 - (100 * s.diskFree) / s.diskTotal;
        fill(
          mem,
          m,
          wide ? `${(s.memUsed / GB).toFixed(1)} of ${(s.memTotal / GB).toFixed(1)} GB` : `${Math.round(m)}%`,
          m >= 90,
        );
        fill(disk, k, wide ? `${Math.round(s.diskFree / GB)} GB free` : `${Math.round(k)}%`, k >= 92);
        net.textContent = `Downloading ${s.down >= 1e6 ? (s.down / 1e6).toFixed(1) + ' MB' : Math.round(s.down / 1e3) + ' KB'}/s`;
      });
    },
  },

  recent: {
    name: 'Recent files',
    group: 'laptop',
    icon: I.files,
    showName: true,
    description: 'Files and folders you opened lately, one click away.',
    size: '4x2',
    sizes: ['2x2', '4x2', '4x4'],
    create: () => ({}),
    mount(body, w) {
      const list = el('ul', 'rf');
      body.replaceChildren(list);
      const ago = (t) => {
        const d = Math.round((midnight() - midnight(new Date(t))) / 86400000);
        return d <= 0 ? 'Today' : d === 1 ? 'Yesterday' : `${d} days ago`;
      };
      let shown = '';
      live(body, 60000, async () => {
        const all = (await window.desk.ask('recent', 'recent').catch(() => null)) || [];
        const sign = JSON.stringify(all);
        if (sign === shown) return;
        shown = sign;
        if (!all.length) return blank(body, 'Files you open will show up here.');
        if (!list.isConnected) body.replaceChildren(list);
        list.replaceChildren(
          ...all.slice(0, w.size === '4x4' ? 8 : w.size === '4x2' ? 6 : 3).map((f) => {
            const li = el('li'),
              b = el('button', 'rf-item');
            b.type = 'button';
            b.title = f.name;
            const dot = f.name.lastIndexOf('.'),
              ext = f.folder ? '' : dot > 0 ? f.name.slice(dot + 1, dot + 5) : 'file';
            const tag = el('span', 'rf-tag' + (f.folder ? ' dir' : ''), ext);
            tag.setAttribute('aria-hidden', 'true');
            const t = el('span', 'rf-text');
            t.append(
              el('b', '', f.name),
              el('small', '', w.size === '4x4' && f.place ? `${f.place}, ${ago(f.at).toLowerCase()}` : ago(f.at)),
            );
            b.append(tag, t);
            b.addEventListener('click', () => window.desk.send('openrecent', f.id));
            li.append(b);
            return li;
          }),
        );
      });
    },
  },

  countdown: {
    name: 'Countdown',
    group: 'day',
    icon: I.flag,
    hideName: true,
    description: 'Days left until exams, assignments and anything else with a date.',
    size: '2x2',
    sizes: ['2x2', '4x2', '4x4'],
    create: () => ({ items: [] }),
    mount(body, w, api) {
      let day = '';
      const draw = () => {
        const today = keyOf(new Date());
        if (day === today) return;
        day = today;
        const items = w.data.items.filter((i) => daysTo(i.date) >= 0).sort((a, b) => (a.date < b.date ? -1 : 1));
        if (!items.length)
          return blank(body, 'Add an exam or a deadline to count down to.', 'Add a date', () => api.openSettings());
        const say = (n) => (n === 0 ? 'today' : n === 1 ? 'day left' : 'days left');
        const when = (k) =>
          dateOf(k).toLocaleDateString(undefined, { weekday: 'short', day: 'numeric', month: 'short' });
        const box = el('div', 'cd'),
          first = items[0],
          n = daysTo(first.date);
        const lead = el('div', 'cd-lead' + (n <= 3 ? ' soon' : ''));
        const num = el('div', 'cd-num');
        num.append(el('b', '', n === 0 ? 'Now' : String(n)), el('span', '', n === 0 ? 'it’s today' : say(n)));
        lead.append(num, el('div', 'cd-name', first.name), el('div', 'cd-when', when(first.date)));
        box.append(lead);
        if (w.size !== '2x2') {
          const rest = items.slice(1, w.size === '4x4' ? 7 : 4);
          const ul = el('ul', 'cd-rest');
          for (const i of rest) {
            const li = el('li', daysTo(i.date) <= 3 ? 'soon' : '');
            const t = el('span');
            t.append(el('b', '', i.name), el('small', '', when(i.date)));
            li.append(el('strong', '', String(daysTo(i.date))), t);
            ul.append(li);
          }
          if (!rest.length) ul.append(el('li', 'cd-more', 'Right-click to add more dates'));
          box.append(ul);
        }
        body.replaceChildren(box);
      };
      live(body, 30000, draw);
      const again = () => {
        if (!body.isConnected) return document.removeEventListener('desk-calendar', again);
        day = ''; // a date was added or taken out, so it is drawn again on the same day
        draw();
      };
      document.addEventListener('desk-calendar', again);
    },
    settings: (w) => [
      {
        label: 'Dates',
        custom(box, changed, redraw) {
          const name = input('text', { placeholder: 'Physics exam', maxLength: 50 }),
            date = input('date', { min: keyOf(new Date()) });
          const add = el('button', 'w-menu-btn', 'Add date'),
            note = el('p', 'dk-note');
          add.type = 'button';
          note.setAttribute('role', 'status');
          const save = () => {
            if (!name.value.trim() || !date.value) {
              note.textContent = 'Add a name and a date.';
              (name.value.trim() ? date : name).focus();
              return;
            }
            w.data.items.push({ id: uid(), name: name.value.trim(), date: date.value });
            changed();
            document.dispatchEvent(new Event('desk-calendar'));
            redraw();
          };
          add.addEventListener('click', save);
          name.addEventListener('keydown', (e) => {
            if (e.key === 'Enter') save();
          });
          const rows = [...w.data.items]
            .sort((a, b) => (a.date < b.date ? -1 : 1))
            .map((i) => ({
              ...i,
              sub:
                dateOf(i.date).toLocaleDateString(undefined, { day: 'numeric', month: 'long', year: 'numeric' }) +
                (daysTo(i.date) < 0 ? ' (past)' : ''),
            }));
          box.append(
            field('What', name),
            field('When', date),
            note,
            add,
            savedList(rows, (r) => {
              w.data.items = w.data.items.filter((x) => x.id !== r.id);
              changed();
              redraw();
            }),
          );
        },
      },
    ],
  },

  timetable: {
    name: 'Timetable',
    group: 'day',
    icon: I.classes,
    hideName: true,
    description: 'Your next class, when it starts and where. Fill it in from a picture of your timetable.',
    size: '4x2',
    sizes: ['2x2', '4x2', '4x4'],
    create: () => ({ items: [] }),
    mount(body, w, api) {
      const draw = () => {
        const all = w.data.items,
          saved = () => {
            api.save();
            api.refresh(w);
            document.dispatchEvent(new Event('desk-calendar'));
          };
        if (!all.length) {
          blank(body, 'Add your classes to see what’s next.', 'Read a picture of your timetable', () =>
            openClasses(w, saved, 'file'),
          );
          const own = el('button', 'tt-own', 'Add one by one');
          own.type = 'button';
          own.addEventListener('click', () => api.openSettings());
          body.firstElementChild.append(own);
          return;
        }
        const now = new Date(),
          at = now.getHours() * 60 + now.getMinutes();
        if (!w.data.since) {
          w.data.since = keyOf(now);
          api.save();
        }
        const date = (i) => new Date(now.getFullYear(), now.getMonth(), now.getDate() + i),
          order = (a, b) => mins(a.from) - mins(b.from);
        const on = (i) => all.filter((c) => meets(c, date(i))).sort(order),
          every = (i) => all.filter((c) => planned(c, date(i))).sort(order);
        const today = on(0),
          current = today.find((c) => mins(c.from) <= at && mins(c.to) > at);
        let next = today.find((c) => mins(c.from) > at),
          ahead = 0;
        for (let i = 1; !next && i <= 28; i++) {
          next = on(i)[0];
          ahead = i;
        }
        // Classes that ended without an answer are asked about one at a time.
        const open = unanswered(w.data, now),
          soon = current || (ahead === 0 && next && mins(next.from) - at <= 15);
        const ask = open.length
            ? askWent(open, w, saved, () => {
                api.save();
                draw();
              })
            : null,
          had = document.activeElement?.closest?.('.tt-ask') && body.contains(document.activeElement);
        const show = (box) => {
          body.replaceChildren(box);
          if (had)
            (body.querySelector('.tt-ask button') || body.querySelector('.tt-change'))?.focus({ preventScroll: true });
        };
        if (ask && (w.size === '2x2' ? !soon : !current && !next)) {
          const box = el('div', 'tt');
          box.append(ask);
          return show(box);
        }
        if (!current && !next)
          return blank(body, 'No classes in the next four weeks.', 'Change a day', () => openClasses(w, saved));
        const main = current || next,
          box = el('div', 'tt'),
          lead = el('div', 'tt-lead' + (current ? ' now' : ''));
        const label = current
          ? 'Now'
          : ahead === 0
            ? `In ${span(mins(next.from) - at)}`
            : ahead === 1
              ? 'Tomorrow'
              : ahead < 7
                ? WEEK[date(ahead).getDay()]
                : date(ahead).toLocaleDateString('en-GB', { day: 'numeric', month: 'short' });
        const shown = current ? 0 : ahead,
          change = el('button', 'tt-change', 'Change');
        change.type = 'button';
        change.title = 'Cancel a class, or add one for a day';
        change.setAttribute('aria-label', 'Cancel a class, or add one for a day');
        change.addEventListener('click', () => openClasses(w, saved, 'day', date(shown)));
        const keep = document.activeElement?.closest?.('.tt-change') && body.contains(document.activeElement);
        // A class with a folder or link opens it when clicked.
        const go = (c, k, cls = '') => {
          const s = spotOf(c.name);
          if (!s) return el(cls ? 'div' : 'span', cls, c.name);
          const b = el('button', 'tt-go');
          b.type = 'button';
          b.dataset.k = k;
          b.title = `Open ${saySpot(s)}`;
          b.setAttribute('aria-label', `${c.name}, open ${saySpot(s)}`);
          b.append(el('span', cls, c.name));
          b.insertAdjacentHTML(
            'beforeend',
            '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M8 16L16 8M9.500 8H16v6.500"/></svg>',
          );
          b.addEventListener('click', async () => {
            const bad = await openClass(c.name);
            if (bad) openClasses(w, saved, 'places', now, `${bad}.`);
          });
          return b;
        };
        const held = body.contains(document.activeElement) ? document.activeElement.closest('.tt-go')?.dataset.k : null;
        const top = el('div', 'tt-top');
        top.append(el('div', 'tt-when', label), change);
        lead.append(
          top,
          go(main, 'main', 'tt-name'),
          el(
            'div',
            'tt-room',
            [
              `${clock(main.from)} to ${clock(main.to)}`,
              main.room && (main.room.length < 12 ? main.room.replace(/ /g, '\u00a0') : main.room),
            ]
              .filter(Boolean)
              .join(', '),
          ),
        );
        if (current) {
          const p = el('div', 'tt-gone');
          p.setAttribute('aria-hidden', 'true');
          const i = el('i');
          i.style.transform = `scaleX(${(at - mins(current.from)) / (mins(current.to) - mins(current.from))})`;
          p.append(i);
          lead.append(p, el('div', 'tt-left', `${span(mins(current.to) - at)} left`));
        } else {
          const mine = tally(w.data).find((s) => s.id === main.name.trim().toLowerCase()),
            s = mine && w.data.track !== false ? standing(mine, w.data.need) : null;
          if (s) {
            const b = el('button', 'tt-att' + (s.ok ? '' : ' low'), `${s.percent}%, ${sayStanding(s)}`);
            b.type = 'button';
            b.title = 'See attendance';
            b.addEventListener('click', () => openClasses(w, saved, 'attendance'));
            lead.append(b);
          }
        }
        box.append(lead);
        if (ask && w.size !== '2x2') box.append(ask);
        if (w.size !== '2x2' && (!ask || w.size === '4x4')) {
          const list = every(shown),
            gone = new Set(list.filter((c) => !meets(c, date(shown)))),
            max = w.size !== '4x4' ? 4 : ask ? 4 : 7;
          const from =
            ahead || list.length <= max ? 0 : Math.min(list.length - max, Math.max(0, list.indexOf(main) - 1));
          const ul = el('ul', 'tt-day');
          for (const c of list.slice(from, from + max)) {
            const li = el('li', gone.has(c) ? 'off' : c === main ? 'on' : !ahead && mins(c.to) <= at ? 'done' : '');
            li.append(el('time', '', gone.has(c) ? 'Cancelled' : clock(c.from)), go(c, c.id));
            ul.append(li);
          }
          box.append(ul);
        }
        show(box);
        if (keep) change.focus({ preventScroll: true });
        else if (held)
          [...body.querySelectorAll('.tt-go')].find((b) => b.dataset.k === held)?.focus({ preventScroll: true });
      };
      live(body, 20000, draw);
      const again = () => {
        if (body.isConnected) draw();
        else document.removeEventListener('desk-classes', again);
      };
      document.addEventListener('desk-classes', again);
    },
    settings: (w) => [
      {
        label: 'Classes',
        custom(box, changed, redraw) {
          const pick = el('div', 'tt-pick'),
            then = () => changed();
          for (const [t, k] of [
            ['Read a picture', 'file'],
            ['Paste a screenshot', 'clipboard'],
            ['Change one day', 'day'],
            ['Attendance', 'attendance'],
            ['Holidays and exams', 'dates'],
            ['Folders and links', 'places'],
          ]) {
            const b = el('button', 'w-chip', t);
            b.type = 'button';
            b.addEventListener('click', () => openClasses(w, then, k));
            pick.append(b);
          }
          const name = input('text', { placeholder: 'Data structures', maxLength: 50 }),
            room = input('text', { placeholder: 'Optional', maxLength: 30 });
          const from = input('time', { value: '09:00' }),
            to = input('time', { value: '10:00' }),
            note = el('p', 'dk-note');
          note.setAttribute('role', 'status');
          const days = el('div', 'dk-days');
          days.setAttribute('role', 'group');
          days.setAttribute('aria-label', 'Days');
          for (const d of [1, 2, 3, 4, 5, 6, 0]) {
            const b = el('button', 'w-chip', WEEK[d]);
            b.type = 'button';
            b.dataset.d = d;
            b.setAttribute('aria-pressed', 'false');
            b.addEventListener('click', () =>
              b.setAttribute('aria-pressed', String(b.getAttribute('aria-pressed') !== 'true')),
            );
            days.append(b);
          }
          const add = el('button', 'w-menu-btn', 'Add class');
          add.type = 'button';
          add.addEventListener('click', () => {
            const on = [...days.querySelectorAll('[aria-pressed="true"]')].map((b) => +b.dataset.d);
            const bad = !name.value.trim()
              ? 'Add the class name.'
              : !on.length
                ? 'Choose at least one day.'
                : !from.value || !to.value || mins(to.value) <= mins(from.value)
                  ? 'The class has to end after it starts.'
                  : '';
            if (bad) {
              note.textContent = bad;
              if (!name.value.trim()) name.focus();
              return;
            }
            w.data.items.push({
              id: uid(),
              name: name.value.trim(),
              room: room.value.trim(),
              days: on,
              from: from.value,
              to: to.value,
            });
            changed();
            redraw();
          });
          const pair = el('div', 'dk-pair');
          pair.append(field('Starts', from), field('Ends', to));
          const rows = w.data.items.map((c) => ({
            ...c,
            sub: `${c.only ? dateOf(c.only).toLocaleDateString('en-GB', { day: 'numeric', month: 'short' }) + ' only' : c.days.map((d) => WEEK[d]).join(', ')}, ${clock(c.from)}`,
          }));
          box.append(
            pick,
            field('Class', name),
            days,
            pair,
            field('Room', room),
            note,
            add,
            savedList(rows, (r) => {
              w.data.items = w.data.items.filter((x) => x.id !== r.id);
              changed();
              redraw();
            }),
          );
        },
      },
    ],
  },

  habits: {
    name: 'Habits',
    group: 'day',
    icon: I.habit,
    showName: true,
    description: 'Tick things off each day and keep the run going.',
    size: '4x2',
    sizes: ['2x2', '4x2', '4x4'],
    create: () => ({ items: [] }),
    mount(body, w, api) {
      const d = w.data,
        limit = w.size === '4x4' ? 8 : 3;
      const draw = () => {
        if (!d.items.length)
          return blank(body, 'Add something you want to do every day.', 'Add a habit', () => api.openSettings());
        const today = midnight(),
          back = [...Array(7)].map((_, i) => {
            const x = new Date(today);
            x.setDate(x.getDate() - 6 + i);
            return keyOf(x);
          });
        const ul = el('ul', 'hb');
        for (const h of d.items.slice(0, limit)) {
          const done = new Set(h.done || []),
            li = el('li');
          let run = 0;
          for (const x = new Date(today); ; x.setDate(x.getDate() - 1)) {
            if (done.has(keyOf(x))) run++;
            else if (+x !== +today) break;
          }
          const b = el('button', 'hb-tick');
          b.type = 'button';
          b.innerHTML = I.check;
          b.setAttribute('aria-pressed', String(done.has(back[6])));
          b.setAttribute('aria-label', `${h.name}, done today`);
          b.addEventListener('click', () => {
            if (done.has(back[6])) done.delete(back[6]);
            else done.add(back[6]);
            h.done = [...done].sort().slice(-400);
            api.save();
            draw();
            body.querySelectorAll('.hb-tick')[d.items.indexOf(h)]?.focus();
          });
          const week = el('span', 'hb-week');
          week.setAttribute('aria-hidden', 'true');
          for (const k of back) week.append(el('i', done.has(k) ? 'on' : ''));
          li.append(
            b,
            el('span', 'hb-name', h.name),
            week,
            el('span', 'hb-run', run ? `${run} day${run === 1 ? '' : 's'}` : ''),
          );
          ul.append(li);
        }
        body.replaceChildren(ul);
      };
      let day = '';
      live(body, 30000, () => {
        const k = keyOf(new Date());
        if (k !== day) {
          day = k;
          draw();
        }
      });
    },
    settings: (w) => [
      {
        label: 'Habits',
        hint: 'The small size shows three, the largest eight',
        custom(box, changed, redraw) {
          const name = input('text', { placeholder: 'Read 10 pages', maxLength: 40 }),
            add = el('button', 'w-menu-btn', 'Add habit');
          add.type = 'button';
          const save = () => {
            if (!name.value.trim() || w.data.items.length >= 8) return name.focus();
            w.data.items.push({ id: uid(), name: name.value.trim(), done: [] });
            changed();
            redraw();
          };
          add.disabled = w.data.items.length >= 8;
          add.addEventListener('click', save);
          name.addEventListener('keydown', (e) => {
            if (e.key === 'Enter') save();
          });
          box.append(
            field('New habit', name),
            add,
            savedList(
              w.data.items.map((h) => ({ ...h, sub: `${(h.done || []).length} days done` })),
              (r) => {
                w.data.items = w.data.items.filter((x) => x.id !== r.id);
                changed();
                redraw();
              },
            ),
          );
        },
      },
    ],
  },

  air: {
    name: 'Air quality',
    group: 'outside',
    icon: I.air,
    hideName: true,
    description: 'How clean the air is now and over the next day.',
    size: '2x2',
    sizes: ['2x2', '4x2'],
    create: () => ({ scale: 'india' }),
    mount(body, w, api) {
      live(body, 10 * 60 * 1000, async () => {
        try {
          const p = await placeOf(w, api);
          if (!p) return blank(body, 'Pick a city to see its air quality.', 'Choose a city', () => api.openSettings());
          if (!body.firstChild) blank(body, 'Checking the air…');
          const scale = w.data.scale === 'us' ? 'us' : 'india',
            all = await loadAir(p),
            hour = Date.now() - 3600000;
          const i = all.findIndex((x) => x.t > hour),
            now = all[i],
            v = now?.[scale];
          if (v == null) throw new Error('no reading');
          const [, word, color] = bandOf(v, scale),
            box = el('div', 'aq');
          box.style.setProperty('--band', color);
          const lead = el('div', 'aq-lead');
          lead.append(
            el('div', 'aq-place', p.name || 'Air quality'),
            el('b', 'aq-num', String(Math.round(v))),
            el('div', 'aq-word', word),
          );
          const strip = el('div', 'aq-strip');
          strip.setAttribute('aria-hidden', 'true');
          BANDS[scale].forEach(([, , c], k) => {
            const s = el('i');
            s.style.background = c;
            if (BANDS[scale][k][1] === word) s.className = 'on';
            strip.append(s);
          });
          lead.append(
            strip,
            el('small', '', `${scale === 'us' ? 'US' : 'India'} AQI, PM2.5 at ${Math.round(now.pm25)}`),
          );
          box.append(lead);
          if (w.size === '4x2') {
            const next = all.slice(i, i + 24).filter((x) => x[scale] != null),
              top = Math.max(100, ...next.map((x) => x[scale]));
            const fig = el('figure', 'aq-day'),
              bars = el('div', 'aq-bars');
            const worst = next.reduce((a, b) => (b[scale] > a[scale] ? b : a));
            for (const x of next) {
              const s = el('i');
              s.style.height = `${Math.max(4, (100 * x[scale]) / top)}%`;
              s.style.background = bandOf(x[scale], scale)[2];
              bars.append(s);
            }
            bars.setAttribute('aria-hidden', 'true');
            const spread = worst[scale] - Math.min(...next.map((x) => x[scale]));
            fig.append(
              bars,
              el(
                'figcaption',
                '',
                spread < 5
                  ? `Staying around ${Math.round(v)} for the next 24 hours`
                  : `Next 24 hours, highest ${Math.round(worst[scale])} around ${fmtTime(new Date(worst.t), { minutes: false }).replace(' ', '\u00a0')}`,
              ),
            );
            box.append(fig);
          }
          body.replaceChildren(box);
        } catch {
          if (body.isConnected && !body.querySelector('.aq'))
            blank(body, 'Air quality isn’t available right now. Desk will try again soon.');
        }
      });
    },
    settings: (w) => [
      {
        label: 'Scale',
        hint: 'Both are estimates from a weather model, not a local station',
        choice: [
          ['india', 'India'],
          ['us', 'US'],
        ],
        get: () => w.data.scale || 'india',
        set: (v) => {
          w.data.scale = v;
        },
      },
      ...locationRow(w),
    ],
  },

  sky: {
    name: 'Sun and moon',
    group: 'outside',
    icon: I.sun,
    hideName: true,
    description: 'Where the sun is now, sunrise, sunset and the moon tonight.',
    size: '4x2',
    sizes: ['2x2', '4x2'],
    create: () => ({}),
    mount(body, w, api) {
      live(body, 60000, async () => {
        const p = await placeOf(w, api).catch(() => null);
        if (!p)
          return blank(body, 'Pick a city to see its sunrise and sunset.', 'Choose a city', () => api.openSettings());
        const now = new Date(),
          s = sunTimes(p.lat, p.lon, now),
          phase = moonPhase(now);
        const day = s.rise ? now >= s.rise && now <= s.set : s.always === 'day';
        const f = s.rise ? (now - s.rise) / (s.set - s.rise) : 0.5;
        // The day runs left to right across the hill; at night the sun sits below the horizon.
        const at = (t) => [100 - 84 * Math.cos(Math.PI * t), 70 - 56 * Math.sin(Math.PI * t)];
        const [sx, sy] = day ? at(f) : f < 0 ? [16, 82] : [184, 82];
        const lit = (1 - Math.cos(2 * Math.PI * phase)) / 2,
          r = 9,
          bulge = r * Math.abs(1 - 2 * lit),
          wax = phase < 0.5;
        const moon = `M0 ${-r}A${r} ${r} 0 0 ${wax ? 1 : 0} 0 ${r}A${bulge} ${r} 0 0 ${lit > 0.5 === wax ? 1 : 0} 0 ${-r}Z`;
        const left =
          s.rise &&
          (day
            ? s.set - now
            : (now < s.rise ? s.rise : sunTimes(p.lat, p.lon, new Date(now.getTime() + 86400000)).rise) - now);
        body.innerHTML = `<div class="sk ${day ? 'is-day' : 'is-night'}"><svg class="sk-arc" viewBox="0 0 200 92" aria-hidden="true"><path class="sk-path" d="M16 70A84 56 0 0 1 184 70"/>${day ? `<path class="sk-gone" pathLength="1" stroke-dasharray="${f} 1" d="M16 70A84 56 0 0 1 184 70"/>` : ''}<path class="sk-line" d="M4 70H196"/>
          ${day ? `<circle class="sk-sun" cx="${sx}" cy="${sy}" r="7"/>` : `<g transform="translate(100 38) scale(2)"><circle class="sk-dark" r="${r}"/><path class="sk-moon" d="${moon}"/></g>`}</svg>
          <div class="sk-text"><b></b><span></span></div><div class="sk-ends"><span></span><span></span></div></div>`;
        const h = left ? span(Math.max(1, Math.round(left / 60000))) : '';
        body.querySelector('.sk-text b').textContent = !s.rise
          ? day
            ? 'Sun up all day'
            : 'No sunrise today'
          : day
            ? `${h} of light left`
            : `Sunrise in ${h}`;
        body.querySelector('.sk-text span').textContent = moonName(phase);
        const ends = body.querySelector('.sk-ends').children;
        ends[0].textContent = s.rise ? fmtTime(s.rise) : '';
        ends[1].textContent = s.set ? fmtTime(s.set) : '';
        ends[0].title = 'Sunrise';
        ends[1].title = 'Sunset';
      });
    },
    settings: (w) => locationRow(w),
  },

  year: {
    name: 'Year in dots',
    group: 'day',
    icon: I.year,
    hideName: true,
    description: 'Every day of the year or your semester, filled in as it passes.',
    size: '4x2',
    sizes: ['2x2', '4x2', '4x4'],
    create: () => ({}),
    mount(body, w) {
      let day = '';
      live(body, 30000, () => {
        const k = keyOf(new Date());
        if (k === day) return;
        day = k;
        const now = midnight(),
          own = w.data.from && w.data.to && w.data.to > w.data.from;
        const a = own ? dateOf(w.data.from) : new Date(now.getFullYear(), 0, 1),
          b = own ? dateOf(w.data.to) : new Date(now.getFullYear(), 11, 31);
        const all = Math.round((b - a) / 86400000) + 1,
          gone = Math.round((now - a) / 86400000),
          left = Math.max(0, all - Math.max(0, gone) - 1);
        const ratio = w.size === '4x2' ? 3.3 : w.size === '4x4' ? 1.18 : 1.35,
          cols = Math.max(7, Math.ceil(Math.sqrt(all * ratio))),
          rows = Math.ceil(all / cols);
        let dots = '';
        for (let i = 0; i < all; i++)
          dots += `<circle class="${i < gone ? 'gone' : i === gone ? 'now' : ''}" cx="${(i % cols) + 0.5}" cy="${Math.floor(i / cols) + 0.5}" r="${i === gone ? 0.46 : 0.31}"/>`;
        body.innerHTML = `<div class="yr"><svg viewBox="0 0 ${cols} ${rows}" aria-hidden="true">${dots}</svg><div class="yr-text"><b></b><span></span></div></div>`;
        body.querySelector('b').textContent =
          gone < 0 ? `Starts in ${-gone} day${gone === -1 ? '' : 's'}` : `${left} day${left === 1 ? '' : 's'} left`;
        body.querySelector('.yr-text span').textContent = own ? w.data.label || 'Semester' : String(now.getFullYear());
      });
    },
    settings: (w) => [
      {
        label: 'Your own dates',
        hint: 'For a semester or project. Leave empty for the year',
        custom(box, changed) {
          const name = input('text', { placeholder: 'Semester 4', maxLength: 24, value: w.data.label || '' }),
            from = input('date', { value: w.data.from || '' }),
            to = input('date', { value: w.data.to || '' });
          for (const [i, k] of [
            [name, 'label'],
            [from, 'from'],
            [to, 'to'],
          ])
            i.addEventListener('change', () => {
              w.data[k] = i.value.trim();
              changed();
            });
          const pair = el('div', 'dk-pair');
          pair.append(field('First day', from), field('Last day', to));
          box.append(field('Name', name), pair);
        },
      },
    ],
  },
};
