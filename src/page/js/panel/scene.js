// The left side of Start: a piece of your wallpaper with the clock behind its mountains, as on the home screen,
// what comes next in your calendar, and the buttons for the laptop itself.
import { ask, button, el, glyph, openMenu, send } from './parts.js';

const PHONE = 'Microsoft.YourPhone_8wekyb3d8bbwe!App';
const POWER = [
  ['Lock', 'lock'],
  ['Sleep', 'sleep'],
  ['Hibernate', 'hibernate'],
  ['Shut down', 'off'],
  ['Restart', 'restart'],
  ['Sign out', 'signout'],
];
const AHEAD = 14; // days to look for the next plan

const pad = (number) => String(number).padStart(2, '0');
const keyOf = (day) => `${day.getFullYear()}-${pad(day.getMonth() + 1)}-${pad(day.getDate())}`;
const say = (day, how) => day.toLocaleDateString('en-GB', how);

let next = null; // the last answer, shown at once the next time Start opens
let ticking;

function dayName(key) {
  const day = new Date(key + 'T00:00');
  const days = Math.round((day - new Date().setHours(0, 0, 0, 0)) / 86400000);
  if (days < 2) return days ? 'Tomorrow' : 'Today';
  return say(day, days < 7 ? { weekday: 'long' } : { weekday: 'short', day: 'numeric', month: 'short' });
}

async function findNext() {
  const all = await ask('agenda', { from: keyOf(new Date()), days: AHEAD });
  next = null;
  for (const key of Object.keys(all).sort()) {
    const plan = all[key].find((one) => one.ends > Date.now());
    if (!plan) continue;
    next = { title: plan.title, when: `${dayName(key)}, ${plan.when.replace(/^All day$/, 'all day')}` };
    return;
  }
}

function picture(wall) {
  const front = el('img', { src: wall.replace('.jpg', '-fg.webp'), alt: '', className: 'front', draggable: false });
  front.addEventListener('error', () => front.remove()); // not every wallpaper has a front layer
  return [el('img', { src: wall, alt: '', draggable: false }), front];
}

function buttons(you, hasPhone) {
  const face = you.picture
    ? el('img', { src: you.picture, alt: '' })
    : el('span', { className: 'letter', textContent: you.name.slice(0, 1) });
  const power = button('icon-button', 'Power', [glyph('\uE7E8')], () => {
    const area = power.getBoundingClientRect();
    const items = POWER.map(([label, choice]) => [label, () => send('power', choice)]);
    openMenu(items, area.left - 60, area.top - 180);
  });
  return el(
    'div',
    { className: 'laptop' },
    button('icon-button face', you.name, [face], () => send('open', 'ms-settings:yourinfo')),
    hasPhone ? button('icon-button', 'Phone Link', [glyph('\uE8EA')], () => send('launch', PHONE)) : null,
    button('icon-button', 'Windows settings', [glyph('\uE713')], () => send('open', 'ms-settings:')),
    power,
  );
}

export function scene({ wall, twentyFour }, you, apps) {
  const [back, front] = picture(wall);
  const time = el('div', { className: 'time' });
  const date = el('div', { className: 'date' });
  const plan = el('button', { type: 'button', className: 'next' }, el('small'), el('b'));
  plan.addEventListener('click', () => send('calendar'));

  function tick() {
    const now = new Date();
    const hour = twentyFour ? pad(now.getHours()) : now.getHours() % 12 || 12;
    time.textContent = `${hour}:${pad(now.getMinutes())}`;
    date.textContent = say(now, { weekday: 'long', day: 'numeric', month: 'long' });
  }
  function showNext() {
    plan.firstChild.textContent = next ? next.when : `Next ${AHEAD} days`;
    plan.lastChild.textContent = next ? next.title : 'Nothing planned';
  }
  tick();
  showNext();
  ticking = setInterval(tick, 1000);
  findNext().then(showNext);
  const hasPhone = apps.some((app) => app.id === PHONE);
  return el(
    'aside',
    { className: 'scene' },
    back,
    date,
    time,
    front,
    el('div', { className: 'low' }, plan, buttons(you, hasPhone)),
  );
}

export const leaveScene = () => clearInterval(ticking);
