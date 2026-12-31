// The morning card: the first time you see Desk each day, today's events, open to-dos, weather and air on one card.
import { ownEvents } from './calendar.js';
import { loadEvents, onDay } from './widgets-more.js';
import { loadAir, bandOf } from './widgets-desk.js';
import { fetchForecast, currentPosition, describe, kindOf } from './weather.js';
import { fmtTime } from './timefmt.js';
import { meets } from './classes.js';

const DAY_STARTS = 4; // a late night still belongs to the day before
const FROM = 5,
  TO = 24; // the hours drawn across the card
const W = 720,
  H = 168,
  BASE = 146;
const el = (tag, cls = '', text) => {
  const e = document.createElement(tag);
  if (cls) e.className = cls;
  if (text != null) e.textContent = text;
  return e;
};
const pad = (n) => String(n).padStart(2, '0');
const keyOf = (d) => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
export const dayOf = (now) => keyOf(new Date(now.getTime() - DAY_STARTS * 3600000));
const at = (day, hm) => {
  const [h, m] = hm.split(':').map(Number);
  return new Date(day.getFullYear(), day.getMonth(), day.getDate(), h, m);
};
const hourOf = (d) => d.getHours() + d.getMinutes() / 60;
const xOf = (h) => ((Math.max(FROM, Math.min(TO, h)) - FROM) / (TO - FROM)) * W;

/* ---------- what is on today ---------- */
export function todaysEvents({ events, classes, now }) {
  const day = new Date(now.getFullYear(), now.getMonth(), now.getDate()),
    seen = new Set();
  const all = [
    ...events
      .filter((e) => onDay(e, day))
      .map((e) => ({ title: e.title, start: e.start, end: e.end, allDay: e.allDay || e.start < day, place: e.loc })),
    ...classes
      .filter((c) => meets(c, day))
      .map((c) => ({ title: c.name, start: at(day, c.from), end: at(day, c.to), allDay: false, place: c.room })),
  ];
  return all
    .filter((e) => {
      const k = `${+e.start}|${e.title.trim().toLowerCase()}`;
      return !seen.has(k) && seen.add(k);
    })
    .sort((a, b) => b.allDay - a.allDay || a.start - b.start);
}
// A full day drops what is already over, so what is still to come always fits.
export const isOver = (e, now) => !e.allDay && (e.end || e.start) < now;
export const stillToShow = (events, now, most = 4) =>
  events.length > most ? events.filter((e) => !isOver(e, now)) : events;
export const nextEvent = (events, now) => {
  const tomorrow = new Date(now.getFullYear(), now.getMonth(), now.getDate() + 1);
  return events.filter((e) => e.start >= tomorrow).sort((a, b) => a.start - b.start)[0];
};

// Plain advice for each step of the scale in use.
const ADVICE = {
  india: {
    Good: 'Fine to be outside.',
    Satisfactory: 'Fine to be outside.',
    Moderate: 'Fine for most people. Take it easy outside if you have asthma.',
    Poor: 'Keep outdoor exercise short.',
    'Very poor': 'Wear an N95 mask outside and exercise indoors.',
    Severe: 'Stay in where you can, and wear an N95 mask outside.',
  },
  us: {
    Good: 'Fine to be outside.',
    Moderate: 'Fine for most people.',
    'Unhealthy if sensitive': 'Take it easy outside if you have asthma.',
    Unhealthy: 'Keep outdoor exercise short.',
    'Very unhealthy': 'Wear an N95 mask outside and exercise indoors.',
    Hazardous: 'Stay in where you can, and wear an N95 mask outside.',
  },
};
export function airAdvice(value, scale) {
  const [, name, colour] = bandOf(value, scale);
  return { name, colour, text: ADVICE[scale][name] };
}

export function weatherLine(f, now) {
  const today = keyOf(now),
    d = f.daily.find((x) => x.date === today);
  const later = f.hourly.filter((h) => h.time.startsWith(today) && +h.time.slice(11, 13) >= now.getHours());
  const wet = later.find((h) => h.rain >= 50);
  const sky = describe(f.code),
    range = d ? `, ${Math.round(d.low)}° to ${Math.round(d.high)}°` : '';
  const snow = wet && kindOf(wet.code) === 'snow';
  return (
    sky + range + (wet ? `. ${snow ? 'Snow' : 'Rain'} likely around ${fmtTime(at(now, wet.time.slice(11, 16)))}` : '')
  );
}

