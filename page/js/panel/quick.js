// Quick settings: Wi-Fi, Bluetooth, sound, brightness and what is playing.
import { ask, button, el, glyph, send } from './parts.js';
import { devices, networks, outputs } from './choose.js';

const LINKS = [
  ['Night light', '\uF08C', () => send('open', 'ms-settings:nightlight')],
  ['Aeroplane mode', '\uE709', () => send('open', 'ms-settings:network-airplanemode')],
  ['Second screen', '\uEBC6', () => send('project')],
  ['Hotspot', '\uE88A', () => send('open', 'ms-settings:network-mobilehotspot')],
];

let state;
let track = null;
let cover = '';
let timer;
let parts = {};
let page; // the panel's inside: the switches, and a list that slides over them
let changedAt = 0; // a switch or slider you just used isn't moved back by an older reading

function set(what, to) {
  changedAt = Date.now();
  state[what] = typeof state[what] === 'number' ? Number(to) : to;
  send('control', { what, to: String(to) });
}

// The first connected Bluetooth device, and how many more there are.
function deviceNames() {
  const [first, ...others] = state.devices || [];
  if (!first) return 'Not connected';
  return others.length ? `${first} +${others.length}` : first;
}

/* ---------- switches ---------- */

// A switch, with an arrow beside it to choose the network or device.
function radio(what, name, sign, choose, detail) {
  const words = el('span', {}, el('b', { textContent: name }), el('small'));
  const flip = button('flip', name, [glyph(sign), words], () => {
    set(what, state[what] === 'on' ? 'off' : 'on');
    draw();
  });
  const more = button('choose', `Choose ${name}`, [glyph('\uE76C')], choose);
  const tile = el('div', { className: 'tile wide' }, flip, more);
  return {
    tile,
    draw() {
      const on = state[what] === 'on';
      tile.hidden = state[what] == null;
      tile.classList.toggle('on', on);
      flip.setAttribute('aria-pressed', String(on));
      words.lastChild.textContent = on ? detail() : 'Off';
      flip.title = what === 'bluetooth' && on && state.devices?.length ? state.devices.join(', ') : name;
    },
  };
}

function link([name, sign, click]) {
  return button('tile link', name, [glyph(sign), el('span', { textContent: name })], click);
}

/* ---------- sliders ---------- */

function slider(what, name, sign) {
  const input = el('input', { type: 'range', min: 0, max: 100, 'aria-label': name });
  const number = el('output');
  let waiting;
  input.addEventListener('input', () => {
    state[what] = Number(input.value);
    changedAt = Date.now();
    paint();
    // Only the newest place counts, so dragging doesn't queue up a change for every step.
    waiting ??= setTimeout(() => {
      waiting = null;
      if (what === 'volume' && state.mute === 'on') state.mute = 'off';
      set(what, input.value);
      draw();
    }, 50);
  });
  function paint() {
    input.style.setProperty('--at', input.value + '%');
    number.textContent = input.value;
  }
  const row = el('div', { className: 'slide' }, sign, input, number);
  return {
    row,
    draw() {
      row.hidden = state[what] == null;
      if (!waiting) input.value = state[what];
      paint();
    },
  };
}

function speaker() {
  const { volume, mute } = state;
  if (mute === 'on') return '\uE74F';
  return volume === 0 ? '\uE992' : volume < 34 ? '\uE993' : volume < 67 ? '\uE994' : '\uE995';
}

/* ---------- what is playing ---------- */

function player() {
  const art = el('img', { alt: '' });
  const words = el('span', {}, el('b'), el('small'));
  const press = (key) => () => {
    send('mediakey', { app: track.app, key });
    setTimeout(hear, 350);
  };
  const back = button('icon-button', 'Previous', [glyph('\uE892')], press('prev'));
  const toggle = button('icon-button', 'Play', [glyph('\uE768')], press('toggle'));
  const next = button('icon-button', 'Next', [glyph('\uE893')], press('next'));
  const card = el('div', { className: 'player' }, art, words, back, toggle, next);
  return {
    card,
    draw() {
      card.hidden = !track;
      if (!track) return;
      art.hidden = !cover;
      if (cover) art.src = cover;
      words.firstChild.textContent = track.title;
      words.lastChild.textContent = track.artist;
      toggle.firstChild.textContent = track.playing ? '\uE769' : '\uE768';
      toggle.title = track.playing ? 'Pause' : 'Play';
      toggle.setAttribute('aria-label', toggle.title);
      back.disabled = !track.prev;
      next.disabled = !track.next;
    },
  };
}

