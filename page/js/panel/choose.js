// The lists behind quick settings' arrows: saved Wi-Fi networks in range, and speakers and headphones.
import { ask, el, glyph, send } from './parts.js';

const BARS = ['\uE872', '\uE873', '\uE874', '\uE701']; // weak to full
const PATIENCE = 15000; // milliseconds before a network that doesn't answer counts as failed

const signalSign = (signal) => BARS[Math.min(3, Math.floor(signal / 25))];

function choice(sign, name, note, on, click) {
  const words = el('span', {}, el('b', { textContent: name }), note ? el('small', { textContent: note }) : null);
  const row = el('button', { type: 'button', className: 'choice', 'aria-pressed': String(on) }, glyph(sign), words);
  if (on) row.append(glyph('\uE73E'));
  row.addEventListener('click', click);
  return row;
}

const quiet = (text) => el('p', { className: 'quiet', textContent: text });

// Reads the list again and again while it is open. The rows are made anew only when something changed, so that
// the keyboard's place isn't lost.
function living(read, build, resize) {
  const box = el('div', { className: 'choices', role: 'group' }, quiet('Looking...'));
  let last = '';
  async function look() {
    const now = await read();
    const state = JSON.stringify(now);
    if (state === last || !box.isConnected) return;
    last = state;
    const at = [...box.children].indexOf(document.activeElement);
    box.replaceChildren(...build(now));
    box.children[at]?.focus();
    resize();
  }
  const timer = setInterval(look, 2000);
  setTimeout(look);
  return { box, look, close: () => clearInterval(timer) };
}

export function networks(resize) {
  let joining = null; // { name, since, failed }

  async function read() {
    const found = await ask('networks');
    if (found.error) return found;
    // A signal is never quite still. Only the number of bars counts as a change.
    const saved = found.saved.map(({ signal, ...rest }) => ({ ...rest, sign: signalSign(signal) }));
    if (joining && saved.some((one) => one.on && one.name === joining.name)) joining = null;
    if (joining && Date.now() - joining.since > PATIENCE) joining.failed = true;
    return { saved, others: found.others, joining: joining && { ...joining } };
  }

  function join(network) {
    if (network.on) return;
    joining = { name: network.name, since: Date.now(), failed: false };
    send('join', network.name);
    list.look();
  }

  function noteOf(network, trying) {
    if (network.on) return 'Connected';
    if (trying?.name === network.name) return trying.failed ? 'Could not connect' : 'Connecting...';
    return network.secure ? 'Saved' : 'Saved, open network';
  }

  function build({ error, saved = [], others = 0, joining: trying }) {
    const rows = saved.map((one) => choice(one.sign, one.name, noteOf(one, trying), one.on, () => join(one)));
    if (error) rows.push(quiet('Windows did not give the list. It needs location to be on for that.'));
    else if (!saved.length) rows.push(quiet('No saved network is in range.'));
    const count = others ? `${others} more in range` : '';
    rows.push(choice('\uE774', 'Other networks', count, false, () => send('open', 'ms-availablenetworks:')));
    return rows;
  }

  const list = living(read, build, resize);
  return list;
}

export function outputs(resize) {
  function use(output) {
    if (output.on) return;
    send('playthrough', output.id);
    setTimeout(list.look, 200);
  }
  const build = (all) => {
    const rows = all.map((one) => choice('\uE7F5', one.name, '', one.on, () => use(one)));
    if (!all.length) rows.push(quiet('No speakers or headphones were found.'));
    rows.push(choice('\uE713', 'Sound settings', '', false, () => send('open', 'ms-settings:sound')));
    return rows;
  };
  const list = living(() => ask('outputs'), build, resize);
  return list;
}
