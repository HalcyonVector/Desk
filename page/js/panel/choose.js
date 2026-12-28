// The lists behind quick settings' arrows: Wi-Fi networks, Bluetooth devices, and speakers and headphones.
import { ask, button, el, glyph, send } from './parts.js';

const BARS = ['\uE872', '\uE873', '\uE874', '\uE701']; // weak to full
const PATIENCE = 15000; // milliseconds before a device that doesn't answer counts as failed
const SHORTEST_PASSWORD = 8; // the rule for Wi-Fi

const bars = (signal) => BARS[Math.min(3, Math.floor(signal / 25))];
// The full sign stays faintly behind, so a weak network doesn't look like a stray dot.
const signalSign = (sign) => el('span', { className: 'signal' }, glyph(BARS.at(-1)), glyph(sign));

// sign: a character of Windows' icon font, or an element.
function choice(sign, name, note, on, click) {
  const words = el('span', {}, el('b', { textContent: name }), note ? el('small', { textContent: note }) : null);
  const picture = typeof sign === 'string' ? glyph(sign) : sign;
  const row = el('button', { type: 'button', className: 'choice', 'aria-pressed': String(on) }, picture, words);
  if (on) row.append(glyph('\uE73E'));
  row.addEventListener('click', click);
  return row;
}

// The bottom of a list, where the switches have theirs.
const settingsLink = (name, address) =>
  el(
    'footer',
    {},
    button('battery', name, [name], () => send('open', address), false),
  );

const quiet = (text) => el('p', { className: 'quiet', textContent: text });

// Reads the list again and again while it is open. The rows are made anew only when something changed, so that
// the keyboard's place isn't lost, and never while something is being typed. What it showed last time is there at
// once, until the first answer comes.
const shownLast = new Map(); // list name -> what was read
function living(name, read, build, foot, typing = () => false) {
  const known = shownLast.get(name);
  const box = el('div', { className: 'choices', role: 'group' }, ...(known ? build(known) : [quiet('Looking...')]));
  let last = known ? JSON.stringify(known) : '';
  function draw(now) {
    const state = JSON.stringify(now);
    if (state === last || !box.isConnected) return;
    last = state;
    shownLast.set(name, now);
    const at = [...box.children].indexOf(document.activeElement);
    const scrolled = box.scrollTop;
    box.replaceChildren(...build(now));
    box.scrollTop = scrolled;
    box.children[at]?.focus({ preventScroll: true });
  }
  async function look() {
    if (typing()) return;
    const now = await read();
    if (!typing()) draw(now);
  }
  const timer = setInterval(look, 2000);
  setTimeout(look);
  return { box, foot, look, close: () => clearInterval(timer) };
}

/* ---------- Wi-Fi ---------- */

function passwordForm(name, join, cancel) {
  const input = el('input', {
    type: 'password',
    placeholder: 'Password',
    'aria-label': `Password for ${name}`,
    autocomplete: 'off',
    spellcheck: false,
    maxLength: 64,
  });
  const see = button('icon-button', 'Show password', [glyph('\uE7B3')], () => {
    input.type = input.type === 'password' ? 'text' : 'password';
    see.setAttribute('aria-pressed', String(input.type === 'text'));
    input.focus();
  });
  const go = el('button', { type: 'submit', className: 'more', textContent: 'Connect', disabled: true });
  const form = el('form', { className: 'password' }, input, see, go);
  input.addEventListener('input', () => {
    go.disabled = input.value.length < SHORTEST_PASSWORD;
  });
  form.addEventListener('submit', (event) => {
    event.preventDefault();
    if (!go.disabled) join(input.value);
  });
  form.addEventListener('keydown', (event) => {
    if (event.key !== 'Escape') return;
    event.stopPropagation(); // it would close the whole panel
    cancel();
  });
  return form;
}

