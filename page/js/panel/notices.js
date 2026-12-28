// Notifications above, and below them a month with your classes and events.
import { appIcon, ask, button, el, glyph, send } from './parts.js';

const pad = (number) => String(number).padStart(2, '0');
const keyOf = (day) => `${day.getFullYear()}-${pad(day.getMonth() + 1)}-${pad(day.getDate())}`;
const plus = (day, days) => new Date(day.getFullYear(), day.getMonth(), day.getDate() + days);
const say = (day, how) => day.toLocaleDateString('en-GB', how);

let twentyFour = false;
let resize = () => {};

/* ---------- notifications ---------- */

function clock(at) {
  const time = new Date(at);
  const today = keyOf(time) === keyOf(new Date());
  const hour = time.toLocaleTimeString('en-GB', { hour: 'numeric', minute: '2-digit', hour12: !twentyFour });
  return today ? hour : say(time, { day: 'numeric', month: 'short' });
}

function notice(one, drop) {
  const words = el('span', {}, el('b', { textContent: one.title || one.app }), el('small', { textContent: one.text }));
  const card = el(
    'div',
    { className: 'notice' },
    button('open-notice', one.title || one.app, [words, el('time', { textContent: clock(one.at) })], () => {
      send('dismiss', [one.id]);
      if (one.appId) send('launch', one.appId);
    }),
    button('icon-button', 'Clear', [glyph('\uE711')], () => drop([one])),
  );
  return card;
}

function message(text, act, click) {
  const more = el('button', { type: 'button', className: 'more', textContent: act });
  more.addEventListener('click', click);
  return el('div', { className: 'message' }, el('p', { className: 'quiet', textContent: text }), more);
}

function drawNotices(box, { off, allowed, list }) {
  const settings = () => send('open', 'ms-settings:notifications');
  const head = el('header', {}, el('h2', { textContent: 'Notifications' }));
  box.replaceChildren(head);
  if (off)
    box.append(
      message('Notifications are turned off in Windows, so there is nothing to show.', 'Open the setting', settings),
    );
  else if (!allowed)
    box.append(
      message('Windows does not let Desk read notifications.', 'Open the setting', () =>
        send('open', 'ms-settings:privacy-notifications'),
      ),
    );
  else if (!list.length) box.append(el('p', { className: 'quiet', textContent: 'No new notifications' }));
  if (off || !allowed || !list.length) return;
  const drop = (some) => {
    send(
      'dismiss',
      some.map((one) => one.id),
    );
    drawNotices(box, { off, allowed, list: list.filter((one) => !some.includes(one)) });
    resize();
  };
  const clear = el('button', { type: 'button', className: 'more', textContent: 'Clear all' });
  clear.addEventListener('click', () => drop(list));
  head.append(clear);
  const scroller = el('div', { className: 'notice-list' });
  for (const [app, some] of Map.groupBy(list, (one) => one.app || 'Other')) {
    const icon = some[0].appId ? appIcon(some[0].appId, app) : null;
    scroller.append(el('h3', {}, icon, app), ...some.map((one) => notice(one, drop)));
  }
  box.append(scroller);
}

/* ---------- the month ---------- */

function calendar() {
  let chosen = plus(new Date(), 0);
  let month = new Date(chosen.getFullYear(), chosen.getMonth(), 1);
  let events = {};
  const title = el('h2');
  const grid = el('div', { className: 'month' });
  const plans = el('ul', { className: 'plans' });
  const turn = (by) => () => {
    month = new Date(month.getFullYear(), month.getMonth() + by, 1);
    draw();
    read();
  };

  // Six weeks from the Monday on or before the 1st, so the panel keeps its height.
  const first = () => plus(month, -((month.getDay() + 6) % 7));

  function cell(day) {
    const key = keyOf(day);
    const plansThen = events[key] || [];
    const made = el('button', {
      type: 'button',
      textContent: day.getDate(),
      'aria-pressed': String(key === keyOf(chosen)),
      'aria-label':
        say(day, { weekday: 'long', day: 'numeric', month: 'long' }) +
        (plansThen.length ? `, ${plansThen.length} planned` : ''),
    });
    made.classList.toggle('out', day.getMonth() !== month.getMonth());
    made.classList.toggle('today', key === keyOf(new Date()));
    made.classList.toggle('busy', plansThen.length > 0);
    made.addEventListener('click', () => {
      chosen = day;
      draw();
    });
    return made;
  }

  function draw() {
    title.textContent = say(month, { month: 'long', year: 'numeric' });
    const from = first();
    const names = ['M', 'T', 'W', 'T', 'F', 'S', 'S'].map((name) =>
      el('span', { textContent: name, 'aria-hidden': 'true' }),
    );
    grid.replaceChildren(...names, ...Array.from({ length: 42 }, (_, i) => cell(plus(from, i))));
    const then = events[keyOf(chosen)] || [];
    const rows = then.map((plan) =>
      el('li', {}, el('b', { textContent: plan.title }), el('small', { textContent: plan.when })),
    );
    plans.replaceChildren(...(rows.length ? rows : [el('li', { className: 'quiet', textContent: 'Nothing planned' })]));
  }

  async function read() {
    const from = first();
    events = { ...events, ...(await ask('agenda', { from: keyOf(from), days: 42 })) };
    draw();
  }

  draw();
  read();
  const day = el('div', { className: 'day' }, plans);
  const full = el('button', { type: 'button', className: 'more', textContent: 'Open the calendar' });
  full.addEventListener('click', () => send('calendar'));
  const back = button('icon-button', 'Previous month', [glyph('\uE70E')], turn(-1));
  const next = button('icon-button', 'Next month', [glyph('\uE70D')], turn(1));
  return el('section', { className: 'calendar' }, el('header', {}, title, back, next), grid, day, full);
}

export const notices = {
  width: 364,
  async open(setup, tellSize) {
    twentyFour = setup.twentyFour;
    resize = tellSize;
    const box = el('section', { className: 'notices-box' });
    drawNotices(box, await ask('notices'));
    return el('div', {}, box, calendar());
  },
  close: () => (resize = () => {}),
};
