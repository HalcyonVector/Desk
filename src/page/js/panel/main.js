// Shows one panel at a time. Desk.exe says which, and opens its window once the panel has told its size.
import { closeMenu, send } from './parts.js';
import { start } from './start.js';
import { quick } from './quick.js';
import { tray } from './tray.js';
import { notices } from './notices.js';

const views = { start, quick, tray, notices };
const box = document.getElementById('panel');
let current, turn;

function tellSize(kind) {
  send('size', { kind, width: box.offsetWidth, height: box.offsetHeight });
}

async function show(setup) {
  const mine = (turn = {});
  const view = views[setup.kind];
  leave();
  document.body.style.setProperty('--glass', setup.glass);
  document.body.style.setProperty('--room', setup.room + 'px');
  box.style.width = (view.width ?? setup.dock) + 'px'; // Start is as wide as the dock
  box.className = setup.kind;
  current = view;
  box.replaceChildren(await view.open(setup, () => mine === turn && tellSize(setup.kind)));
  if (mine !== turn) return;
  tellSize(setup.kind);
  view.shown?.();
}

function leave() {
  closeMenu();
  current?.close?.();
  current = null;
}

window.chrome.webview.addEventListener('message', ({ data }) => {
  if (data.type !== 'panel') return;
  if (data.value) return show(data.value);
  turn = null;
  leave();
});
document.addEventListener('keydown', (event) => {
  if (event.key === 'Escape') send('close');
});
// The window gets the keyboard after the panel is shown, and then lands on its first button.
window.addEventListener('focus', () => current?.shown?.());
document.addEventListener('contextmenu', (event) => event.preventDefault());

for (const view of Object.values(views)) view.prepare?.();
send('ready');
