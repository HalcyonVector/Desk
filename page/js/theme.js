// The wallpapers drawn for Desk, and the colours everything on screen takes from the wallpaper that is showing.
import { hslToRgb, rgbToHsl } from './palette.js';

// accent: buttons, marks and lines. second: small details. shade: the glass of widgets, as red, green and blue.
const DRAWN = {
  castle: { name: 'Iron Castle', accent: '#86e08f', second: '#d9b45f', shade: [8, 20, 14], clockTop: 13, clockFade: 0 },
  reactor: {
    name: 'Reactor Core',
    accent: '#86e2ff',
    second: '#e0a85a',
    shade: [30, 8, 11],
    clockTop: 25,
    clockFade: 0,
  },
  rooftops: {
    name: 'Rooftop Web',
    accent: '#ff7a84',
    second: '#8fb8ff',
    shade: [14, 11, 32],
    clockTop: 14,
    clockFade: 0,
  },
  rainbow: {
    name: 'Rainbow Bridge',
    accent: '#ffd27a',
    second: '#b9a2ff',
    shade: [20, 14, 40],
    clockTop: 12,
    clockFade: 0,
  },
  stadium: {
    name: 'Match Night',
    accent: '#ff7a66',
    second: '#f6d37a',
    shade: [34, 7, 10],
    clockTop: 13,
    clockFade: 0,
  },
  scarf: { name: 'Newton Heath', accent: '#f3c451', second: '#7fd3a0', shade: [5, 24, 15], clockTop: 16, clockFade: 0 },
  road: { name: 'Night Drive', accent: '#ff9c78', second: '#6ad8ff', shade: [22, 11, 36], clockTop: 13, clockFade: 0 },
  hairpin: {
    name: 'Mountain Pass',
    accent: '#ffb08a',
    second: '#9fd6ea',
    shade: [9, 23, 31],
    clockTop: 12,
    clockFade: 0,
  },
  summer: {
    name: 'Summer Train',
    accent: '#96d6ff',
    second: '#ffb48f',
    shade: [8, 34, 56],
    clockTop: 13,
    clockFade: 0,
  },
  torii: { name: 'Torii Lake', accent: '#ffa79b', second: '#ffe0b0', shade: [38, 20, 44], clockTop: 10, clockFade: 0 },
  howrah: {
    name: 'Howrah Evening',
    accent: '#ffc06e',
    second: '#ff94a0',
    shade: [38, 14, 36],
    clockTop: 10,
    clockFade: 0,
  },
};
const FLAT = ['reactor', 'scarf']; // nothing stands in front of the clock
const USUAL = { accent: '#9fe3d2', second: '#ffc495', shade: [8, 12, 14] };

export const drawnWallpapers = () =>
  Object.fromEntries(
    Object.entries(DRAWN).map(([id, { name, clockTop, clockFade }]) => {
      const file = `assets/wallpaper-${id}`;
      const front = FLAT.includes(id) ? {} : { fg: `${file}-fg.webp` };
      return [id, { name, drawn: true, bg: `${file}.jpg`, ...front, thumb: `${file}-thumb.jpg`, clockTop, clockFade }];
    }),
  );

const numbers = (hex) => [1, 3, 5].map((from) => parseInt(hex.slice(from, from + 2), 16));
const apart = (one, other) => Math.min(Math.abs(one - other), 360 - Math.abs(one - other));

const toHex = (hue, saturation, light) =>
  '#' +
  hslToRgb(hue, saturation, light)
    .map((value) => Math.round(value).toString(16).padStart(2, '0'))
    .join('');

// pictureColors fills up its five places with these when a picture has fewer colours. They are not in the picture.
const FILLERS = ['#ffd6aa', '#d6c4ff', '#ffaa96', '#bee2ff', '#f0f0f0'];

// Vivid colours count, and so does how much of the picture they cover: the palette starts with the largest.
const strength = ([, saturation, , place]) => saturation * (1 - place * 0.16);

// For a photo: its liveliest colour, made light enough to read, and glass with a hint of the same colour.
export function fromPicture(palette) {
  const all = palette
    .filter((hex) => !FILLERS.includes(hex))
    .map((hex, place) => [...rgbToHsl(...numbers(hex)), place])
    .filter(([, saturation]) => saturation > 0.22)
    .sort((a, b) => strength(b) - strength(a));
  if (!all.length) return USUAL;
  const [hue, saturation] = all[0];
  const other = all.find(([its]) => apart(its, hue) > 40);
  const lively = (value) => Math.max(0.5, Math.min(0.85, value));
  return {
    accent: toHex(hue, lively(saturation), 0.76),
    second: other ? toHex(other[0], lively(other[1]), 0.78) : USUAL.second,
    shade: numbers(toHex(hue, 0.35, 0.07)),
  };
}

export const coloursFor = (wallpaper, palette) => DRAWN[wallpaper] || fromPicture(palette);

let told = '';
export function wear(colours) {
  const { accent, second, shade } = colours || USUAL;
  const [hue] = rgbToHsl(...numbers(accent));
  const root = document.documentElement.style;
  root.setProperty('--tint', accent);
  root.setProperty('--tint-2', second);
  root.setProperty('--tint-soft', `color-mix(in srgb, ${accent} 72%, #fff)`);
  root.setProperty('--tint-ink', toHex(hue, 0.5, 0.11));
  root.setProperty('--shade', shade.join(' '));
  if (told === accent) return;
  told = accent;
  window.desk.send('tint', accent); // for the notch and the dock, which Desk.exe draws
}