/* ---------- the day, drawn from 5 in the morning to midnight ---------- */
function drawDay(f, events, now) {
  const today = keyOf(now),
    d = f?.daily.find((x) => x.date === today);
  const hm = (iso, other) => (iso ? +iso.slice(11, 13) + iso.slice(14, 16) / 60 : other);
  const rise = hm(d?.sunrise, 6.5),
    set = hm(d?.sunset, 18),
    stop = (h, c) => `<stop offset="${(xOf(h) / W).toFixed(3)}" stop-color="${c}"/>`;
  const sky = [
    [FROM, '#101b33'],
    [rise - 1, '#26345c'],
    [rise, '#b8674f'],
    [rise + 1, '#5c87a3'],
    [(rise + set) / 2, '#4b86ad'],
    [set - 1.2, '#6d86a0'],
    [set, '#b8604a'],
    [set + 0.8, '#3a3560'],
    [set + 2, '#131c36'],
    [TO, '#0d162b'],
  ]
    .filter(([h]) => h >= FROM && h <= TO)
    .sort((a, b) => a[0] - b[0])
    .map(([h, c]) => stop(h, c))
    .join('');
  let curve = '',
    marks = '';
  const temps = (f?.hourly || [])
    .filter((h) => h.time.startsWith(today) && +h.time.slice(11, 13) >= FROM && h.temp != null)
    .map((h) => [+h.time.slice(11, 13), h.temp]);
  const nowX = xOf(hourOf(now));
  if (temps.length > 2) {
    const lo = Math.min(...temps.map((t) => t[1])),
      hi = Math.max(...temps.map((t) => t[1]));
    const y = (t) => 122 - ((t - lo) / Math.max(4, hi - lo)) * 34;
    const p = temps.map(([h, t]) => [xOf(h), y(t)]);
    p.push([W, p.at(-1)[1]]);
    let line = `M${p[0][0]} ${p[0][1].toFixed(1)}`;
    for (let i = 1; i < p.length; i++) {
      const m = (p[i - 1][0] + p[i][0]) / 2;
      line += `C${m.toFixed(1)} ${p[i - 1][1].toFixed(1)} ${m.toFixed(1)} ${p[i][1].toFixed(1)} ${p[i][0].toFixed(1)} ${p[i][1].toFixed(1)}`;
    }
    curve = `<path class="mc-ground" d="${line}V${H}H0Z"/><path class="mc-temp" d="${line}"/>`;
    const top = temps.find((t) => t[1] === hi);
    marks = `<text class="mc-hi" x="${Math.max(16, Math.min(W - 16, xOf(top[0])))}" y="${(y(hi) - 8).toFixed(1)}">${Math.round(hi)}°</text>`;
  }
  const blocks = events
    .filter((e) => !e.allDay)
    .map((e) => {
      const a = xOf(hourOf(e.start)),
        b = e.end && keyOf(e.end) === today ? xOf(hourOf(e.end)) : e.end > e.start ? W : a + 10;
      return `<rect class="mc-block" x="${a.toFixed(1)}" y="${BASE - 10}" width="${Math.max(6, b - a - 2).toFixed(1)}" height="8" rx="3"/>`;
    })
    .join('');
  const hours = [6, 9, 12, 15, 18, 21]
    .map(
      (h) =>
        `<text class="mc-hour" x="${xOf(h)}" y="${H - 6}">${fmtTime(at(now, h + ':00')).replace(/:00(?=\s)/, '')}</text>`,
    )
    .join('');
  const here =
    hourOf(now) >= FROM
      ? `<path class="mc-now" d="M${nowX.toFixed(1)} 84V${BASE}"/><circle class="mc-dot" cx="${nowX.toFixed(1)}" cy="84" r="4"/>`
      : '';
  return `<svg viewBox="0 0 ${W} ${H}" aria-hidden="true"><defs><linearGradient id="mcSky">${sky}</linearGradient></defs><rect width="${W}" height="${H}" fill="url(#mcSky)"/>${curve}${blocks}${hours}${here}${marks}</svg>`;
}

