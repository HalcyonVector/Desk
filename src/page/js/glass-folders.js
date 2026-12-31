// Settings, Glass folders: which real Windows folders have a glass icon, and one switch for all of them.
import { folderName } from './shortcuts.js';

const icon =
  '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linejoin="round" aria-hidden="true"><path d="M3.500 18V6.500A1.500 1.500 0 0 1 5 5h4.500l2 2.500H19A1.500 1.500 0 0 1 20.500 9v9a1.500 1.500 0 0 1-1.500 1.500H5A1.500 1.500 0 0 1 3.500 18z"/><path d="M3.500 12h17"/></svg>';

let now = { on: true, all: false, folders: [], said: '' };
let busy = false;

const make = (tag, cls, text) => {
  const element = document.createElement(tag);
  if (cls) element.className = cls;
  if (text) element.textContent = text;
  return element;
};

function row(folder, remove) {
  const item = make('li');
  const text = make('span');
  text.append(make('b', '', folderName(folder.path)), make('small', '', folder.problem || folder.path));
  text.title = folder.path;
  const button = make('button', 'gf-x', '×');
  button.type = 'button';
  button.title = 'Turn back to yellow';
  button.disabled = busy;
  button.setAttribute('aria-label', `Turn ${folderName(folder.path)} back to yellow`);
  button.addEventListener('click', remove);
  item.append(text, button);
  return item;
}

export function glassFolders(refresh) {
  const read = async (what, path) => {
    now = await window.desk.ask('glassfolders', 'glassfolders', { what, path }).catch(() => now);
    busy = false;
    refresh();
  };
  const ask = (what, path) => {
    busy = true;
    refresh();
    return read(what, path);
  };
  read('state'); // the settings are still being put together here, so there is nothing to refresh yet

  const draw = (box) => {
    const list = make('ul', 'gf-list');
    list.append(...now.folders.map((folder) => row(folder, () => ask('remove', folder.path))));
    const add = make('button', 'gf-add', 'Add a folder');
    add.type = 'button';
    add.disabled = busy;
    add.addEventListener('click', () => ask('add'));
    const note = make('p', 'gf-note', busy ? 'Working on your folders…' : now.said);
    note.setAttribute('role', 'status');
    box.replaceChildren(list, add, note);
  };

  return {
    id: 'glassfolders',
    title: 'Glass folders',
    icon,
    summary: () => {
      const count = now.folders.length;
      if (!count) return 'Glass icons in File Explorer';
      return `${count} folder${count === 1 ? '' : 's'}, ${now.on ? 'glass' : 'yellow'}`;
    },
    items: [
      {
        type: 'toggle',
        label: 'Glass folders in File Explorer',
        hint: 'Off turns every folder below back to exactly how it was',
        get: () => now.on,
        set: (on) => ask(on ? 'on' : 'off'),
      },
      {
        type: 'toggle',
        label: 'All my folders',
        hint: 'Two levels deep in Documents, Downloads, Pictures, Music, Videos, the desktop and your other drives, and the ones pinned in File Explorer. New ones join by themselves',
        get: () => now.all,
        set: (all) => ask(all ? 'all' : 'chosen'),
      },
      { type: 'custom', render: draw, refresh: draw },
    ],
  };
}
