// Small pieces every panel is built from.
export const send = (type, value) => window.desk.send(type, value);
export const ask = (type, value) => window.desk.ask(type, type, value);

// set: properties of the element, or attributes when the name has a dash or is "role".
export function el(tag, set = {}, ...inside) {
  const made = document.createElement(tag);
  for (const [name, value] of Object.entries(set)) {
    if (name === 'role' || name.includes('-')) made.setAttribute(name, value);
    else made[name] = value;
  }
  made.append(...inside.filter((one) => one != null));
  return made;
}

// A sign from Windows' own icon font, the one the dock uses.
export const glyph = (code) => el('i', { className: 'glyph', textContent: code, 'aria-hidden': 'true' });

// tip: false when the label can already be read on the button.
export function button(className, label, inside, click, tip = true) {
  const made = el('button', { type: 'button', className, 'aria-label': label, title: tip ? label : '' }, ...inside);
  made.addEventListener('click', click);
  return made;
}

/* ---------- app icons ---------- */

const icons = new Map(); // app id -> promise of an address for its picture
function iconOf(id) {
  if (!icons.has(id)) icons.set(id, readIcon(id));
  return icons.get(id);
}
async function readIcon(id) {
  const answer = await fetch('/__icon?tile=1&id=' + encodeURIComponent(id), { headers: { 'X-Desk': '1' } });
  if (!answer.ok) throw new Error('no icon');
  return URL.createObjectURL(await answer.blob());
}

// Pictures of a long list are read only when they come into view.
const coming = new IntersectionObserver((all) => {
  for (const { isIntersecting, target } of all) {
    if (!isIntersecting) continue;
    coming.unobserve(target);
    fill(target);
  }
});
function fill(picture) {
  iconOf(picture.dataset.app).then(
    (address) => {
      picture.src = address;
    },
    () =>
      picture.replaceWith(el('span', { className: 'app-icon letter', textContent: picture.dataset.name.slice(0, 1) })),
  );
}

export function appIcon(id, name, { later = false } = {}) {
  const picture = el('img', { className: 'app-icon', alt: '', draggable: false });
  picture.dataset.app = id;
  picture.dataset.name = name;
  if (later) coming.observe(picture);
  else fill(picture);
  return picture;
}

/* ---------- a small menu ---------- */

let closeOpen = () => {};
export const closeMenu = () => closeOpen();

// items: [label, action]. It stays inside the panel, and gives the focus back when it closes.
export function openMenu(items, x, y) {
  closeOpen();
  const before = document.activeElement;
  const menu = el('div', { className: 'menu', role: 'menu' });
  for (const [label, act] of items) {
    const item = el('button', { type: 'button', role: 'menuitem', textContent: label });
    item.addEventListener('click', () => {
      close();
      act();
    });
    menu.append(item);
  }
  function close() {
    if (!menu.isConnected) return;
    menu.remove();
    document.removeEventListener('pointerdown', outside, true);
    closeOpen = () => {};
    before?.focus?.({ preventScroll: true });
  }
  function outside(event) {
    if (!menu.contains(event.target)) close();
  }
  menu.addEventListener('keydown', (event) => {
    const step = { ArrowDown: 1, ArrowUp: -1 }[event.key];
    if (event.key === 'Escape') {
      event.stopPropagation();
      close();
    }
    if (!step) return;
    event.preventDefault();
    const all = [...menu.children];
    all[(all.indexOf(document.activeElement) + step + all.length) % all.length].focus();
  });
  document.body.append(menu);
  menu.style.left = Math.max(8, Math.min(x, innerWidth - menu.offsetWidth - 8)) + 'px';
  menu.style.top = Math.max(8, Math.min(y, innerHeight - menu.offsetHeight - 8)) + 'px';
  menu.firstChild.focus();
  closeOpen = close;
  document.addEventListener('pointerdown', outside, true);
}

// Opens it for a right-click, or for the menu key on the keyboard.
export function onMenu(target, items) {
  target.addEventListener('contextmenu', (event) => {
    event.preventDefault();
    const area = target.getBoundingClientRect();
    const byKey = !event.clientX && !event.clientY;
    openMenu(items(), byKey ? area.left + 20 : event.clientX, byKey ? area.top + 20 : event.clientY);
  });
}