/* ---------- the card ---------- */
function list(title, rows, empty, most = 4) {
  const box = el('section'),
    ul = el('ul');
  box.append(el('h3', '', title));
  if (!rows.length) {
    box.append(el('p', 'mc-none', empty));
    return box;
  }
  ul.append(...rows.slice(0, most));
  box.append(ul);
  if (rows.length > most) box.append(el('p', 'mc-none', `and ${rows.length - most} more`));
  return box;
}

// get: { on, seen, setSeen, unit, place, scale, hasTodo, todos, classes, feedUrl }
// What lies behind the card: the wallpaper, blurred once into a small picture and stretched over the screen.
// A live blur looked the same, but took about 110 ms every time anything on the page was redrawn.
function softWallpaper() {
  const veil = el('canvas', 'mc-veil');
  const wallpaper = document.getElementById('wallBg');
  veil.width = 160;
  veil.height = 90;
  const paint = () => {
    if (!wallpaper.naturalWidth) return;
    const scale = Math.max(veil.width / wallpaper.naturalWidth, veil.height / wallpaper.naturalHeight);
    const width = wallpaper.naturalWidth * scale;
    const height = wallpaper.naturalHeight * scale;
    const brush = veil.getContext('2d');
    brush.filter = 'blur(3px) brightness(0.55)';
    // A little larger than the canvas, so the blur has no pale edge.
    brush.drawImage(wallpaper, (veil.width - width) / 2 - 8, (veil.height - height) / 2 - 8, width + 16, height + 16);
  };
  paint();
  // The wallpaper can change while the card is up.
  wallpaper.addEventListener('load', function repaint() {
    if (veil.isConnected) paint();
    else wallpaper.removeEventListener('load', repaint);
  });
  return veil;
}

// The screen goes dark, and the lights come up on the card. Only opacity changes, which is cheap to draw.
async function lightsUp(show) {
  if (matchMedia('(prefers-reduced-motion: reduce)').matches) return show();
  const dark = el('div', 'lights');
  document.body.append(dark);
  await dark.animate({ opacity: [0, 1] }, { duration: 260, easing: 'ease-in' }).finished.catch(() => {});
  show();
  const up = { duration: 1100, delay: 220, easing: 'cubic-bezier(.45, 0, .3, 1)', fill: 'backwards' };
  await dark.animate({ opacity: [1, 0] }, up).finished.catch(() => {});
  dark.remove();
  return undefined;
}

