// What follows the clock: the wallpaper, the mode, and the date on the Calendar icon.
import { sceneFor } from './sky.js';

export { sceneFor };
const mins = (t) => {
  const [h, m] = String(t).split(':').map(Number);
  return h * 60 + (m || 0);
};
export const DEFAULT_HOURS = { on: false, from: '09:00', to: '17:00', days: [1, 2, 3, 4, 5] };

// 'work' or 'chill' for this moment, or null when modes don't follow the clock.
export function modeFor(hours, when = new Date()) {
  if (!hours?.on) return null;
  const at = when.getHours() * 60 + when.getMinutes(),
    a = mins(hours.from),
    b = mins(hours.to),
    day = when.getDay();
  const late = a > b && at < b; // past midnight, so it belongs to the day before
  const inside = a <= b ? at >= a && at < b : at >= a || at < b;
  return inside && hours.days.includes(late ? (day + 6) % 7 : day) ? 'work' : 'chill';
}

export function hoursRow(el, get, changed) {
  const h = get();
  el.innerHTML =
    '<div class="s-label"><div class="s-title">Work hours</div><div class="s-hint">You can still switch by hand. It changes again at the next start or end.</div></div><div class="rt-row"><label>From <input class="w-input" type="time"></label><label>to <input class="w-input" type="time"></label></div><div class="dk-days" role="group" aria-label="Work days"></div>';
  const [from, to] = el.querySelectorAll('input'),
    days = el.querySelector('.dk-days');
  from.value = h.from;
  to.value = h.to;
  from.addEventListener('change', () => {
    if (from.value) {
      get().from = from.value;
      changed();
    }
  });
  to.addEventListener('change', () => {
    if (to.value) {
      get().to = to.value;
      changed();
    }
  });
  [
    [1, 'Mon'],
    [2, 'Tue'],
    [3, 'Wed'],
    [4, 'Thu'],
    [5, 'Fri'],
    [6, 'Sat'],
    [0, 'Sun'],
  ].forEach(([d, name]) => {
    const b = document.createElement('button');
    b.type = 'button';
    b.className = 'w-chip';
    b.textContent = name;
    b.setAttribute('aria-pressed', String(h.days.includes(d)));
    b.addEventListener('click', () => {
      const x = get(),
        on = !x.days.includes(d);
      x.days = on ? [...x.days, d] : x.days.filter((y) => y !== d);
      b.setAttribute('aria-pressed', String(on));
      changed();
    });
    days.append(b);
  });
}

// Google's own icon is a fixed picture that always shows the same date, so Desk draws today's.
export const hasDate = (app) => /^https:\/\/calendar\.google\.com\//.test(app.url) && app.icon?.source !== 'custom';
let drawn = { day: '', src: '' };
export function dateIcon() {
  const now = new Date(),
    day = now.toDateString();
  if (drawn.day === day) return drawn.src;
  const c = document.createElement('canvas'),
    s = (c.width = c.height = 160),
    g = c.getContext('2d');
  g.fillStyle = '#fff';
  g.fillRect(0, 0, s, s);
  g.textAlign = 'center';
  g.fillStyle = '#d93025';
  g.font = '600 30px Inter, "Segoe UI", sans-serif';
  g.fillText(now.toLocaleDateString(undefined, { weekday: 'short' }), s / 2, 44);
  g.fillStyle = '#1f1f1f';
  g.font = '400 88px Inter, "Segoe UI", sans-serif';
  g.fillText(String(now.getDate()), s / 2, 128);
  drawn = { day, src: c.toDataURL('image/png') };
  return drawn.src;
}
