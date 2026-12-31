// A glass folder: the newest things in one folder stand in it, and rise when you point at it.
import { folderName } from './shortcuts.js';
import { colourOf, countText, endingOf } from './folder-facts.js';

const LOOKS_AGAIN = 60000;
const SAMPLE = 14; // the side of the tiny copy a file's colour is read from
const icon =
  '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.900" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M4 9V6.500A1.500 1.500 0 0 1 5.500 5h4l2 2.500h7A1.500 1.500 0 0 1 20 9"/><path d="M3 11h18l-1.300 7.200a1.500 1.500 0 0 1-1.500 1.300H5.800a1.500 1.500 0 0 1-1.500-1.300z"/></svg>';

const make = (tag, cls = '', text) => {
  const element = document.createElement(tag);
  if (cls) element.className = cls;
  if (text != null) element.textContent = text;
  return element;
};

const makeButton = (cls, text, onClick) => {
  const button = make('button', cls, text);
  button.type = 'button';
  button.addEventListener('click', onClick);
  return button;
};

const ask = async (address) => {
  const answer = await fetch(address, { headers: { 'X-Desk': '1' } });
  if (!answer.ok) throw new Error('Desk answered ' + answer.status);
  return answer;
};

// A photo fills its sheet. An icon has clear corners, and stands on the sheet with room around it.
async function drawPreview(sheet, path) {
  const bitmap = await createImageBitmap(await (await ask('/__peekpicture?f=' + encodeURIComponent(path))).blob());
  const canvas = make('canvas');
  canvas.width = bitmap.width;
  canvas.height = bitmap.height;
  canvas.getContext('2d').drawImage(bitmap, 0, 0);
  const small = make('canvas');
  small.width = small.height = SAMPLE;
  const pen = small.getContext('2d', { willReadFrequently: true });
  pen.drawImage(bitmap, 0, 0, SAMPLE, SAMPLE);
  bitmap.close();
  const { data } = pen.getImageData(0, 0, SAMPLE, SAMPLE);
  const corners = [0, SAMPLE - 1, SAMPLE * (SAMPLE - 1), SAMPLE * SAMPLE - 1];
  const isIcon = corners.some((at) => data[at * 4 + 3] < 128);
  sheet.classList.toggle('fc-icon', isIcon);
  sheet.replaceChildren(canvas);
  return colourOf(data);
}

function emptyCard(body, text, button, onClick) {
  const box = make('div', 'dk-empty');
  box.append(make('p', '', text), makeButton('', button, onClick));
  body.replaceChildren(box);
}

async function chooseFolder(w) {
  const [folder] = await window.desk.ask('pickpeek', 'peekfolder').catch(() => []);
  if (!folder) return false;
  w.data.folder = folder;
  return true;
}

function buildCard(body, w) {
  const card = make('div', 'fc');
  const files = make('ul', 'fc-files');
  const front = makeButton('fc-front', null, () => window.desk.ask('openfolder', 'openfolder', w.data.folder));
  const name = make('b', '', folderName(w.data.folder));
  const detail = make('small');
  const label = make('span', 'fc-label');
  label.append(name, detail);
  front.append(label);
  card.append(make('div', 'fc-back'), files, front);
  body.replaceChildren(card);

  const say = (title, small) => {
    name.textContent = title;
    detail.textContent = small;
  };
  return { card, files, front, say };
}

function fileButton(file, onPoint, onLeave) {
  const row = make('li');
  const sheet = makeButton('fc-sheet', null, () => window.desk.send('openpeek', file.path));
  sheet.append(make('span', 'fc-ending', endingOf(file)));
  sheet.setAttribute('aria-label', `${file.opens ? 'Open' : 'Find'} ${file.name}`);
  for (const event of ['pointerenter', 'focus']) sheet.addEventListener(event, onPoint);
  for (const event of ['pointerleave', 'blur']) sheet.addEventListener(event, onLeave);
  row.append(sheet);
  return { row, sheet };
}

function mount(body, w, api) {
  const choose = async () => {
    if (!(await chooseFolder(w))) return;
    api.save();
    api.refresh();
  };
  if (!w.data.folder) return emptyCard(body, 'See what’s new in one of your folders.', 'Choose a folder', choose);

  let parts = buildCard(body, w);
  let shown = '';
  let busy = false;

  const fill = async ({ count, newest }) => {
    const { card, files, front, say } = parts;
    const rest = () => say(folderName(w.data.folder), countText(count));
    rest();
    front.setAttribute('aria-label', `Open ${folderName(w.data.folder)}, ${countText(count)}`);
    if (w.data.hidden) {
      const blank = () => {
        const row = make('li');
        row.append(make('span', 'fc-sheet'));
        return row;
      };
      files.replaceChildren(...newest.map(blank));
      return;
    }
    const made = newest.map((file) =>
      fileButton(file, () => say(file.name, file.opens ? 'Click to open' : 'Click to find it'), rest),
    );
    files.replaceChildren(...made.map(({ row }) => row));
    for (const [at, { sheet }] of made.entries()) {
      // Online-only files have no picture, and keep the sheet with their ending.
      const colour = await drawPreview(sheet, newest[at].path).catch(() => null);
      if (colour) card.style.setProperty(`--file-${at + 1}`, colour.join(' '));
    }
  };

  const look = async () => {
    if (busy || document.hidden || body.closest('.hidden-widgets')) return;
    busy = true;
    try {
      const found = await (await ask('/__peek?d=' + encodeURIComponent(w.data.folder))).json();
      const now = JSON.stringify(found);
      if (now === shown) return;
      if (!parts.card.isConnected) parts = buildCard(body, w);
      shown = now;
      await fill(found);
    } catch {
      shown = '';
      emptyCard(body, 'Couldn’t open this folder. It may have moved.', 'Choose a folder', choose);
    } finally {
      busy = false;
    }
  };

  const timer = setInterval(lookAgain, LOOKS_AGAIN);
  document.addEventListener('visibilitychange', lookAgain);
  function lookAgain() {
    if (body.isConnected) return look();
    clearInterval(timer);
    document.removeEventListener('visibilitychange', lookAgain);
  }
  look();
}

export const folderCard = {
  name: 'Glass folder',
  group: 'laptop',
  icon,
  hideName: true,
  description: 'The newest files in a folder rise out of it when you point at it.',
  size: '2x2',
  sizes: ['2x2', '4x4'],
  theme: {},
  create: () => ({}),
  mount,
  settings: (w) => [
    {
      label: 'Folder',
      hint: w.data.folder || 'Any folder on this laptop',
      custom(box, changed, redraw) {
        const change = async () => {
          if (!(await chooseFolder(w))) return;
          changed();
          redraw();
        };
        box.append(makeButton('w-menu-btn', w.data.folder ? 'Change folder' : 'Choose a folder', change));
      },
    },
    {
      label: 'What’s inside',
      hint: 'Hide it when others can see your screen',
      choice: [
        ['shown', 'Shown'],
        ['hidden', 'Hidden'],
      ],
      get: () => (w.data.hidden ? 'hidden' : 'shown'),
      set: (value) => {
        w.data.hidden = value === 'hidden';
      },
    },
  ],
};
