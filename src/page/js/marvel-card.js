// The Marvel countdown: the next poster with the days left, what follows it, and the ones you have seen so far.
import { arrange, releases } from './marvel.js';

const LOOKS_AGAIN = 60000;
const DAY = 24 * 60 * 60 * 1000;
const ROWS = { '4x2': 2, '4x4': 2 };
const icon =
  '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.900" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="3.500" y="9" width="17" height="11" rx="1.500"/><path d="M3.500 9l16-4.500M8 7.700l1.500 3.300M13 6.300l1.500 3.300"/></svg>';

const make = (tag, cls = '', text) => {
  const element = document.createElement(tag);
  if (cls) element.className = cls;
  if (text != null) element.textContent = text;
  return element;
};

const two = (number) => String(number).padStart(2, '0');
const keyOf = (date) => `${date.getFullYear()}-${two(date.getMonth() + 1)}-${two(date.getDate())}`;
const dateOf = (key) => new Date(`${key}T00:00`);
const daysTo = (key) => Math.round((dateOf(key) - dateOf(keyOf(new Date()))) / DAY);
const sayDate = (key) => {
  const sameYear = key.startsWith(String(new Date().getFullYear()));
  const year = sameYear ? undefined : 'numeric';
  return dateOf(key).toLocaleDateString('en-GB', { day: 'numeric', month: 'short', year });
};

function picture(one) {
  const frame = make('span', 'mv-poster');
  const fallback = () => frame.replaceChildren(make('span', 'mv-noposter', one.title));
  if (!one.poster) {
    fallback();
    return frame;
  }
  const image = make('img');
  image.alt = '';
  image.referrerPolicy = 'no-referrer';
  image.draggable = false;
  image.addEventListener('error', fallback);
  image.src = one.poster;
  frame.append(image);
  return frame;
}

function leadPart(next) {
  const lead = make('div', 'mv-lead');
  const words = make('div', 'mv-words');
  const left = daysTo(next.date);
  const count = make('div', 'mv-count');
  if (left === 0) count.append(make('b', '', 'Today'));
  else count.append(make('b', '', String(left)), make('span', '', left === 1 ? 'day' : 'days'));
  words.append(
    count,
    make('div', 'mv-title', next.title),
    make('div', 'mv-when', `${next.kind}, ${sayDate(next.date)}`),
  );
  lead.append(picture(next), words);
  return { lead, words };
}

function laterPart(later) {
  const list = make('ol', 'mv-later');
  for (const one of later) {
    const row = make('li');
    row.append(make('b', '', one.title), make('span', '', sayDate(one.date)));
    row.title = `${one.title}, ${one.kind}`;
    list.append(row);
  }
  return list;
}

// Every poster is a switch: in colour with a tick once you have seen it.
function seenPart(out, w, save) {
  const part = make('div', 'mv-seen');
  const head = make('div', 'mv-seen-head');
  const count = make('span');
  const strip = make('div', 'mv-strip');
  const seen = () => (w.data.seen = w.data.seen || []);
  const tell = () => {
    count.textContent = `${out.filter((one) => seen().includes(one.id)).length} of ${out.length} since May 2023`;
  };
  head.append(make('b', '', 'Seen it?'), count);
  for (const one of out) {
    const button = make('button', 'mv-tick');
    button.type = 'button';
    button.title = one.title;
    button.setAttribute('aria-label', `Seen ${one.title}`);
    button.setAttribute('aria-pressed', String(seen().includes(one.id)));
    button.append(picture(one));
    button.addEventListener('click', () => {
      const was = seen().includes(one.id);
      w.data.seen = was ? seen().filter((id) => id !== one.id) : [...seen(), one.id];
      button.setAttribute('aria-pressed', String(!was));
      tell();
      save();
    });
    strip.append(button);
  }
  strip.addEventListener(
    'wheel',
    (e) => {
      if (!e.deltaY) return;
      e.preventDefault();
      strip.scrollLeft += e.deltaY;
    },
    { passive: false },
  );
  tell();
  part.append(head, strip);
  return part;
}

function draw(body, w, api, { coming, out }) {
  const card = make('div', 'mv');
  if (coming.length) {
    const { lead, words } = leadPart(coming[0]);
    const later = coming.slice(1, 1 + (ROWS[w.size] || 0));
    if (later.length) words.append(laterPart(later));
    card.append(lead);
  } else card.append(make('p', 'mv-none', 'Nothing new has a date yet.'));
  if (w.size === '4x4') card.append(seenPart(out, w, api.save));
  body.replaceChildren(card);
}

function mount(body, w, api) {
  let shown = '';
  const look = async () => {
    if (document.hidden || body.closest('.hidden-widgets')) return;
    const found = await releases();
    if (!found) {
      const box = make('div', 'dk-empty');
      box.append(make('p', '', 'Marvel’s dates show up here once the internet is back.'));
      body.replaceChildren(box);
      return;
    }
    const today = keyOf(new Date());
    if (shown === `${today} ${found.at}`) return;
    shown = `${today} ${found.at}`;
    draw(body, w, api, arrange(found.releases, found.episodes, today));
  };
  const timer = setInterval(lookAgain, LOOKS_AGAIN);
  document.addEventListener('visibilitychange', lookAgain);
  function lookAgain() {
    if (body.isConnected) return look();
    clearInterval(timer);
    document.removeEventListener('visibilitychange', lookAgain);
  }
  look();
}

export const marvelCard = {
  name: 'Marvel countdown',
  group: 'day',
  icon,
  hideName: true,
  description: 'Days until the next Marvel film or show. The large size keeps track of the ones you have seen.',
  size: '4x2',
  sizes: ['2x2', '4x2', '4x4'],
  create: () => ({ seen: [] }),
  mount,
};