async function hear() {
  const now = await ask('media', track?.key || '');
  if (now && now.key !== track?.key) cover = '';
  if (now?.art) cover = now.art;
  const came = !track !== !now;
  track = now || null;
  draw();
  if (came && !parts.list) parts.resize?.();
}

/* ---------- the bottom ---------- */

function battery() {
  const { battery: share, plugged, minutes } = state.laptop;
  if (share == null) return 'Plugged in';
  if (plugged) return `${share}%, plugged in`;
  const left = minutes
    ? `, about ${minutes >= 60 ? Math.floor(minutes / 60) + ' h ' : ''}${minutes % 60} min left`
    : '';
  return `${share}%${left}`;
}

const SLIDE = 260; // milliseconds, a little over the time in panel-quick.css

// Slides a list over the switches, with a way back. The panel keeps its size meanwhile: a window that changes its
// height while its contents change looks like a jump.
function slideOver(name, list) {
  const { main, resize } = parts;
  const focus = document.activeElement;
  function back() {
    list.close();
    parts.list = null;
    main.inert = false;
    main.classList.remove('under');
    view.inert = true;
    view.classList.add('aside');
    focus?.focus({ preventScroll: true });
    setTimeout(() => {
      view.remove();
      if (parts.list || !page.isConnected) return;
      page.style.height = '';
      resize();
    }, SLIDE);
  }
  const arrow = button('icon-button', 'Back', [glyph('\uE72B')], back);
  const head = el('header', {}, arrow, el('h2', { textContent: name }));
  const view = el('div', { className: 'view list aside' }, head, list.box, list.foot);
  parts.list = list;
  page.style.height = page.offsetHeight + 'px';
  page.append(view);
  view.getBoundingClientRect(); // lets the browser place it outside first, or there would be nothing to slide from
  view.classList.remove('aside');
  main.classList.add('under');
  main.inert = true;
  arrow.focus({ preventScroll: true });
}

function draw() {
  for (const part of parts.all || []) part.draw();
}

async function look() {
  const asked = Date.now();
  const now = await ask('quick');
  if (changedAt > asked - 1500) return;
  state = now;
  draw();
}

export const quick = {
  width: 364,
  prepare: async () => {
    state = await ask('quick');
  },
  async open(setup, resize) {
    state ??= await ask('quick');
    const loud = button('icon-button', 'Mute', [glyph('')], () => {
      set('mute', state.mute === 'on' ? 'off' : 'on');
      draw();
    });
    const wifi = radio(
      'wifi',
      'Wi-Fi',
      '\uE701',
      () => slideOver('Wi-Fi', networks()),
      () => state.network || 'Not connected',
    );
    const bluetooth = radio('bluetooth', 'Bluetooth', '\uE702', () => slideOver('Bluetooth', devices()), deviceNames);
    const light = slider('brightness', 'Brightness', glyph('\uE706'));
    const sound = slider('volume', 'Volume', loud);
    const music = player();
    const power = el('button', { type: 'button', className: 'battery' });
    power.addEventListener('click', () => send('open', 'ms-settings:powersleep'));
    const rest = {
      draw() {
        loud.firstChild.textContent = speaker();
        loud.title = state.mute === 'on' ? 'Turn the sound on' : 'Mute';
        loud.setAttribute('aria-label', loud.title);
        power.textContent = battery();
      },
    };
    parts = { all: [wifi, bluetooth, light, sound, music, rest], resize };
    draw();
    look();
    hear();
    timer = setInterval(() => {
      look();
      hear();
    }, 2500);
    const sounds = button('icon-button', 'Sound output', [glyph('\uE7F6')], () => slideOver('Sound output', outputs()));
    const all = button('icon-button', 'Windows settings', [glyph('\uE713')], () => send('open', 'ms-settings:'));
    parts.main = el(
      'div',
      { className: 'view' },
      music.card,
      el('div', { className: 'tiles' }, wifi.tile, bluetooth.tile, ...LINKS.map(link)),
      el('div', { className: 'slides' }, light.row, sound.row),
      el('footer', {}, power, sounds, all),
    );
    page = el('div', { className: 'views' }, parts.main);
    return page;
  },
  close() {
    clearInterval(timer);
    parts.list?.close();
    parts = {};
  },
};
