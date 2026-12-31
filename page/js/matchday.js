// The day Manchester United play: Old Trafford behind everything, red glass, and a scoreboard under the clock.
// Desk.exe follows the match for the notch and tells the page about it from twelve hours before kick-off.
import { celebrate } from './celebrate.js';

export const PICTURE = 'trafford';
const COLOURS = { accent: '#ffb1a3', second: '#ffd37a', shade: [44, 7, 11] };
const SECOND = 1000;

let match = null; // { id, home, opponent, league, venue, start, playing, over, clock, ours, theirs }
let board = null;
let timer = 0;
let desk = null; // { settings(), save(), changed() }

const wanted = () => match && desk && !desk.settings().matchOff && desk.settings().matchSkip !== match.id;

// What the wallpaper and the colours should be now, or null on every other day.
export const matchLook = () => (wanted() ? { picture: PICTURE, colours: COLOURS } : null);

// Back to the usual desktop until the next match.
export function skipMatch() {
  if (!wanted()) return;
  desk.settings().matchSkip = match.id;
  desk.save();
  refresh();
}

/* ---------- words ---------- */

const two = (number) => String(number).padStart(2, '0');

export function untilKickOff(milliseconds) {
  const seconds = Math.max(0, Math.ceil(milliseconds / SECOND));
  return `${Math.floor(seconds / 3600)}:${two(Math.floor(seconds / 60) % 60)}:${two(seconds % 60)}`;
}

export function resultWords({ ours, theirs }) {
  if (ours === theirs) return 'Full time, a draw';
  return ours > theirs ? 'Full time, United win' : 'Full time';
}

// What stands in the middle of the board, and the small line under it.
export function middleOf(its, now) {
  const score = its.home ? `${its.ours} - ${its.theirs}` : `${its.theirs} - ${its.ours}`;
  if (its.over) return { big: score, small: resultWords(its) };
  if (its.playing) return { big: score, small: its.clock || 'Playing' };
  const left = its.start - now;
  return left > 0 ? { big: untilKickOff(left), small: 'to kick-off' } : { big: 'Now', small: 'kick-off' };
}

/* ---------- the board ---------- */

const part = (className, text = '') => Object.assign(document.createElement('div'), { className, textContent: text });

function build() {
  board = part('match-board');
  board.setAttribute('role', 'group');
  const left = part('mb-side');
  const right = part('mb-side');
  const middle = part('mb-middle');
  middle.append(part('mb-big'), part('mb-small'));
  const close = document.createElement('button');
  close.type = 'button';
  close.className = 'mb-close';
  close.title = 'Back to my usual desktop';
  close.setAttribute('aria-label', close.title);
  close.addEventListener('click', skipMatch);
  board.append(left, middle, right, part('mb-foot'), close);
  document.body.append(board);
}

function draw() {
  const [left, middle, right, foot] = board.children;
  left.textContent = match.home ? 'Man United' : match.opponent;
  right.textContent = match.home ? match.opponent : 'Man United';
  left.classList.toggle('us', match.home);
  right.classList.toggle('us', !match.home);
  const start = new Date(match.start);
  const hour12 = !desk.settings().clock24;
  const when = start.toLocaleTimeString('en-GB', { hour: 'numeric', minute: '2-digit', hour12 });
  const today = start.toDateString() === new Date().toDateString();
  foot.textContent = [match.league, match.venue, `${today ? '' : 'tomorrow '}${when}`].filter(Boolean).join('  |  ');
  board.setAttribute('aria-label', `${left.textContent} against ${right.textContent}`);
  place();
  tick();
  return middle;
}

// Half way between the clock and the search bar, where no widget is put.
function place() {
  const clock = document.querySelector('#clock')?.getBoundingClientRect();
  const search = document.querySelector('.search .sr-bar')?.getBoundingClientRect();
  const top = clock?.height ? clock.bottom - clock.height * 0.17 : innerHeight * 0.5;
  const bottom = search?.height ? search.top : innerHeight * 0.76;
  board.style.top = `${Math.round(Math.max(top + 12, (top + bottom - board.offsetHeight) / 2))}px`;
}

function tick() {
  clearTimeout(timer);
  if (!board || document.hidden) return;
  const { big, small } = middleOf(match, Date.now());
  const [bigPart, smallPart] = board.querySelector('.mb-middle').children;
  if (bigPart.textContent !== big) bigPart.textContent = big;
  if (smallPart.textContent !== small) smallPart.textContent = small;
  if (!match.playing && !match.over && match.start > Date.now())
    timer = setTimeout(tick, SECOND - (Date.now() % SECOND));
}

function refresh() {
  if (wanted()) {
    if (!board) build();
    draw();
  } else {
    clearTimeout(timer);
    board?.remove();
    board = null;
  }
  desk.changed();
}
export const refreshMatch = () => desk && refresh();

/* ---------- news ---------- */

// A goal or a win is worth a moment. Desk can start in the middle of a match, and what came before is not news.
export function momentOf(before, now) {
  if (!before || !now || before.id !== now.id) return null;
  if (now.over && !before.over && now.ours > now.theirs) return 'United win';
  return before.playing && now.ours > before.ours ? 'Goal' : null;
}

function take(next) {
  const moment = momentOf(match, next);
  match = next;
  refresh();
  if (moment && wanted() && !document.hidden) celebrate(moment, middleOf(match, Date.now()).big);
}

export function startMatchday(given) {
  desk = given;
  document.addEventListener('desk-match', (e) => take(e.detail));
  document.addEventListener('visibilitychange', () => board && tick());
  addEventListener('resize', () => board && place());
  window.desk.send('match?');
}
