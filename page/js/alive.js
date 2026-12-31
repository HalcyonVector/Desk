// Makes the wallpaper move a little: what belongs in the picture, or the weather outside when there is some.
// This file only chooses. Desk.exe draws it with Windows' own compositor (src/Life), so the page has nothing to do.
import { brightestSpot, findLights, pixelsOf } from './alive-lights.js';

// What moves in each picture.
const night = (options) => [{ kind: 'lights', ...options }];
const SCENES = {
  builtin: night({ to: 0.6, most: 50, size: 6, shooting: true }),
  mist: [{ kind: 'fog', band: [0.38, 0.66] }],
  glen: [{ kind: 'fog', band: [0.22, 0.56], strength: 0.7 }],
  ridges: [{ kind: 'fog', band: [0.4, 0.8], colour: 0xd6e4ff, strength: 0.75 }],
  ember: [{ kind: 'fog', band: [0.36, 0.72], colour: 0xffd6b2, strength: 0.75 }],
  dusk: [{ kind: 'fog', band: [0.5, 0.74], colour: 0xf0cec4, strength: 0.4 }],
  fog: [{ kind: 'fog', band: [0.2, 0.9], colour: 0xc4ced8, strength: 0.5 }],
  torii: [{ kind: 'fog', band: [0.5, 0.8], colour: 0xd2beb8, strength: 0.4 }],
  alpenglow: [{ kind: 'snow' }],
  matterhorn: [{ kind: 'snow' }],
  fuji: [{ kind: 'snow' }],
  pagoda: [{ kind: 'petals' }],
  durga: [{ kind: 'embers' }],
  neonrain: [{ kind: 'rain' }],
  taillights: [{ kind: 'rain' }],
  storm: [{ kind: 'rain', heavy: true }, { kind: 'lightning' }],
  castle: [{ kind: 'lightning' }],
  milkyway: night({ to: 0.75, most: 110, size: 5, shooting: true }),
  aurora: night({ to: 0.5, most: 60, size: 5, shooting: true }),
  camp: night({ to: 0.4, most: 60, size: 5, shooting: true }),
  startrails: night({ to: 0.65, most: 70, size: 6, shooting: true }),
  nebula: night({ most: 70, size: 9 }),
  floodlights: night({ most: 60 }),
  howrah: night({ from: 0.35, most: 90 }),
  howrahnight: night({ from: 0.2, most: 110 }),
  hooghly: night({ from: 0.72, most: 80 }),
  setu: night({ most: 70 }),
  victoria: night({ from: 0.7, most: 50 }),
  loch: night({ from: 0.35, most: 60 }),
  manhattan: night({ from: 0.45, most: 100 }),
  skyline: night({ from: 0.45, most: 80 }),
  tokyo: night({ most: 90 }),
  taxi: night({ to: 0.72, most: 130, size: 6 }),
  glacier: night({ to: 0.5, most: 80, size: 5, shooting: true }),
  tram: night({ most: 60 }),
  cliffs: [{ kind: 'fog', band: [0.15, 0.7], colour: 0xc4dce4, strength: 0.7 }],
  shinjuku: [{ kind: 'rain' }],
  trafford: night({ most: 50 }),
};
const INDOORS = new Set(['durga', 'racer', 'nebula']); // no weather in these
const SPARKS = [{ kind: 'embers' }];
// A picture of your own can say what moves in it.
const LIVES = {
  lightning: [{ kind: 'lightning' }],
  pulse: [{ kind: 'pulse' }],
  embers: SPARKS,
};

// The number the weather service gives for what is falling (WMO codes).
export function weatherScene(code) {
  if (code >= 95) return [{ kind: 'rain', heavy: true }, { kind: 'lightning' }];
  if ((code >= 71 && code <= 77) || code === 85 || code === 86) return [{ kind: 'snow' }];
  if (code >= 51 && code <= 82) return [{ kind: 'rain', heavy: [65, 67, 82].includes(code) }];
  if (code === 45 || code === 48) return [{ kind: 'fog', band: [0.2, 0.95], strength: 0.6 }];
  return null;
}