export function startMorning(get) {
  let card = null,
    veil = null,
    shownFor = '',
    turn = 0,
    dimming = false;

  function close() {
    if (!card) return;
    const old = card,
      behind = veil,
      back = old.contains(document.activeElement);
    card = veil = null;
    turn++;
    get.setSeen(dayOf(new Date()));
    old.classList.add('bye');
    behind.classList.add('bye');
    setTimeout(() => {
      old.remove();
      behind.remove();
    }, 260);
    if (back) document.activeElement.blur();
  }

  function open(asked = false) {
    card?.remove();
    veil?.remove();
    const mine = ++turn,
      data = { feed: [], weather: null, air: null, tried: false };
    shownFor = dayOf(new Date());
    card = el('div', 'mc');
    card.setAttribute('role', 'dialog');
    card.setAttribute('aria-label', 'Your day');
    card.tabIndex = -1;
    card.addEventListener('click', close);
    // Everything else goes out of focus until the card is closed, so it is the only thing to read.
    veil = softWallpaper();
    veil.addEventListener('click', close);
    document.body.append(veil, card);
    const draw = () => {
      if (mine !== turn) return;
      const now = new Date(),
        every = [...ownEvents(), ...data.feed],
        today = todaysEvents({ events: every, classes: get.classes(), now });
      const head = el('div', 'mc-sky'),
        words = el('div', 'mc-words');
      head.innerHTML = drawDay(data.weather, today, now); // numbers and fixed text only
      words.append(el('h2', '', now.toLocaleDateString(undefined, { weekday: 'long', day: 'numeric', month: 'long' })));
      const place = data.place?.name && data.place.name !== 'My location' ? ` in ${data.place.name}` : '';
      words.append(
        el(
          'p',
          '',
          data.weather
            ? `${Math.round(data.weather.temp)}° now${place}. ${weatherLine(data.weather, now)}`
            : !data.tried
              ? 'Checking the weather…'
              : data.place
                ? 'The weather will show here when you’re online'
                : 'Set your city in Settings, Weather, to see it here',
        ),
      );
      head.append(words);

      const rows = stillToShow(today, now),
        events = rows.map((e) => {
          const li = el('li', isOver(e, now) ? 'past' : ''),
            t = el('span');
          t.append(el('b', '', e.title));
          if (e.place) t.append(el('small', '', e.place));
          li.append(el('time', '', e.allDay ? 'All day' : fmtTime(e.start)), t);
          return li;
        });
      const next = nextEvent(every, now);
      const on = next?.start.toLocaleDateString(undefined, { weekday: 'short', day: 'numeric', month: 'short' });
      const todos = get.todos().map((t) => {
        const li = el('li');
        li.append(el('b', '', t));
        return li;
      });
      const cols = el('div', 'mc-cols');
      cols.append(
        list(
          'Today',
          events,
          today.length
            ? 'Nothing else today.'
            : next
              ? `Nothing planned. Next is ${next.title}, ${on}.`
              : 'Nothing planned.',
        ),
        list('To do', todos, get.hasTodo() ? 'Nothing left to do.' : 'Add a To-do widget to see your tasks here.'),
      );

      const foot = el('div', 'mc-foot'),
        ok = el('button', '', 'Got it');
      ok.type = 'button';
      if (data.air) {
        const a = airAdvice(data.air, get.scale()),
          n = el('b', 'mc-aqi', String(data.air)),
          t = el('p');
        n.style.setProperty('--air', a.colour);
        t.append(el('b', '', `Air is ${a.name.toLowerCase()}. `), a.text);
        foot.append(n, t);
      }
      foot.append(ok);
      const held = card.contains(document.activeElement) && document.activeElement !== card;
      card.replaceChildren(head, cols, foot);
      if (held) ok.focus({ preventScroll: true });
      card.style.top = `${Math.max(12, (innerHeight - card.offsetHeight) * 0.46)}px`;
    };
    draw();
    if (asked) card.focus({ preventScroll: true }); // opened by hand; on its own it never takes the keyboard

    const url = get.feedUrl();
    if (url)
      loadEvents(url)
        .then((f) => {
          data.feed = f;
          draw();
        })
        .catch(() => {});
    // Right after sign-in the connection is often not up yet, so try for a few minutes.
    (async () => {
      for (let i = 0; i < 12 && mine === turn; i++) {
        data.place =
          get.place() ||
          (get.auto()
            ? await currentPosition()
                .then((p) => ({ ...p, name: 'My location' }))
                .catch(() => null)
            : null);
        if (data.place) {
          const { lat, lon } = data.place;
          if (!data.weather) data.weather = await fetchForecast(lat, lon, get.unit()).catch(() => null);
          if (!data.air)
            data.air = await loadAir(data.place)
              .then((all) => all.filter((h) => h.t <= Date.now()).at(-1)?.[get.scale()] ?? null)
              .catch(() => null);
        }
        data.tried = true;
        draw();
        if ((data.weather && data.air) || (!data.place && !get.auto())) return;
        await new Promise((r) => setTimeout(r, 20000));
      }
    })();
  }

  const check = () => {
    if (document.hidden) return;
    const now = new Date(),
      day = dayOf(now);
    if (dimming || !(card ? shownFor !== day : get.on() && get.seen() !== day)) return;
    dimming = true;
    lightsUp(() => open()).finally(() => {
      dimming = false;
    });
  };
  document.addEventListener('keydown', (e) => {
    if (e.key === 'Escape' && card && !document.querySelector('dialog[open], .cl-panel')) close();
  });
  document.addEventListener('focusin', (e) => {
    if (card && !card.contains(e.target)) close();
  }); // typing a search brings the desktop back
  document.addEventListener('visibilitychange', () => setTimeout(check, 600));
  setInterval(check, 60000);
  setTimeout(check, 1500);
  return () => open(true);
}
