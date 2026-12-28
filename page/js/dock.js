// The dock that replaces the Windows taskbar. Desk.exe draws it; the page keeps its list of apps and
// opens Desk's own panels when asked. While it is on, the page's own bar makes way for it.
import { letterTile } from './icons.js';

const SIZE = 128;

// Every icon as a small picture that Desk.exe can read, whatever the page had.
async function asPicture(src, name) {
  const picture = new Image();
  const local = src.startsWith('data:');
  try {
    picture.src = local ? src : URL.createObjectURL(await (await fetch(src)).blob());
    await picture.decode();
    const canvas = document.createElement('canvas');
    canvas.width = canvas.height = SIZE;
    const g = canvas.getContext('2d');
    g.imageSmoothingQuality = 'high';
    g.drawImage(picture, 0, 0, SIZE, SIZE);
    return canvas.toDataURL('image/png');
  } catch {
    const letter = letterTile(name);
    return src === letter ? '' : asPicture(letter, name);
  } finally {
    if (!local) URL.revokeObjectURL(picture.src);
  }
}

// apps: the current mode's list. asks: what to do for each thing the dock can ask for.
export function startDock({ apps, iconOf, addressOf, onPage, twentyFour, asks, changed }) {
  let on = false;
  let sent = '';
  let timer;

  async function tell() {
    const list = await Promise.all(
      apps().map(async (app) => ({
        id: app.id,
        name: app.name,
        url: addressOf(app),
        onPage: onPage(app),
        icon: await asPicture(iconOf(app), app.name),
      })),
    );
    const setup = { apps: list, twentyFour: twentyFour() };
    const now = JSON.stringify(setup);
    if (now === sent) return;
    sent = now;
    window.desk.send('dock', setup);
  }

  function show(value) {
    on = value;
    document.documentElement.classList.toggle('dock-outside', on);
    changed();
  }

  window.chrome?.webview?.addEventListener('message', ({ data }) => {
    if (data.type === 'dockstate') show(data.value);
    if (data.type === 'dockasks') asks[data.value.what]?.(data.value.value);
  });
  window.desk.send('dock?');

  // Icons arrive one by one, so wait until they have settled.
  function update() {
    clearTimeout(timer);
    timer = setTimeout(tell, 300);
  }
  document.addEventListener('laptop-apps', update); // a website's tile now stands for its installed app

  return {
    isOn: () => on,
    update,
    setting: {
      type: 'toggle',
      label: 'Replace the Windows taskbar',
      hint: 'One dock for your apps, open windows, clock and battery. Turn it off to get the Windows taskbar back',
      get: () => on,
      set: (value) => window.desk.send('dockon', !!value),
    },
  };
}