// `glow`: one of your own photos, which get sparks and no weather. `life`: what one of your own pictures asks for.
export function sceneOf(picture, { code = null, glow = false, life } = {}) {
  if (LIVES[life]) return LIVES[life];
  const outside = code === null || glow || INDOORS.has(picture) ? null : weatherScene(code);
  return outside || SCENES[picture] || (glow ? SPARKS : null);
}

/* ---------- from the picture to the screen ---------- */

// The picture fills the screen and is cut like `.wall` in styles.css: at 50% and 42%. All from 0 to 1.
function placer(picture) {
  const grown = Math.max(innerWidth / picture.naturalWidth, innerHeight / picture.naturalHeight);
  const wide = (picture.naturalWidth * grown) / innerWidth;
  const high = (picture.naturalHeight * grown) / innerHeight;
  return ({ x, y, ...rest }) => ({ ...rest, x: (1 - wide) * 0.5 + x * wide, y: (1 - high) * 0.42 + y * high });
}

// A light behind the clock would seem to shine on the numbers.
function besideClock({ x, y }) {
  const clock = document.querySelector('#clock')?.getBoundingClientRect();
  if (!clock?.width) return true;
  const across = x * innerWidth;
  const down = y * innerHeight;
  return across < clock.left || across > clock.right || down < clock.top || down > clock.bottom;
}

const MAKERS = {
  lights: ({ size = 7, shooting = false, ...where }, { picture, place }) => {
    const at = findLights(pixelsOf(picture), where).map(place).filter(besideClock);
    return { size, shooting, at };
  },
  fog: ({ band, colour = 0xe2ecf0, strength = 0.8 }, { place }) => ({
    top: place({ x: 0, y: band[0] }).y,
    bottom: place({ x: 0, y: band[1] }).y,
    colour,
    strength,
  }),
  pulse: ({ size = 0.24 }, { picture, place }) => ({ size, ...place(brightestSpot(pixelsOf(picture))) }),
};

function forScreen({ kind, ...options }, stage) {
  return { kind, ...(MAKERS[kind]?.(options, stage) ?? options) };
}

/* ---------- playing ---------- */

const still = matchMedia('(prefers-reduced-motion: reduce)');
let playing = '';

export function stopLife() {
  if (playing) window.desk.send('life', []);
  playing = '';
}

// `picture`: the image element that is on screen. Asking for what is playing already changes nothing.
export function bringToLife(picture, id, { on, ...about }) {
  const scene = on && !still.matches && picture.naturalWidth ? sceneOf(id, about) : null;
  if (!scene) {
    stopLife();
    return;
  }
  const key = JSON.stringify([id, innerWidth, innerHeight, scene]);
  if (playing === key) return;
  playing = key;
  const stage = { picture, place: placer(picture) };
  window.desk.send(
    'life',
    scene.map((effect) => forScreen(effect, stage)),
  );
  leaveOut(true);
}

/* ---------- widgets stay dry ---------- */

const ON_TOP = [
  '.widget-layer .widget',
  '.w-toast',
  '.profiles',
  '.round-btn',
  '.search',
  '.match-board',
  '.goal',
  '.menu:not([hidden])',
  'dialog[open]',
].join();
const SETTLES = 320; // panels move for a moment when they open
let told = '';
let waiting = 0;

function leaveOut(again = false) {
  if (!playing) return;
  const share = (length, all) => Math.round((length / all) * 1e4) / 1e4;
  const places = [...document.querySelectorAll(ON_TOP)]
    .filter((part) => part.checkVisibility({ opacityProperty: true, visibilityProperty: true }))
    .map((part) => part.getBoundingClientRect())
    .filter((box) => box.width && box.height)
    .map((box) => ({
      left: share(box.left, innerWidth),
      top: share(box.top, innerHeight),
      right: share(box.right, innerWidth),
      bottom: share(box.bottom, innerHeight),
    }));
  const now = JSON.stringify(places);
  if (now === told && !again) return;
  told = now;
  window.desk.send('lifeout', places);
}

function changed() {
  if (!playing || waiting) return;
  waiting = setTimeout(() => {
    waiting = 0;
    leaveOut();
    setTimeout(leaveOut, SETTLES);
  }, 60);
}

new MutationObserver(changed).observe(document.body, {
  subtree: true,
  attributeFilter: ['class', 'style', 'hidden', 'open'],
});
new MutationObserver(changed).observe(document.body, { childList: true });
