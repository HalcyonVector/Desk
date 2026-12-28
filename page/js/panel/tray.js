// The small icons other programs keep running with, such as Discord or OneDrive.
import { ask, button, el, send } from './parts.js';

function trayButton(icon) {
  const tell = (how) => send('trayclick', { key: icon.key, button: how });
  const made = button('tray-icon', icon.tip, [el('img', { src: icon.picture, alt: '', draggable: false })], () =>
    tell('left'),
  );
  made.addEventListener('dblclick', () => tell('double'));
  made.addEventListener('contextmenu', () => tell('right'));
  return made;
}

export const tray = {
  width: 236,
  async open() {
    const icons = await ask('tray');
    const more = el('button', { type: 'button', className: 'more', textContent: 'Show the Windows taskbar' });
    more.addEventListener('click', () => send('taskbar'));
    const grid = el('div', { className: 'icons' }, ...icons.map(trayButton));
    const none = el('p', { className: 'quiet', textContent: 'No programs have an icon here right now.' });
    return el('div', {}, icons.length ? grid : none, more);
  },
};
