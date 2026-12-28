// Desk's own Start: a piece of your wallpaper on the left; search, your apps and recent files on the right.
import { appIcon, ask, button, el, glyph, onMenu, send } from './parts.js';
import { find } from './find.js';
import { leaveScene, scene } from './scene.js';

const LETTERS = ['#', ...'ABCDEFGHIJKLMNOPQRSTUVWXYZ'];

let you = { name: '', picture: '' };
let pins = [];
let apps = [];
let recent = [];
let read = 0; // when the app list was last read
let input, body, rail, results, chosen;

const launch = (app) => send('launch', app.id);
const isPinned = (app) => pins.some((pin) => pin.id === app.id);

function setPins(list) {
  pins = list;
  send('savepins', pins);
}

function menuFor(app, redraw) {
  const others = pins.filter((pin) => pin.id !== app.id);
  const change = (list) => () => {
    setPins(list);
    redraw();
  };
  return [
    ['Open', () => launch(app)],
    ['Run as administrator', () => send('runas', app.id)],
    ...(isPinned(app)
      ? [
          ['Move to front', change([app, ...others])],
          ['Unpin from Start', change(others)],
        ]
      : [['Pin to Start', change([...pins, { id: app.id, name: app.name }])]]),
    ['Uninstall or change', () => send('open', 'ms-settings:appsfeatures')],
  ];
}

/* ---------- the first view ---------- */

function pinTile(app) {
  const tile = button(
    'pin',
    app.name,
    [appIcon(app.id, app.name), el('span', { textContent: app.name })],
    () => launch(app),
    false,
  );
  onMenu(tile, () => menuFor(app, home));
  return tile;
}

// Arrow keys walk through the tiles.
function walk(event) {
  const columns = getComputedStyle(event.currentTarget).gridTemplateColumns.split(' ').length;
  const step = { ArrowRight: 1, ArrowLeft: -1, ArrowDown: columns, ArrowUp: -columns }[event.key];
  if (!step) return;
  const all = [...event.currentTarget.children];
  const next = all.indexOf(document.activeElement) + step;
  event.preventDefault();
  if (next < 0) input.focus();
  else all[next]?.focus();
}

function ago(at) {
  const minutes = Math.round((Date.now() - at) / 60000);
  if (minutes < 60) return minutes < 2 ? 'Just now' : `${minutes} minutes ago`;
  if (minutes < 24 * 60) return minutes < 90 ? '1 hour ago' : `${Math.round(minutes / 60)} hours ago`;
  return new Date(at).toLocaleDateString(undefined, { day: 'numeric', month: 'short' });
}

function recentRow(file) {
  const words = el('span', {}, el('b', { textContent: file.name }), el('small', { textContent: ago(file.at) }));
  return button('file', file.name, [glyph(file.folder ? '\uE8B7' : '\uE8A5'), words], () =>
    send('openrecent', file.id),
  );
}

function show(...inside) {
  body.replaceChildren(...inside);
  body.scrollTop = 0;
  rail.firstChild.setAttribute('aria-pressed', String(!!body.querySelector('.pins')));
}

function home() {
  results = null;
  const grid = el('div', { className: 'pins' }, ...pins.map(pinTile));
  grid.addEventListener('keydown', walk);
  if (!pins.length)
    grid.append(
      el('p', { className: 'quiet', textContent: 'Choose a letter, then right-click an app to pin it here.' }),
    );
  const files = el('div', { className: 'files' }, ...recent.slice(0, 3).map(recentRow));
  show(grid, recent.length ? files : '');
}

/* ---------- every app, by letter ---------- */

function letterOf(name) {
  const first = name.trim().slice(0, 1).toUpperCase();
  return /\p{L}/u.test(first) ? first : '#';
}

function appRow(app, redraw) {
  const row = button(
    'row',
    app.name,
    [appIcon(app.id, app.name, { later: true }), el('span', { textContent: app.name })],
    () => launch(app),
  );
  onMenu(row, () => menuFor(app, redraw));
  return row;
}

// The strip of letters at the right edge jumps through every app on the laptop.
function strip() {
  const first = new Set(apps.map((app) => letterOf(app.name)));
  return el(
    'nav',
    { className: 'rail', 'aria-label': 'All apps by letter' },
    button('', 'Pinned apps', [glyph('\uE840')], home),
    ...LETTERS.map((letter) => {
      const made = button('', letter === '#' ? 'Numbers' : letter, [letter], () => everything(letter), false);
      made.disabled = !first.has(letter);
      return made;
    }),
  );
}

