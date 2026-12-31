// The wallpaper that changes by itself, like the lock screen's. Each mode has its own choice (`wallTurn`), and every
// picture gets its turn before one comes back. The next start's picture is chosen ahead (`wallNext`), so Desk.exe can
// have it ready and the start never waits for it.
const HOUR = 3600000;

export const TURNS = [
  { value: 'off', label: 'Never' },
  { value: 'scene', label: 'Daylight' },
  { value: 'hour', label: 'Hourly' },
  { value: 'day', label: 'Daily' },
  { value: 'unlock', label: 'Unlock' },
];
const HINTS = {
  off: 'Stays on the picture you choose',
  scene: 'Mist in the morning, the glen by day, dusk around sunset, starlit mountains at night',
  hour: 'A new picture every hour',
  day: 'A new picture every day',
  unlock: 'A new picture each time you unlock the laptop or start it',
};
const rotates = (mode) => ['hour', 'day', 'unlock'].includes(mode.wallTurn);

export const turnOf = (mode) => (mode.wallAuto ? 'scene' : mode.wallTurn || 'off');
export const turnHint = (mode) => HINTS[turnOf(mode)] + (rotates(mode) ? '. Untick the ones you want left out' : '');

export function setTurn(mode, turn, now = Date.now()) {
  mode.wallAuto = turn === 'scene';
  mode.wallTurn = turn === 'scene' ? 'off' : turn;
  mode.wallTurnedAt = now;
  if (turn !== 'unlock') delete mode.wallNext;
}

export function turnDue(mode, now = new Date()) {
  const last = mode.wallTurnedAt || 0;
  if (mode.wallTurn === 'hour') return now - last >= HOUR;
  if (mode.wallTurn === 'day') return new Date(last).toDateString() !== now.toDateString();
  return false;
}

// `all` below: every picture except those the other modes are using, so two modes never look the same.
const allowed = (mode, all) => all.filter((id) => id !== mode.wallpaper && !(mode.wallSkip || []).includes(id));

export function nextPicture(mode, all, random = Math.random) {
  const choices = allowed(mode, all);
  const fresh = choices.filter((id) => !(mode.wallSeen || []).includes(id));
  const from = fresh.length ? fresh : choices;
  return from[Math.floor(random() * from.length)] || mode.wallpaper;
}

export function show(mode, id, all, now = Date.now()) {
  const seen = [...(mode.wallSeen || []), id];
  mode.wallSeen = all.every((other) => seen.includes(other) || (mode.wallSkip || []).includes(other)) ? [id] : seen;
  mode.wallpaper = id;
  mode.wallTurnedAt = now;
  delete mode.wallNext;
}

// The picture the next start opens with, when it is not the one showing now.
export function planNext(mode, all) {
  if (mode.wallTurn !== 'unlock') return null;
  if (!allowed(mode, all).includes(mode.wallNext)) mode.wallNext = nextPicture(mode, all);
  return mode.wallNext;
}

/* ---------- telling Desk.exe ---------- */

const JPEG_QUALITY = 0.9;

// Your own photos live in the page's storage. Desk.exe gets a copy the size of the screen, once.
async function giveOwn(id, load) {
  if (await window.desk.ask('ownpicture?', 'ownpicture', id)) return true;
  const blob = await load(id);
  if (!blob) return false;
  const photo = await createImageBitmap(blob);
  const scale = Math.min(
    1,
    Math.max((innerWidth * devicePixelRatio) / photo.width, (innerHeight * devicePixelRatio) / photo.height),
  );
  const canvas = document.createElement('canvas');
  canvas.width = Math.round(photo.width * scale);
  canvas.height = Math.round(photo.height * scale);
  canvas.getContext('2d').drawImage(photo, 0, 0, canvas.width, canvas.height);
  photo.close();
  window.desk.send('ownpicture', { id, jpeg: canvas.toDataURL('image/jpeg', JPEG_QUALITY).split(',')[1] });
  return true;
}

let latest = 0;
// `builtin` gives a built-in picture's file, `load` the photo behind one of yours.
export async function tellPictures(now, next, { builtin, load }) {
  const turn = ++latest;
  const nameOf = async (id) => builtin(id) || ((await giveOwn(id, load)) ? `own-picture/${id}.jpg` : null);
  const names = { now: await nameOf(now), next: next && (await nameOf(next)) };
  if (names.now && turn === latest) window.desk.send('poster', names);
}

/* ---------- the tick on each picture in Settings ---------- */

// Puts a picture and its tick side by side: a button can't hold another button.
export function withTick(tile, id, mode, changed) {
  if (!rotates(mode)) return tile;
  const cell = document.createElement('div');
  cell.className = 'wall-cell';
  const tick = document.createElement('button');
  tick.type = 'button';
  tick.className = 'wall-tick';
  const draw = () => {
    const included = !(mode.wallSkip || []).includes(id);
    cell.classList.toggle('left-out', !included);
    tick.setAttribute('aria-pressed', String(included));
    tick.setAttribute('aria-label', `Include ${tile.title}`);
    tick.title = included ? 'Leave this one out' : 'Include this one';
  };
  tick.addEventListener('click', () => {
    const skip = mode.wallSkip || [];
    mode.wallSkip = skip.includes(id) ? skip.filter((other) => other !== id) : [...skip, id];
    draw();
    changed();
  });
  draw();
  cell.append(tile, tick);
  return cell;
}
