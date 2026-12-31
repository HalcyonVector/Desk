// The colours everything on screen takes from the wallpaper that is showing.
import { hslToRgb, rgbToHsl } from './palette.js';

// accent: buttons, marks and lines. second: small details. shade: the glass of widgets, as red, green and blue.
const USUAL = { accent: '#9fe3d2', second: '#ffc495', shade: [8, 12, 14] };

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
export function coloursFor(palette) {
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