function everything(letter) {
  results = null;
  const groups = Map.groupBy(apps, (app) => letterOf(app.name));
  const parts = LETTERS.filter((one) => groups.has(one)).map((one) => {
    const rows = groups.get(one).map((app) => appRow(app, () => {}));
    const part = el('section', { className: 'letter-group' }, el('h3', { textContent: one }), el('div', {}, ...rows));
    part.dataset.letter = one;
    return part;
  });
  if (!body.querySelector('.letter-group')) show(...parts);
  body.querySelector(`[data-letter="${letter}"]`).scrollIntoView();
}

/* ---------- searching ---------- */

const act = {
  app: launch,
  setting: (item) => send('open', item.address),
  file: (item) => send('openrecent', item.id),
  files: (item) => send('open', 'search-ms:query=' + encodeURIComponent(item.text)),
  web: (item) => send('open', 'https://www.google.com/search?q=' + encodeURIComponent(item.text)),
};
const SIGNS = { setting: '\uE713', file: '\uE8A5', files: '\uED25', web: '\uE774' };

function resultRow(item, at) {
  const sign = item.kind === 'app' ? appIcon(item.id, item.name) : glyph(SIGNS[item.kind]);
  const words = el('span', {}, el('b', { textContent: item.name }), el('small', { textContent: item.note }));
  const row = el('div', { className: 'result', id: 'result-' + at, role: 'option' }, sign, words);
  row.addEventListener('click', () => act[item.kind](item));
  row.addEventListener('pointermove', () => choose(at));
  if (item.kind === 'app') onMenu(row, () => menuFor(item, () => {}));
  return row;
}

function choose(at) {
  chosen = at;
  [...body.querySelectorAll('.result')].forEach((row, i) => {
    row.setAttribute('aria-selected', String(i === at));
    if (i === at) row.scrollIntoView({ block: 'nearest' });
  });
  input.setAttribute('aria-activedescendant', 'result-' + at);
}

function search() {
  const text = input.value.trim();
  if (!text) {
    input.removeAttribute('aria-activedescendant');
    return home();
  }
  results = find(text, { apps, recent });
  show(
    el(
      'div',
      { className: 'results', role: 'listbox', id: 'results', 'aria-label': 'Results' },
      ...results.map(resultRow),
    ),
  );
  choose(0);
}

function searchKey(event) {
  const step = { ArrowDown: 1, ArrowUp: -1 }[event.key];
  if (step) {
    event.preventDefault();
    if (results) choose((chosen + step + results.length) % results.length);
    else if (step > 0) body.querySelector('.pin')?.focus();
  }
  if (event.key === 'Enter' && results) act[results[chosen].kind](results[chosen]);
}

/* ---------- opening ---------- */

const readApps = async () => {
  read = Date.now();
  apps = await ask('apps');
};

export const start = {
  async prepare() {
    [you, pins] = await Promise.all([ask('you'), ask('pins'), readApps()]);
    recent = await ask('recent');
    for (const pin of pins) appIcon(pin.id, pin.name); // read now, so the first opening has them
  },
  open(setup) {
    input = el('input', {
      type: 'text',
      placeholder: 'Find an app, setting or file',
      spellcheck: false,
      autocomplete: 'off',
      role: 'combobox',
      'aria-label': 'Search',
      'aria-controls': 'results',
      'aria-expanded': 'true',
    });
    input.addEventListener('input', search);
    input.addEventListener('keydown', searchKey);
    body = el('div', { className: 'body' });
    rail = strip();
    home();
    ask('recent').then((now) => {
      const changed = JSON.stringify(now.map((file) => file.id)) !== JSON.stringify(recent.map((file) => file.id));
      recent = now;
      if (changed && !results && body.querySelector('.pins')) home();
    });
    if (Date.now() - read > 5 * 60000) readApps();
    const side = el('div', { className: 'side' }, el('label', { className: 'search' }, input), body);
    return el('div', { className: 'frame' }, scene(setup, you, apps), side, rail);
  },
  shown: () => input.focus(),
  close: leaveScene,
};