export function networks() {
  let asking = null; // the row that has the password field open
  let trying = null; // { name, fresh, failed }

  async function read() {
    const found = await ask('networks');
    if (found.error) return found;
    // A signal is never quite still. Only the number of bars counts as a change.
    const all = found.networks.map(({ signal, ...rest }) => ({ ...rest, sign: bars(signal) }));
    return { all, trying: trying && { ...trying } };
  }

  function stopAsking() {
    if (!asking) return;
    const { form, row } = asking;
    asking = null;
    form.remove();
    row.focus();
  }

  async function join(network, password) {
    trying = { name: network.name, fresh: !network.saved, failed: false };
    const mine = trying;
    stopAsking();
    const answer = ask('join', { name: network.name, password });
    list.look();
    const joined = await answer;
    if (trying !== mine) return;
    if (joined) trying = null;
    else trying.failed = true;
    list.look();
  }

  function choose(network, row) {
    if (network.on || (trying && !trying.failed)) return;
    if (network.login === 'account') return send('open', 'ms-availablenetworks:');
    if (network.login !== 'password') return join(network);
    if (asking?.row === row) return stopAsking();
    stopAsking();
    const form = passwordForm(network.name, (password) => join(network, password), stopAsking);
    asking = { row, form };
    row.after(form);
    form.firstChild.focus();
    form.scrollIntoView({ block: 'nearest' });
  }

  function noteOf(network, attempt) {
    if (network.on) return 'Connected';
    if (attempt?.name === network.name) {
      if (!attempt.failed) return 'Connecting...';
      return attempt.fresh && network.secure ? 'Could not connect. Check the password.' : 'Could not connect';
    }
    if (network.saved) return 'Saved';
    if (network.login === 'account') return 'Needs an account, opens Windows’ list';
    return network.secure ? 'Secured' : 'Open, anyone can join';
  }

  function build({ error, all = [], trying: attempt }) {
    const rows = all.map((one) => {
      const row = choice(signalSign(one.sign), one.name, noteOf(one, attempt), one.on, () => choose(one, row));
      return row;
    });
    if (error) rows.push(quiet('Windows did not give the list. It needs location to be on for that.'));
    else if (!all.length) rows.push(quiet('No network is in range.'));
    return rows;
  }

  const foot = settingsLink('Wi-Fi settings', 'ms-settings:network-wifi');
  const list = living('networks', read, build, foot, () => !!asking);
  return list;
}

/* ---------- Bluetooth ---------- */

const KINDS = [
  [/headset|headphone/i, '\uE7F6'],
  [/audio|speaker/i, '\uE7F5'],
  [/phone/i, '\uE8EA'],
  [/keyboard/i, '\uE765'],
  [/mouse/i, '\uE962'],
];
const kindSign = (kind) => KINDS.find(([pattern]) => pattern.test(kind))?.[1] ?? '\uE702';

export function devices() {
  const changes = new Map(); // device id -> { on: what was asked for, since }

  async function read() {
    const all = await ask('bluetooth');
    return all.map((device) => {
      const change = changes.get(device.id);
      if (change?.on === device.on) changes.delete(device.id);
      const waiting = changes.has(device.id);
      return { ...device, waiting, late: waiting && Date.now() - change.since > PATIENCE };
    });
  }

  function flip(device) {
    if (!device.sound || (device.waiting && !device.late)) return;
    changes.set(device.id, { on: !device.on, since: Date.now() });
    send('connect', { id: device.id, on: !device.on });
    list.look();
  }

  function noteOf({ on, sound, waiting, late }) {
    if (late) return on ? 'Could not disconnect' : 'Could not connect. Is it switched on and near?';
    if (waiting) return on ? 'Disconnecting...' : 'Connecting...';
    if (on) return sound ? 'Connected, click to disconnect' : 'Connected';
    return sound ? 'Not connected' : 'Connects by itself when it is switched on';
  }

  function build(all) {
    const rows = all.map((one) => choice(kindSign(one.kind), one.name, noteOf(one), one.on, () => flip(one)));
    if (!all.length) rows.push(quiet('No device is paired yet.'));
    return rows;
  }

  const list = living('devices', read, build, settingsLink('Add a device', 'ms-settings:bluetooth'));
  return list;
}

/* ---------- sound ---------- */

export function outputs() {
  function use(output) {
    if (output.on) return;
    send('playthrough', output.id);
    setTimeout(list.look, 200);
  }
  const build = (all) => {
    const rows = all.map((one) => choice('\uE7F5', one.name, '', one.on, () => use(one)));
    if (!all.length) rows.push(quiet('No speakers or headphones were found.'));
    return rows;
  };
  const foot = settingsLink('Sound settings', 'ms-settings:sound');
  const list = living('outputs', () => ask('outputs'), build, foot);
  return list;
}
