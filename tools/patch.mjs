// Copies BetterTab into page/ and changes it from a browser extension into a desktop page.
import fs from 'node:fs';
import path from 'node:path';
const [src, out] = process.argv.slice(2);
fs.rmSync(out, { recursive: true, force: true });
fs.mkdirSync(out + '/js', { recursive: true });
fs.cpSync(src + '/assets', out + '/assets', { recursive: true });
fs.rmSync(out + '/assets/screenshot.jpg');
for (const f of ['newtab.html', 'styles.css']) fs.copyFileSync(src + '/' + f, out + '/' + f);
fs.copyFileSync(src + '/LICENSE', out + '/BETTERTAB-LICENSE.txt');
for (const f of fs.readdirSync(src + '/js'))
  if (!/^(watch-|background|engine|updater|updates|unzip|pinterest|team-|google-)/.test(f))
    fs.copyFileSync(src + '/js/' + f, out + '/js/' + f);
function edit(file, pairs) {
  let t = fs.readFileSync(path.join(out, file), 'utf8').replace(/\r\n/g, '\n');
  for (const [a, b] of pairs) {
    const n =
      typeof a === 'string'
        ? t.split(a).length - 1
        : (t.match(new RegExp(a.source, a.flags.replace('g', '') + 'g')) || []).length;
    if (n !== 1) throw new Error(`${file}: ${n} matches for ${String(a).slice(0, 90)}`);
    t = t.replace(a, typeof b === 'string' ? () => b : b);
  }
  fs.writeFileSync(path.join(out, file), t);
}
const cut = (from, to, keep = '') => [new RegExp(from + '[\\s\\S]*?(?=' + to + ')'), keep];
edit('newtab.html', [
  [
    '<title>New Tab</title>',
    `<meta http-equiv="Content-Security-Policy" content="default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob: https:; connect-src 'self' data: blob:; font-src 'self'; object-src 'none'; base-uri 'none'">\n  <title>Desk</title>`,
  ],
  [
    '<link rel="stylesheet" href="styles.css">',
    '<link rel="stylesheet" href="styles.css">\n  <link rel="stylesheet" href="desk.css">\n  <link rel="stylesheet" href="theme.css">',
  ],
  ['data-act="open-new">Open in new tab<', 'data-act="open-new" hidden>Open website<'],
  ['aria-label="Add to your new tab"', 'aria-label="Add to your desktop"'],
  [
    '<button type="button" role="tab" data-tab="apps" aria-checked="true">Apps</button>',
    '<button type="button" role="tab" data-tab="laptop" aria-checked="true">On this laptop</button>\n        <button type="button" role="tab" data-tab="apps" aria-checked="false">Websites</button>',
  ],
  [
    '    <div class="as-pane" data-pane="apps">',
    `    <div class="as-pane" data-pane="laptop">
      <label class="lap-find"><span class="lap-label">Find an app</span><input id="lapFind" name="app" type="search" autocomplete="off" spellcheck="false" placeholder="Try Spotify or Calculator…"></label>
      <p class="as-sub" id="lapNote" role="status">Reading your Start menu…</p>
      <div class="pop-grid" id="lapGrid"></div>
    </div>
    <div class="as-pane" data-pane="apps" hidden>`,
  ],
  [cut('  <!-- 3D Wallpaper Engine', '  <script type="module"')[0], ''],
  [
    '<script type="module" src="js/app.js"></script>',
    '<script src="js/bridge.js"></script>\n  <script type="module" src="js/app.js"></script>',
  ],
]);
edit('js/widgets.js', [
  [/import .*pinterest\.js';\n/, ''],
  [/\/\* -+ Pinterest -+ \*\/\nconst pinMemo.*\n/, ''],
  [cut('WIDGET_TYPES\\.pinterest = \\{', '/\\* -+ world clock helpers')[0], ''],
  [/import .*team-widgets\.js';\n/, ''],
  [/import .*google-widget\.js';\n/, ''],
  [
    'Object.assign(WIDGET_TYPES, extraWidgets, teamWidgets, googleWidgets);',
    'Object.assign(WIDGET_TYPES, extraWidgets);',
  ],
  ["      { label: 'Open apps in a new tab', get: () => !!w.data.newTab, set: (v) => { w.data.newTab = v; } },\n", ''],
]);
edit('js/widgets-more.js', [
  [
    "        const pos = await currentPosition();\n        return { ...pos, name: 'My location' };",
    "        if (!saved?.auto) throw new Error('no place chosen'); // never ask for the location unprompted\n        const pos = await currentPosition();\n        return { ...pos, name: 'My location' };",
  ],
  ['Pick a city, or allow location.', 'Pick a city to see its forecast.'],
  ['<small>On a computer. It opens in a new tab.</small>', '<small>It opens in your browser.</small>'],
  ['right on your new tab.', 'right on your desktop.'],
]);
edit('js/search.js', [
  [
    "if (getOptions().newTab) { window.open(url, '_blank', 'noopener'); close(true); input.blur(); } else location.assign(url);",
    'openOutside(url); close(true); input.blur();',
  ],
]);
fs.writeFileSync(
  out + '/js/search.js',
  "import { openOutside, laptopFor } from './laptop.js';\n" + fs.readFileSync(out + '/js/search.js', 'utf8'),
);
edit('js/app.js', [
  [/import .*google-widget\.js';\n/, ''],
  [/import .*updates\.js';\n/, ''],
  [/import .*updater\.js';\n/, ''],
  [
    'import { pictureColors,',
    "import { startSame, laptopFor, startLaptop, laptopIcon, isLightTile, isLaptop, weatherCredit, laptopSettings, firstApps } from './laptop.js';\nimport { pictureColors,",
  ],
  ["    document.title = 'New Tab';\n", ''],
  [" || !$('#engineOverlay').hidden) return;\n  if (e.target", ') return;\n  if (e.target'],
  [
    '  setTimeout(tick, 1000 - now.getMilliseconds() + 5);\n}',
    "  clearTimeout(tickTimer);\n  tickTimer = setTimeout(tick, 1000 - now.getMilliseconds() + 5);\n}\n// Back on screen after a window covered the desktop: show the right time at once.\ndocument.addEventListener('visibilitychange', () => { if (!document.hidden && state) { tick(); refreshWeather(); } });",
  ],
  ["let lastMinute = '';", "let lastMinute = '';\nlet tickTimer = 0;"],
  [
    '  try {\n    const res = await resolveIcon(app.url,',
    '  try {\n    if (isLaptop(app)) return await applyIcon(app, await laptopIcon(app));\n    const res = await resolveIcon(app.url,',
  ],
  [
    "      if (menuApp.icon?.source === 'custom') menuApp.icon = null;",
    "      if (menuApp.icon?.source === 'custom') menuApp.icon = null;",
  ],
  [
    '  renderPopular();\n  renderWidgetCards();\n  addSheet.showModal();',
    '  renderWidgetCards();\n  addSheet.showModal();\n  laptop.open();',
  ],
  [
    'function showAddTab(tab) {',
    "function showAddTab(tab) {\n  if (tab === 'apps') renderPopular(); // looks up website icons, so only when that tab is opened",
  ],
  ["function openAddSheet(tab = 'apps') {", "function openAddSheet(tab = 'laptop') {"],
  [
    "$('#addBtn').addEventListener('click', () => openAddSheet());",
    `$('#addBtn').addEventListener('click', () => openAddSheet());

const laptop = startLaptop({
  has: (url) => profile().apps.some((a) => a.url === url),
  async add(app) { profile().apps.push(app); save(); await renderDock(); },
  async remove(url) { const p = profile(); p.apps = p.apps.filter((a) => a.url !== url); save(); await renderDock(); },
  bounce: popAnim,
});`,
  ],
  [
    cut(
      "      \\{\n        type: 'segment', label: 'Open in'",
      "      \\{\n        type: 'toggle', label: 'Start typing anywhere'",
    )[0],
    '',
  ],
  [
    cut(
      "      \\{\n        type: 'toggle', key: 'appsNewTab'",
      "      \\{\n        type: 'text', key: 'brandfetchId'",
    )[0],
    '',
  ],
  ["'Each new tab starts with the service above'", "'Desk starts with the service above'"],
  [
    cut(
      "      \\{\n        type: 'custom',\n        render: \\(el\\) => \\{\n          // A drop-down",
      "      \\{ type: 'slider', key: 'wallBlur'",
    )[0],
    '',
  ],
  [cut("  \\{\n    id: 'watching'", "  \\{\n    id: 'weather'")[0], ''],
  [
    cut("  \\{\n    id: 'data'", '\\];\n\nlet settingsUI')[0],
    `  laptopSettings(ICON.widgets, () => settingsUI.refresh()),
  {
    id: 'data', title: 'Start over', icon: ICON.data, advanced: true,
    summary: () => 'Clear everything on this desktop',
    items: [{
      type: 'buttons', label: 'Reset everything', hint: 'Apps, modes, widgets, notes, wallpapers and settings',
      buttons: [{ label: 'Reset everything', kind: 'danger-ghost', onClick: resetEverything }],
    }],
  },
`,
  ],
  [cut('async function exportBackup', 'async function resetEverything')[0], ''],
  ["message: 'BetterTab goes back", "message: 'Desk goes back"],
  [cut('/\\*\\*\n \\* [^\\n]*\n(?: \\*[^\\n]*\n)*?[^\\n]*\\*/\nfunction checkBackup', 'function initSettings')[0], ''],
  ["  if (!$('#engineOverlay').hidden) return;\n", ''],
  [cut('let engineBusy = false;', '/\\* =+ weather =+ \\*/')[0], ''],
  [/, engineInstalled, downloadEngine, removeEngine, MODEL_SIZE_MB,\n/, ',\n'],
  [cut('// Look again when you come back to the tab', 'async function boot')[0], ''],
  ['  addGoogleFolder();\n  setTimeout(showClockFirst', '  setTimeout(showClockFirst'],
  [
    '  setTimeout(() => showUpdate(), 1500); // after the page has settled\n  setTimeout(() => sayUpdated(), 900);\n',
    '  if (firstRun) firstDesktop();\n',
  ],
  [
    '  state = normalize(got.state?.profiles',
    '  const firstRun = !got.state?.profiles;\n  state = normalize(got.state?.profiles',
  ],
  [
    'boot().catch(showRecovery);',
    `// First start: put a few installed programs on the bar and a few widgets on the desktop.
async function firstDesktop() {
  for (const type of ['calendar', 'todo', 'forecast']) widgets.add(type);
  for (const w of profile().widgets) w.bg = 'glass'; // sits with the scene; each widget's Theme menu has the others
  widgets.reset();
  document.activeElement?.blur?.();
  const found = await firstApps().catch(() => ({}));
  for (const p of state.profiles) {
    const mine = found[p.id] || [], names = new Set(mine.map((a) => a.name.toLowerCase()));
    p.apps = [...mine, ...p.apps.filter((a) => !names.has(a.name.toLowerCase()))]; // the program wins over its website
  }
  save();
  await renderDock();
}

boot().catch(showRecovery);`,
  ],
  [
    "async function applyWallpaper(onShow, { rise = false } = {}) {\n  let id = profile().wallpaper || 'builtin';",
    "async function applyWallpaper(onShow, { rise = false } = {}) {\n  let id = profile().wallpaper || 'builtin';\n  tellDesk();",
  ],
  [
    "      time.style.animation = '';\n    });\n  });\n}\n\n// Same",
    "      time.style.animation = '';\n      tellReady(80);\n    });\n  });\n}\n\n// Same",
  ],
  // Desk.exe keeps its picture up until this: the wallpaper is really drawn and the widgets are out (8 seconds at most).
  [
    'let clockShown = false;',
    "let clockShown = false;\nfunction tellReady(tries) {\n  const drawn = wallBg.naturalWidth && getComputedStyle(wallBg).opacity === '1' && widgetsShown;\n  if (tries && !drawn) { setTimeout(tellReady, 100, tries - 1); return; }\n  requestAnimationFrame(() => requestAnimationFrame(() => window.desk.send('ready')));\n}",
  ],
  ['<h2 id="btRecoverTitle">BetterTab couldn’t start</h2>', '<h2 id="btRecoverTitle">Desk couldn’t start</h2>'],
  ['{ clock: { clockFade: 30 } } : {}), // Dusk', '{ wallClocks: { dusk: { clockFade: 30 } } } : {}), // Dusk'],
  ['You can keep a copy of it, then start fresh. Your notes', 'You can start fresh. Your notes'],
  ['<button type="button" data-k="save">Save a copy</button>', ''],
  [cut('  box.querySelector\\(\'\\[data-k="save"\\]\'\\)', '  box.querySelector\\(\'\\[data-k="fresh"\\]\'\\)')[0], ''],
]);

// Desk's own widgets, the chooser, and what follows the time of day.
edit('js/widgets.js', [
  [
    "import { extraWidgets } from './widgets-more.js';",
    "import { extraWidgets } from './widgets-more.js';\nimport { deskWidgets } from './widgets-desk.js';\nimport { photosWidget } from './photos.js';\nimport { calendarWidget } from './calendar.js';\nimport { moneyWidget } from './money.js';",
  ],
  [
    'Object.assign(WIDGET_TYPES, extraWidgets);',
    'Object.assign(WIDGET_TYPES, extraWidgets, deskWidgets, { calendar: calendarWidget, photos: photosWidget, money: moneyWidget });',
  ],
  // Putting an element back where it already is restarts its animations, which made pictures blink.
  [
    '  function render() {\n',
    '  function seat(el, at) {\n    if (free.children[at] !== el) free.insertBefore(el, free.children[at] || null);\n  }\n\n  function render() {\n',
  ],
  [
    "    for (const w of list) {\n      const el = mounted.get(w.id) || build(w);\n      if (!el) continue;\n      mounted.set(w.id, el);\n      el.classList.add('free');\n      free.append(el);",
    "    let at = 0;\n    for (const w of list) {\n      const el = mounted.get(w.id) || build(w);\n      if (!el) continue;\n      mounted.set(w.id, el);\n      el.classList.add('free');\n      seat(el, at++);",
  ],
  [
    "      el.classList.add('free');\n      free.append(el);\n      const px",
    "      el.classList.add('free');\n      seat(el, placed.length - 1);\n      const px",
  ],
  [
    '  function add(type) {',
    '  function add(type, saved = null) { // saved: a widget that was put away, with its contents',
  ],
  [
    "    const w = { id: 'w_' + uid(), type, dock: 'free', sz: 2, data: spec.create() };\n    if (spec.size) w.size = spec.size;\n    if (spec.hideName) w.showName = false;",
    "    const w = saved || { id: 'w_' + uid(), type, dock: 'free', sz: 2, bg: 'glass', data: spec.create() };\n    if (!saved && spec.size) w.size = spec.size;\n    if (!saved && spec.hideName) w.showName = false;",
  ],
  ['    const [cw, ch] = cellsOf(w);\n    const visRight', '    let [cw, ch] = cellsOf(w);\n    const visRight'],
  [
    '    const p = nearestSpot(g, takenBy(list), Math.max(0, visRight - cw), 0, cw, ch);',
    `    // Beside the clock and search bar, never on top of them. If the usual size has no room, try the small one.
    const free = takenBy(list), wantX = saved?.gx ?? Math.max(0, visRight - cw), wantY = saved?.gy ?? 0;
    const mid = ['#dateText', '#clock', '.sr-bar'].map((s) => document.querySelector(s)?.getBoundingClientRect()).filter((r) => r?.width);
    const c0 = mid[1]; // the clock's box is larger than its digits
    if (c0?.height > 100) mid[1] = { left: c0.left + c0.width * 0.08, right: c0.right - c0.width * 0.08, top: c0.top + c0.height * 0.17, bottom: c0.bottom - c0.height * 0.17 };
    for (let x = 0; x < g.across; x++) for (let y = 0; y < g.down; y++) {
      const c = cellPx(g, { x, y }), e = g.unit * 0.25;
      if (mid.some((r) => c.x + g.unit > r.left + e && c.x < r.right - e && c.y + g.unit > r.top + e && c.y < r.bottom - e)) free.add(x + ',' + y);
    }
    let p = saved?.gx != null && fitsAt(g, takenBy(list), saved.gx, saved.gy, cw, ch) ? { x: saved.gx, y: saved.gy } : nearestSpot(g, free, wantX, wantY, cw, ch);
    if (!p && w.size !== '2x2' && spec.sizes?.includes('2x2')) {
      const usual = w.size;
      w.size = '2x2'; applySize(w); [cw, ch] = cellsOf(w);
      p = nearestSpot(g, free, wantX, wantY, cw, ch);
      if (!p) { w.size = usual; applySize(w); }
    }`,
  ],
  [
    "    el?.querySelector('input')?.focus();\n  }",
    "    if (!document.querySelector('dialog[open]')) el?.querySelector('input')?.focus();\n    return w;\n  }",
  ],
]);
edit('newtab.html', [
  [
    '<div class="as-title">Add a widget</div>\n      <p class="as-sub">Drag a widget by its top bar to move it, and right-click it for its settings.</p>',
    '<div class="as-title">Choose your widgets</div>\n      <p class="as-sub">Press and hold a widget to move it, and right-click it to change its size, look and settings.</p>\n      <p class="as-sub wc-note" id="widgetNote" role="status"></p>',
  ],
]);
edit('js/app.js', [
  [
    'import { pictureColors,',
    "import { renderChooser } from './chooser.js';\nimport { sceneFor, modeFor, hoursRow, DEFAULT_HOURS, hasDate, dateIcon } from './routine.js';\nimport { pictureColors,",
  ],
  [
    cut('function renderWidgetCards\\(\\) \\{', "\\$\\('#addBtn'\\)")[0],
    `function renderWidgetCards() {
  renderChooser($('#widgetCards'), {
    types: WIDGET_TYPES, profile, layer: widgets, save,
    modeName: () => (modesOn() ? profile().name : ''),
    show: () => { if (state.settings.widgetsShown === false) { state.settings.widgetsShown = true; applyWidgetsShown(); } },
  });
}

`,
  ],
  ['function iconSrc(app) {\n', 'function iconSrc(app) {\n  if (hasDate(app)) return dateIcon();\n'],
  [
    'async function fetchIconFor(app, { skipBrandfetch = false } = {}) {\n',
    "async function fetchIconFor(app, { skipBrandfetch = false } = {}) {\n  if (hasDate(app)) { app.icon = { kind: 'data', source: 'date', at: Date.now(), pv: ICON_PIPELINE }; save(); return; }\n",
  ],
  // the old picture fades as one flat copy, over the new one: four fading layers were too slow without the graphics card
  [
    "  const ghosts = first ? [] : [wallBg, wallFg].filter((el) => !el.classList.contains('none')).map((el) => {\n    const g = el.cloneNode();\n    g.removeAttribute('id');\n    el.after(g);\n    return g;\n  });\n  await Promise.all(ghosts.map((g) => g.decode().catch(() => {})));\n  wallFg.classList.remove('ready');",
    "  const ghosts = first ? [] : [flatWall()];\n  if (first) wallFg.classList.remove('ready');",
  ],
  ['  await wait(first ? 0 : 1100);\n  ghosts.forEach', '  await wait(first ? 0 : 600);\n  ghosts.forEach'],
  [
    '// onShow runs as soon as the new picture',
    `function flatWall() {
  const c = document.createElement('canvas'), W = (c.width = Math.round(innerWidth * devicePixelRatio)), H = (c.height = Math.round(innerHeight * devicePixelRatio));
  const g = c.getContext('2d', { alpha: false });
  for (const im of [wallBg, wallFg]) {
    if (im.classList.contains('none') || !im.naturalWidth) continue;
    const k = Math.max(W / im.naturalWidth, H / im.naturalHeight), w = im.naturalWidth * k, h = im.naturalHeight * k;
    g.drawImage(im, (W - w) * 0.5, (H - h) * 0.42, w, h); // same crop as .wall
  }
  c.className = 'wall wall-ghost ready';
  wallFg.after(c);
  return c;
}

// onShow runs as soon as the new picture`,
  ],
  // the wallpaper and mode that follow the clock
  [
    '  state.activeProfile = id;\n  if (state.settings.splitModes) swapSettings(state, prev, id);',
    '  state.activeProfile = id;\n  syncScene(profile());\n  if (state.settings.splitModes) swapSettings(state, prev, id);',
  ],
  [
    '  if (state !== got.state || firstNotes) await store.set({ state });',
    `  if (!state.sceneDefault) { // Chill's picture follows the day from now on, unless you had picked your own
    const chill = state.profiles.find((p) => p.id === 'chill');
    if (chill?.wallpaper === 'dusk') chill.wallAuto = true;
    state.sceneDefault = true;
  }
  const slot = modeFor(state.workHours);
  if (slot && slot !== state.autoSlot && state.profiles.some((p) => p.id === slot)) {
    if (state.settings.splitModes && slot !== state.activeProfile) swapSettings(state, state.activeProfile, slot);
    state.activeProfile = slot;
  }
  if (slot) state.autoSlot = slot;
  syncScene(profile());
  loadClock();
  if (state !== got.state || firstNotes) await store.set({ state });`,
  ],
  [
    "    if (typeof fitTopbar === 'function') requestAnimationFrame(fitTopbar);\n  }\n  clearTimeout",
    "    if (typeof fitTopbar === 'function') requestAnimationFrame(fitTopbar);\n    if (booted) followClock(now);\n  }\n  clearTimeout",
  ],
  [
    '/* ============================ top bar ============================ */',
    `// Your weather city, for the widgets and the wallpaper that need to know where the sun is.
window.desk.place = () => {
  const own = state.settings.weatherLoc;
  if (own && !own.auto) return own;
  return state.profiles.flatMap((p) => p.widgets || []).find((w) => w.type === 'forecast' && w.data?.place)?.data.place || null;
};
function sceneOf(p, when = new Date()) { // never the same picture as another mode
  const i = state.profiles.indexOf(p), taken = state.profiles.filter((o, k) => o !== p && (!o.wallAuto || k < i)).map((o) => (o.wallAuto ? sceneOf(o, when) : o.wallpaper || 'builtin'));
  return sceneFor(when, window.desk.place(), taken);
}
// The pictures that take turns: see src/page/js/turns.js.
let ownPictures = null; // read once, after the first picture is up
function picturesFor(p) { // never the same picture as another mode
  const taken = state.profiles.filter((o) => o !== p).map((o) => o.wallpaper || 'builtin');
  return [...BUILTIN_ORDER, ...(ownPictures || [])].filter((id) => !taken.includes(id));
}
function syncScene(p) { // the mode that is about to show
  if (p.wallAuto) p.wallpaper = sceneOf(p);
  else if (!booted && p.wallTurn === 'unlock' && p.wallNext) showTurn(p, p.wallNext, picturesFor(p)); // Desk.exe already shows this one
  else if (booted && turnDue(p)) showTurn(p, nextPicture(p, picturesFor(p)), picturesFor(p));
}
function turnPicture({ unseen = document.hidden } = {}) {
  const p = profile();
  const id = nextPicture(p, picturesFor(p));
  if (switching || id === p.wallpaper) return;
  stashClock();
  p.wallAuto = false;
  showTurn(p, id, picturesFor(p));
  if (unseen) { loadClock(); applyTypeStyle(); }
  applyWallpaper(null, { rise: !unseen });
  save();
}
document.addEventListener('desk-locked', () => { if (profile().wallTurn === 'unlock') turnPicture({ unseen: true }); });
async function tellDesk() {
  ownPictures ??= (await listWallpapers().catch(() => [])).map((w) => w.id);
  const p = profile(), planned = p.wallNext;
  const next = planNext(p, picturesFor(p));
  if (p.wallNext !== planned) save();
  tellPictures(p.wallpaper || 'builtin', next, {
    builtin: (id) => BUILTINS[id]?.bg,
    load: async (id) => (await getWallpaper(id))?.bg,
  }).catch(() => {}); // the picture on the page doesn't depend on it
}
let dockDay = new Date().toDateString();
function followClock(now) {
  if (switching) return;
  if (now.toDateString() !== dockDay) { dockDay = now.toDateString(); renderDock(); } // today's date on Calendar
  const slot = modeFor(state.workHours, now);
  if (slot && slot !== state.autoSlot) {
    state.autoSlot = slot;
    if (slot !== state.activeProfile && state.profiles.some((p) => p.id === slot)) { switchMode(slot); return; }
    save();
  }
  if (profile().wallAuto) useWallpaper(sceneOf(profile(), now));
  else if (turnDue(profile(), now)) turnPicture();
}

/* ============================ top bar ============================ */`,
  ],
  [
    "    b.addEventListener('click', () => {\n      useWallpaper(it.id);",
    "    b.addEventListener('click', () => {\n      profile().wallTurnedAt = Date.now();\n      if (profile().wallAuto) { profile().wallAuto = false; save(); settingsUI.refresh(); }\n      useWallpaper(it.id);",
  ],
  [
    "      {\n        type: 'custom',\n        render: (el) => { el.innerHTML = '<div class=\"s-hint wall-for\"",
    `      {
        type: 'segment', label: 'Change by itself', options: TURNS,
        hint: () => turnHint(profile()),
        get: () => turnOf(profile()),
        set: (v) => { setTurn(profile(), v); save(); if (v === 'scene') useWallpaper(sceneOf(profile())); else tellDesk(); settingsUI.refresh(); },
      },
      {
        type: 'custom',
        render: (el) => { el.innerHTML = '<div class="s-hint wall-for"`,
  ],
  [
    "    icon: ICON.widgets,\n    advanced: true,\n    summary: () => (state.settings.widgetsFree ? 'Move freely' : 'Snap to grid'),\n    items: [\n      {\n        type: 'toggle', key: 'widgetsFree',",
    "    icon: ICON.widgets,\n    summary: () => { const n = (profile().widgets || []).length; return (n || 'None') + ' on'; },\n    items: [\n      { type: 'buttons', label: 'Choose widgets', hint: 'Turn each one on or off for this mode', buttons: [{ label: 'Choose widgets', onClick: () => openAddSheet('widgets') }] },\n      {\n        type: 'toggle', key: 'widgetsFree', advanced: true,",
  ],
  [
    "        type: 'toggle', label: 'Separate setups', advanced: true,",
    `        type: 'toggle', label: 'Switch modes by time', when: modesOn,
        hint: 'Work during the hours you set, Chill the rest of the time',
        get: () => !!state.workHours?.on,
        set: (v) => { state.workHours = { ...DEFAULT_HOURS, ...state.workHours, on: v }; state.autoSlot = null; save(); followClock(new Date()); settingsUI.refresh(); },
      },
      { type: 'custom', when: () => modesOn() && !!state.workHours?.on, render: (el) => hoursRow(el, () => (state.workHours = { ...DEFAULT_HOURS, ...state.workHours }), () => { state.autoSlot = null; save(); followClock(new Date()); }) },
      {
        type: 'toggle', label: 'Separate setups', advanced: true,`,
  ],
]);

// The calendar: repeating events, the panel behind the dock icon, and an easy way to the widgets.
edit('js/widgets-more.js', [
  ['async function loadEvents(url) {', 'export async function loadEvents(url) {'],
  ['function onDay(ev, day) {', 'export function onDay(ev, day) {'],
  [
    '  const events = parseIcs(await r.text());',
    '  const events = spreadRepeats(parseIcs(await r.text()), parseWhen);',
  ],
  [
    'end: e?.date || null, allDay: s.allDay };',
    `end: e?.date || null, allDay: s.allDay,
      uid: read('UID')?.value || '', rule: read('RRULE')?.value || '', off: read('STATUS')?.value === 'CANCELLED',
      recur: read('RECURRENCE-ID') ? parseWhen(read('RECURRENCE-ID').meta, read('RECURRENCE-ID').value)?.date : null,
      ex: rows.filter((x) => /^EXDATE[;:]/.test(x)).flatMap((x) => { const i = x.indexOf(':'); return x.slice(i + 1).split(',').map((v) => parseWhen(x.slice(0, i), v)?.date).filter(Boolean); }) };`,
  ],
  [
    '/* ---------------- calendar feed ---------------- */',
    "/* ---------------- calendar feed ---------------- */\nimport { spreadRepeats } from './repeat.js';",
  ],
]);
edit('newtab.html', [
  [
    'id="addBtn" title="Add an app" aria-label="Add an app"',
    'id="addBtn" title="Add apps or widgets" aria-label="Add apps or widgets"',
  ],
  [
    '  <div class="menu" id="menu" role="menu" hidden>',
    '  <div class="menu" id="deskMenu" role="menu" aria-label="Desk" hidden>\n    <button type="button" role="menuitem" data-do="place" hidden>Change location</button>\n    <button type="button" role="menuitem" data-do="widgets">Add widgets</button>\n    <button type="button" role="menuitem" data-do="shown">Hide widgets</button>\n    <button type="button" role="menuitem" data-do="next">Next picture</button>\n    <button type="button" role="menuitem" data-do="wallpaper">Change wallpaper</button>\n    <button type="button" role="menuitem" data-do="settings">Settings</button>\n  </div>\n  <div class="menu" id="menu" role="menu" hidden>',
  ],
]);
edit('js/app.js', [
  [
    "import { renderChooser } from './chooser.js';",
    "import { renderChooser } from './chooser.js';\nimport { openCalendar } from './calendar.js';",
  ],
  [
    "  b.setAttribute('aria-label', b.title);\n}",
    `  b.setAttribute('aria-label', b.title);
  b.removeAttribute('aria-pressed'); // the label already says what it does
  b.innerHTML = '<svg viewBox="0 0 24 24" width="20" height="20" aria-hidden="true"><g fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round"><path d="M2.5 12S6 5.500 12 5.500 21.500 12 21.500 12 18 18.500 12 18.500 2.500 12 2.500 12z"/><circle cx="12" cy="12" r="3"/>' + (on ? '' : '<path d="M4 4l16 16"/>') + '</g></svg>';
}
// Right-click the empty desktop
{
  const m = $('#deskMenu'), hide = () => { m.hidden = true; };
  document.addEventListener('contextmenu', (e) => {
    if (e.target.closest('.widget, .dock, .search, .topbar, .menu, .cl-panel, dialog, input, textarea')) return hide();
    e.preventDefault();
    m.querySelector('[data-do="shown"]').textContent = state.settings.widgetsShown === false ? 'Show widgets' : 'Hide widgets';
    // By position, because the picture's cut-out lies over the date and would take the click.
    const wx = wxEl.getBoundingClientRect();
    m.querySelector('[data-do="place"]').hidden = !(wx.width && e.clientX >= wx.left - 6 && e.clientX <= wx.right + 6 && e.clientY >= wx.top - 6 && e.clientY <= wx.bottom + 6);
    m.hidden = false;
    m.style.left = Math.min(e.clientX, innerWidth - m.offsetWidth - 8) + 'px';
    m.style.top = Math.min(e.clientY, bottomEdge() - m.offsetHeight - 8) + 'px';
    m.querySelector('button:not([hidden])').focus();
  });
  document.addEventListener('pointerdown', (e) => { if (!m.contains(e.target)) hide(); });
  document.addEventListener('keydown', (e) => { if (e.key === 'Escape') hide(); });
  addEventListener('blur', hide);
  m.addEventListener('click', (e) => {
    const act = e.target.closest('button')?.dataset.do;
    hide();
    if (act === 'widgets') openAddSheet('widgets');
    if (act === 'shown') $('#widgetsBtn').click();
    if (act === 'next') turnPicture();
    if (act === 'settings') openSettings();
    if (act === 'place') { window.desk.openSection('weather'); setTimeout(() => $('#citySearch').focus({ preventScroll: true }), 400); }
    if (act === 'wallpaper') { openSettings(); const s = $('#wallGrid').closest('.s-section'); if (!s.classList.contains('open')) s.querySelector('button').click(); s.scrollIntoView({ block: 'nearest' }); }
  });
}
// What the calendar shows: your own events, a Google feed, and dates from Countdown.
window.desk.calendar = () => { const c = (state.calendar = state.calendar || {}); c.events = c.events || []; return c; };
window.desk.saveCalendar = () => save();
window.desk.holidays = () => (state.holidays = state.holidays || []);
window.desk.shortcuts = () => (state.shortcuts = state.shortcuts || {});
window.desk.money = () => (state.money = state.money || {});
window.desk.saveMoney = () => save();
const everyWidget = () => state.profiles.flatMap((p) => [...(p.widgets || []), ...Object.values(p.putAway || {}).flat()]);
window.desk.calendarUrl = () => window.desk.calendar().url ?? (everyWidget().find((w) => w.type === 'agenda' && w.data?.url)?.data.url || '');
window.desk.countdowns = () => { const seen = new Set(); return everyWidget().filter((w) => w.type === 'countdown').flatMap((w) => w.data.items || []).filter((i) => !seen.has(i.id) && seen.add(i.id)); };`,
  ],
  [
    'let dragId = null;\n',
    `// The Calendar icon opens your calendar here. Ctrl+click still goes to the website.
dock.addEventListener('click', (e) => {
  const t = e.target.closest('.tile[data-id]'), app = t && findApp(t.dataset.id);
  if (!app || !hasDate(app) || e.ctrlKey || e.metaKey || e.shiftKey) return;
  e.preventDefault(); hideTip();
  openCalendar(t);
});

let dragId = null;
`,
  ],
]);

// More pictures to choose from
edit('js/app.js', [
  [
    'clockTop: 10, clockFade: 20 },\n};',
    `clockTop: 10, clockFade: 20 },
  alpenglow: { name: 'Alpenglow', by: 'Samuel Zeller', bg: 'assets/wallpaper-alpenglow.jpg', fg: 'assets/wallpaper-alpenglow-fg.webp', thumb: 'assets/wallpaper-alpenglow-thumb.jpg', clockTop: 12, clockFade: 20 },
  matterhorn: { name: 'Matterhorn', by: 'Andras Toth', bg: 'assets/wallpaper-matterhorn.jpg', fg: 'assets/wallpaper-matterhorn-fg.webp', thumb: 'assets/wallpaper-matterhorn-thumb.jpg', clockTop: 8, clockFade: 10 },
  ridges: { name: 'Blue ridges', by: 'Luca Zanon', bg: 'assets/wallpaper-ridges.jpg', thumb: 'assets/wallpaper-ridges-thumb.jpg', clockTop: 8, clockFade: 45 },
  ember: { name: 'Ember', by: 'Nitish Meena', bg: 'assets/wallpaper-ember.jpg', fg: 'assets/wallpaper-ember-fg.webp', thumb: 'assets/wallpaper-ember-thumb.jpg', clockTop: 14, clockFade: 20 },
  skyline: { name: 'Skyline', by: 'Hide Obara', bg: 'assets/wallpaper-skyline.jpg', fg: 'assets/wallpaper-skyline-fg.webp', thumb: 'assets/wallpaper-skyline-thumb.jpg', clockTop: 9, clockFade: 15 },
  aurora: { name: 'Northern Lights', by: 'Nelly Volkovich', bg: 'assets/wallpaper-aurora.jpg', fg: 'assets/wallpaper-aurora-fg.webp', thumb: 'assets/wallpaper-aurora-thumb.jpg', clockTop: 9, clockFade: 0 },
  milkyway: { name: 'Milky Way', by: 'Greg Rakozy', bg: 'assets/wallpaper-milkyway.jpg', fg: 'assets/wallpaper-milkyway-fg.webp', thumb: 'assets/wallpaper-milkyway-thumb.jpg', clockTop: 16, clockFade: 0 },
  trafford: { name: 'Old Trafford', by: 'Mark mc neill', bg: 'assets/wallpaper-trafford.jpg', thumb: 'assets/wallpaper-trafford-thumb.jpg', clockTop: 7, clockFade: 0 },
  floodlights: { name: 'Floodlights', by: 'Bart Ros', bg: 'assets/wallpaper-floodlights.jpg', thumb: 'assets/wallpaper-floodlights-thumb.jpg', clockTop: 9, clockFade: 0 },
  fog: { name: 'Fog lights', by: 'Samuele Errico Piccarini', bg: 'assets/wallpaper-fog.jpg', thumb: 'assets/wallpaper-fog-thumb.jpg', clockTop: 12, clockFade: 0 },
  taillights: { name: 'Tail lights', by: 'Gabriel Gurrola', bg: 'assets/wallpaper-taillights.jpg', thumb: 'assets/wallpaper-taillights-thumb.jpg', clockTop: 8, clockFade: 0 },
  castle: { name: 'Storm castle', by: 'Rob Jackson', bg: 'assets/wallpaper-castle.jpg', fg: 'assets/wallpaper-castle-fg.webp', thumb: 'assets/wallpaper-castle-thumb.jpg', clockTop: 8, clockFade: 0 },
  loch: { name: 'Castle on the loch', by: 'LoboStudio Hamburg', bg: 'assets/wallpaper-loch.jpg', thumb: 'assets/wallpaper-loch-thumb.jpg', clockTop: 8, clockFade: 0 },
  storm: { name: 'Lightning', by: 'Krzysztof Kotkowicz', bg: 'assets/wallpaper-storm.jpg', thumb: 'assets/wallpaper-storm-thumb.jpg', clockTop: 12, clockFade: 0 },
  manhattan: { name: 'Manhattan', by: 'Zac Ong', bg: 'assets/wallpaper-manhattan.jpg', thumb: 'assets/wallpaper-manhattan-thumb.jpg', clockTop: 14, clockFade: 0 },
  tokyo: { name: 'Tokyo neon', by: 'Frank Okay', bg: 'assets/wallpaper-tokyo.jpg', thumb: 'assets/wallpaper-tokyo-thumb.jpg', clockTop: 9, clockFade: 0 },
  fuji: { name: 'Fuji', by: 'Aditya Anjagi', bg: 'assets/wallpaper-fuji.jpg', fg: 'assets/wallpaper-fuji-fg.webp', thumb: 'assets/wallpaper-fuji-thumb.jpg', clockTop: 7, clockFade: 0 },
  pagoda: { name: 'Pagoda', by: 'Max Bender', bg: 'assets/wallpaper-pagoda.jpg', thumb: 'assets/wallpaper-pagoda-thumb.jpg', clockTop: 12, clockFade: 0 },
  torii: { name: 'Torii at sunset', by: 'Kouji Tsuru', bg: 'assets/wallpaper-torii.jpg', thumb: 'assets/wallpaper-torii-thumb.jpg', clockTop: 8, clockFade: 0 },
  howrah: { name: 'Howrah Bridge', by: 'Ravi Singh', bg: 'assets/wallpaper-howrah.jpg', thumb: 'assets/wallpaper-howrah-thumb.jpg', clockTop: 8, clockFade: 0 },
  victoria: { name: 'Victoria Memorial', by: 'Martin Jernberg', bg: 'assets/wallpaper-victoria.jpg', fg: 'assets/wallpaper-victoria-fg.webp', thumb: 'assets/wallpaper-victoria-thumb.jpg', clockTop: 6, clockFade: 0 },
  hooghly: { name: 'Hooghly sunset', by: 'Subhajit Jana', bg: 'assets/wallpaper-hooghly.jpg', thumb: 'assets/wallpaper-hooghly-thumb.jpg', clockTop: 8, clockFade: 0 },
  setu: { name: 'Vidyasagar Setu', by: 'ABHISHEK CHAKRABORTY', bg: 'assets/wallpaper-setu.jpg', thumb: 'assets/wallpaper-setu-thumb.jpg', clockTop: 6, clockFade: 0 },
  howrahnight: { name: 'Howrah at night', by: 'Akhil N', bg: 'assets/wallpaper-howrahnight.jpg', thumb: 'assets/wallpaper-howrahnight-thumb.jpg', clockTop: 7, clockFade: 0 },
  taxi: { name: 'Yellow taxi', by: 'Tojo Basu', bg: 'assets/wallpaper-taxi.jpg', thumb: 'assets/wallpaper-taxi-thumb.jpg', clockTop: 7, clockFade: 0 },
  trams: { name: 'Tram depot', by: 'Alan', bg: 'assets/wallpaper-trams.jpg', thumb: 'assets/wallpaper-trams-thumb.jpg', clockTop: 8, clockFade: 0 },
  durga: { name: 'Durga', by: 'SUSHMITA NAG', bg: 'assets/wallpaper-durga.jpg', thumb: 'assets/wallpaper-durga-thumb.jpg', clockTop: 8, clockFade: 0 },
  racer: { name: 'Racer', by: 'Aman Pal', bg: 'assets/wallpaper-racer.jpg', thumb: 'assets/wallpaper-racer-thumb.jpg', clockTop: 7, clockFade: 0 },
  camp: { name: 'Himalayan camp', by: 'Eugene Ga', bg: 'assets/wallpaper-camp.jpg', thumb: 'assets/wallpaper-camp-thumb.jpg', clockTop: 6, clockFade: 0 },
  startrails: { name: 'Star trails', by: 'Prince Patel', bg: 'assets/wallpaper-startrails.jpg', thumb: 'assets/wallpaper-startrails-thumb.jpg', clockTop: 10, clockFade: 0 },
  neonrain: { name: 'Neon rain', by: 'masahiro miyagi', bg: 'assets/wallpaper-neonrain.jpg', thumb: 'assets/wallpaper-neonrain-thumb.jpg', clockTop: 6, clockFade: 0 },
  glacier: { name: 'Himalayan glacier', by: 'Eugene Ga', bg: 'assets/wallpaper-glacier.jpg', thumb: 'assets/wallpaper-glacier-thumb.jpg', clockTop: 7, clockFade: 0 },
  cliffs: { name: 'Sea cliffs', by: 'Andrea Ferrario', bg: 'assets/wallpaper-cliffs.jpg', thumb: 'assets/wallpaper-cliffs-thumb.jpg', clockTop: 7, clockFade: 0 },
  shinjuku: { name: 'Wet Shinjuku', by: 'Pat Krupa', bg: 'assets/wallpaper-shinjuku.jpg', thumb: 'assets/wallpaper-shinjuku-thumb.jpg', clockTop: 8, clockFade: 0 },
  palms: { name: 'Red palms', by: 'Manas Manikoth', bg: 'assets/wallpaper-palms.jpg', thumb: 'assets/wallpaper-palms-thumb.jpg', clockTop: 8, clockFade: 0 },
  tram: { name: 'Night tram', by: 'Thomas Foster', bg: 'assets/wallpaper-tram.jpg', thumb: 'assets/wallpaper-tram-thumb.jpg', clockTop: 7, clockFade: 0 },
  nebula: { name: 'Carina Nebula', by: 'NASA Hubble Space Telescope', bg: 'assets/wallpaper-nebula.jpg', thumb: 'assets/wallpaper-nebula-thumb.jpg', clockTop: 12, clockFade: 0 },
};`,
  ],
  [
    "...['dusk', 'glen', 'mist', 'builtin'].map((id) => ({ id, name: BUILTINS[id].name,",
    '...BUILTIN_ORDER.map((id) => ({ id, by: BUILTINS[id].by, name: BUILTINS[id].name,',
  ],
  [
    '  await clearWallpapers().catch(() => {});',
    "  await clearWallpapers().catch(() => {});\n  window.desk.send('ownpicturegone', '*');",
  ],
  [
    'const DEFAULT_CLOCK_TOP',
    "const BUILTIN_ORDER = ['dusk', 'glen', 'mist', 'builtin', ...Object.keys(BUILTINS).filter((k) => BUILTINS[k].by)];\nconst DEFAULT_CLOCK_TOP",
  ],
  [
    '    });\n    grid.append(b);\n  }\n  const add =',
    '    });\n    grid.append(withTick(b, it.id, profile(), () => { save(); tellDesk(); }));\n  }\n  const add =',
  ],
  [
    '  try { mine = await listWallpapers(); }',
    '  try { mine = await listWallpapers(); ownPictures = mine.map((w) => w.id); }',
  ],
  [
    '        await deleteWallpaper(it.id);\n',
    "        await deleteWallpaper(it.id);\n        window.desk.send('ownpicturegone', it.id);\n        ownPictures = ownPictures.filter((id) => id !== it.id);\n",
  ],
  [
    '    b.title = it.name;\n    const im',
    '    b.title = it.by ? `${it.name}, photo by ${it.by} on Unsplash` : it.name;\n    const im',
  ],
]);

// Reminders before events and classes
edit('js/app.js', [
  [
    "import { openCalendar } from './calendar.js';",
    "import { openCalendar, ownEvents } from './calendar.js';\nimport { loadEvents } from './widgets-more.js';\nimport { fmtTime } from './timefmt.js';\nimport { startReminders, DEFAULTS as REMIND } from './reminders.js';",
  ],
  [
    '  laptopSettings(ICON.widgets, () => settingsUI.refresh()),',
    `  {
    id: 'reminders', title: 'Reminders', icon: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M6 10a6 6 0 0 1 12 0c0 5 2 6 2 6H4s2-1 2-6M10 19.500a2.200 2.200 0 0 0 4 0"/></svg>',
    summary: () => window.desk.reminderText(),
    items: [
      { type: 'toggle', label: 'Calendar events', hint: 'Yours and Google’s, on a card in the corner of the screen', get: () => remind().events, set: (v) => setRemind('events', v) },
      { type: 'toggle', label: 'Classes', hint: 'From your Timetable widget, while it is on', get: () => remind().classes, set: (v) => setRemind('classes', v) },
      { type: 'segment', label: 'Minutes before', options: [5, 10, 15, 30, 60].map((n) => ({ value: n, label: String(n) })), get: () => remind().early, set: (v) => setRemind('early', v) },
      { type: 'toggle', label: 'All-day events and countdown dates', hint: 'At 9 in the morning on the day', get: () => remind().days, set: (v) => setRemind('days', v) },
      { type: 'buttons', label: 'See what one looks like', buttons: [{ label: 'Show an example', onClick: () => window.desk.send('tryreminder') }] },
    ],
  },
  laptopSettings(ICON.widgets, () => settingsUI.refresh(), { get: () => state.settings.laptopFirst !== false, set: (v) => { state.settings.laptopFirst = v; save(); deskDock.update(); } }),`,
  ],
  [
    'let dragId = null;\n',
    `const remind = () => ({ ...REMIND, ...state.settings.remind });
const setRemind = (k, v) => { state.settings.remind = { ...remind(), [k]: v }; save(); updateReminders(); settingsUI.refresh(); };
window.desk.reminderText = () => { const r = remind(); return r.events || r.classes ? \`Reminds you \${r.early} min before\` : r.days ? 'Reminders at 9 am' : 'Reminders are off'; };
window.desk.openCalendar = () => { closeSettings(); if (!document.querySelector('.cl-panel')) openCalendar(null); };
window.desk.openSection = (id) => {
  openSettings();
  const s = document.querySelector(\`.s-section[data-id="\${id}"]\`);
  if (!s.classList.contains('open')) s.querySelector('button').click();
  s.querySelector('button').focus({ preventScroll: true });
  setTimeout(() => s.scrollIntoView({ block: 'start' }), 350);
};
let updateReminders = () => {};
const beginReminders = () => { updateReminders = startReminders({
  own: ownEvents, feedUrl: () => window.desk.calendarUrl(), loadFeed: loadEvents, settings: remind, fmt: fmtTime,
  classes: () => state.profiles.flatMap((p) => p.widgets || []).filter((w) => w.type === 'timetable').flatMap((w) => w.data.items || []),
}); };

let dragId = null;
`,
  ],
  [
    '\nboot().catch(showRecovery);',
    "\nboot().then(() => { try { beginReminders(); } catch (e) { note('Reminders could not start', e); } }, showRecovery);",
  ],
]);

// A new place shows straight away in the widgets that follow it
edit('js/app.js', [
  [
    '      save(); refreshWeather(true);\n    } catch {',
    '      save(); refreshWeather(true); widgets.reset();\n    } catch {',
  ],
  [
    '        save(); settingsUI.refresh(); refreshWeather(true);',
    '        save(); settingsUI.refresh(); refreshWeather(true); widgets.reset();',
  ],
]);

// Right-click a weather, air or sun widget to change its place
// Nothing opens behind the dock.
edit('js/widgets.js', [
  ['import { fmtTime,', "import { bottomEdge } from './room.js';\nimport { fmtTime,"],
  ['r.height / 2 - ph / 2, innerHeight - ph - 8)', 'r.height / 2 - ph / 2, bottomEdge() - ph - 8)'],
  ['Math.min(t, innerHeight - mh - 8)', 'Math.min(t, bottomEdge() - mh - 8)'],
  ['innerHeight - r.bottom - gap - 8 >= mh', 'bottomEdge() - r.bottom - gap - 8 >= mh'],
  ['Math.min(e.clientY, innerHeight - mh - 8)', 'Math.min(e.clientY, bottomEdge() - mh - 8)'],
  ['parseFloat(ctxMenu.style.top), innerHeight - mh - 8)', 'parseFloat(ctxMenu.style.top), bottomEdge() - mh - 8)'],
]);
edit('js/widgets.js', [
  [
    'ctxMenu.innerHTML = swatches + (folderFull',
    "ctxMenu.innerHTML = swatches + (['forecast', 'air', 'sky'].includes(w.type) ? '<button type=\"button\" role=\"menuitem\" data-act=\"place\">Change location</button><hr>' : '') + (folderFull",
  ],
  [
    "    if (act === 'settings') openMenu(w, ctxAt);",
    "    if (act === 'settings') openMenu(w, ctxAt);\n    if (act === 'place') { openMenu(w, ctxAt, 'edit'); setTimeout(() => document.querySelector('.wxw-loc input')?.focus(), 60); }",
  ],
]);

// Tiles for sites like WhatsApp open the installed app; right-click still offers the website
edit('js/app.js', [
  ['boot().then(() => { try {', 'startSame(() => state?.settings.laptopFirst !== false);\nboot().then(() => { try {'],
  [
    '  menuApp = findApp(t.dataset.id);\n',
    '  menuApp = findApp(t.dataset.id);\n  menu.querySelector(\'[data-act="open-new"]\').hidden = laptopFor(menuApp.url) === menuApp.url;\n',
  ],
  [
    "menu.querySelector('button:not(:disabled)').focus();",
    "menu.querySelector('button:not(:disabled):not([hidden])').focus();",
  ],
]);
edit('js/search.js', [
  ['() => go(a.url)', '() => go(laptopFor(a.url))'],
  ['go(app.url); else', 'go(laptopFor(app.url)); else'],
]);

// The morning card, and a way to open it again from the right-click menu
edit('newtab.html', [
  [
    '<button type="button" role="menuitem" data-do="widgets">Add widgets</button>',
    '<button type="button" role="menuitem" data-do="today">Show today</button>\n    <button type="button" role="menuitem" data-do="widgets">Add widgets</button>',
  ],
]);
edit('js/app.js', [
  ['import { startReminders,', "import { startMorning } from './morning.js';\nimport { startReminders,"],
  [
    "    if (act === 'widgets') openAddSheet('widgets');",
    "    if (act === 'widgets') openAddSheet('widgets');\n    if (act === 'today') showToday();",
  ],
  [
    "      { type: 'buttons', label: 'See what one looks like',",
    "      { type: 'toggle', label: 'Morning card', hint: 'Your events, to-dos, weather and air, the first time you see Desk each day', get: () => state.settings.morning !== false, set: (v) => { state.settings.morning = v; save(); } },\n      { type: 'buttons', label: 'See what one looks like',",
  ],
  [
    'let updateReminders = () => {};',
    `let showToday = () => {};
const inUse = (type) => state.profiles.flatMap((p) => p.widgets || []).filter((w) => w.type === type);
const beginMorning = () => { showToday = startMorning({
  on: () => state.settings.morning !== false, seen: () => state.morningSeen, setSeen: (day) => { state.morningSeen = day; save(); },
  unit: () => state.settings.weatherUnit, place: () => window.desk.place(), auto: () => !!state.settings.weatherLoc?.auto,
  scale: () => inUse('air')[0]?.data.scale || 'india', feedUrl: () => window.desk.calendarUrl(),
  hasTodo: () => inUse('todo').length > 0, todos: () => inUse('todo').flatMap((w) => w.data.items || []).filter((t) => !t.done).map((t) => t.text),
  classes: () => inUse('timetable').flatMap((w) => w.data.items || []),
}); };
let updateReminders = () => {};`,
  ],
  [
    "beginReminders(); } catch (e) { note('Reminders could not start', e); }",
    "beginReminders(); } catch (e) { note('Reminders could not start', e); } try { beginMorning(); } catch (e) { note('The morning card could not start', e); }",
  ],
]);

fs.cpSync(process.argv[4], out, { recursive: true });

// The search bar also understands spending, reminders, timers and sums
edit('js/search.js', [
  [
    "import { openOutside, laptopFor } from './laptop.js';",
    "import { openOutside, laptopFor } from './laptop.js';\nimport { readCommand, stopLine, clockLeft, TIP } from './commands.js';",
  ],
  ['getOptions = () => ({}) }) {', 'getOptions = () => ({}), desk }) {'],
  ['aria-live="polite"><div class="sr-label">', 'aria-live="polite"><div class="sr-cmd"></div><div class="sr-label">'],
  [
    "  let lastKey = '';\n",
    `  let lastKey = '';
  const line = results.querySelector('.sr-cmd');
  let cmd = null, chosen = false, done = 0; // what the text means, whether Enter does it, and the timer that clears a finished one
  function paintLine(c) {
    cmd = c;
    root.classList.toggle('has-cmd', !!c);
    if (!c) return line.replaceChildren();
    const words = document.createElement('span'), b = document.createElement('b'), small = document.createElement('small');
    b.textContent = c.title; small.textContent = c.detail; words.append(b, small);
    line.innerHTML = c.icon;
    line.className = 'sr-cmd' + (c.big ? ' big' : '') + (chosen && !c.said ? ' sel' : '');
    line.append(words);
    const act = c.act || (c.run && !chosen ? { label: 'Add', run: null } : null);
    if (act) {
      const x = document.createElement('button');
      x.type = 'button'; x.textContent = act.label;
      x.addEventListener('mousedown', (e) => e.preventDefault());
      x.addEventListener('click', () => { if (!act.run) return doLine(); act.run(); clearTimeout(done); line.setAttribute('aria-busy', 'false'); clearLine(); input.focus(); });
      line.append(x);
    }
    line.onclick = c.run && !c.act ? (e) => { if (!e.target.closest('button')) doLine(); } : null;
    line.style.cursor = line.onclick ? 'pointer' : '';
  }
  function clearLine() { paintLine(null); update(); }
  // Do it, then say what happened for a moment, with a way back.
  async function doLine() {
    const c = cmd;
    if (!c?.run) return;
    const after = await c.run();
    input.value = ''; chosen = false; desk.used();
    if (after.said) { after.title = after.said; after.live = false; }
    root.classList.add('has-results'); matches = []; appsBox.replaceChildren();
    paintLine({ ...after, run: null, finished: true });
    renderHint();
    clearTimeout(done);
    done = setTimeout(() => { if (cmd?.finished) clearLine(); if (!root.contains(document.activeElement)) close(); }, 6000);
  }
  // A running timer counts down in the closed bar.
  function tickTimer() {
    if (document.hidden) return;
    const t = desk.timer.get(), left = t ? t.end - Date.now() : 0;
    if (t && left <= 0) desk.timer.set(null, true);
    const hint = left > 0 ? \`Timer \${clockLeft(left)}\` : 'Search';
    if (!root.classList.contains('open')) { if (input.placeholder !== hint) input.placeholder = hint; } // writing it again redraws the screen
    else if (cmd?.live) { if (left > 0) line.querySelector('b').textContent = \`\${clockLeft(left)} left\`; else clearLine(); }
  }
  setInterval(tickTimer, 1000);
  document.addEventListener('visibilitychange', tickTimer);
`,
  ],
  [
    '    if (!force && input.value.trim()) return;\n',
    '    if (!force && (input.value.trim() || cmd?.finished)) return;\n',
  ],
  [
    '    matches = [];\n    paintEngine();\n    renderHint();',
    '    matches = []; clearTimeout(done); paintLine(null);\n    paintEngine(); tickTimer();\n    renderHint();',
  ],
  ['    paintEngine();\n  }\n  function close', '    paintEngine(); update();\n  }\n  function close'],
  [
    '    const key = q;\n    matches = q && ',
    `    const key = q;
    const said = getOptions().commands === false ? null : q ? readCommand(input.value, desk) : stopLine(desk);
    if (key !== lastKey) chosen = !!said?.sure && !!q;
    if (q || !cmd?.finished) paintLine(said);
    matches = q && !(said && chosen) && `,
  ],
  [
    "root.classList.toggle('has-results', matches.length > 0);",
    "root.classList.toggle('has-results', matches.length > 0 || !!cmd);",
  ],
  [
    "    if (!q || getOptions().hints === false) { hint.innerHTML = ''; root.classList.remove('has-hint'); return; }",
    `    const tip = !q && !cmd && root.classList.contains('open') && getOptions().hints !== false && getOptions().commands !== false && desk.fresh();
    root.classList.toggle('has-tip', tip);
    if (!q || getOptions().hints === false) { hint.innerHTML = tip ? TIP : ''; root.classList.remove('has-hint'); return; }`,
  ],
  [
    '    const app = matches[sel];\n    hint.innerHTML = app',
    `    if (cmd && chosen) {
      hint.innerHTML = \`\${cmd.run ? \`Press <kbd>Enter</kbd> to \${cmd.verb}<span class="sr-sep">·</span>\` : ''}<kbd>Shift</kbd> <kbd>Enter</kbd> to search \${e.name}\`;
      return;
    }
    const app = matches[sel];
    if (cmd && !app) { hint.innerHTML = \`Press <kbd>Enter</kbd> to search \${e.name}<span class="sr-sep">·</span><kbd>Tab</kbd> to \${cmd.verb}\`; return; }
    hint.innerHTML = app`,
  ],
  [
    '      ev.preventDefault();\n      const app = matches[sel];',
    '      ev.preventDefault();\n      if (cmd && chosen && !ev.shiftKey && input.value.trim()) { doLine(); return; }\n      const app = matches[sel];',
  ],
  [
    "    } else if ((ev.key === 'ArrowRight'",
    `    } else if (ev.key === 'Tab' && !ev.shiftKey && cmd?.act) {
      ev.preventDefault(); line.querySelector('button').focus();
    } else if (ev.key === 'Tab' && !ev.shiftKey && cmd?.run && !cmd.sure && !matches.length) {
      ev.preventDefault(); chosen = !chosen; update();
    } else if ((ev.key === 'ArrowRight'`,
  ],
]);
edit('js/app.js', [
  [
    'import { openCalendar, ownEvents }',
    "import { startPlaces, kmBetween } from './places.js';\nimport { useHolidays } from './classes.js';\nimport { changeDay } from './attendance.js';\nimport { openClasses } from './classes-panel.js';\nimport { openMoney } from './money.js';\nimport { openCalendar, ownEvents }",
  ],
  ["'weatherLoc', 'builtinClockTop',", "'weatherLoc', 'places', 'searchCommands', 'commandsUsed', 'builtinClockTop',"],
  [
    'const searchUI = createSearch({\n  root: searchEl,',
    `const classesChanged = () => { save(); document.dispatchEvent(new Event('desk-classes')); document.dispatchEvent(new Event('desk-calendar')); };
useHolidays(() => state?.holidays || []);
const calendarChanged = () => { save(); document.dispatchEvent(new Event('desk-calendar')); };
const searchUI = createSearch({
  root: searchEl,
  desk: {
    time: fmtTime,
    timer: {
      get: () => (state?.timer?.end > Date.now() ? state.timer : null),
      set: (t, quiet) => { state.timer = t; save(); if (!quiet) updateReminders(); },
    },
    events: {
      add: (e) => { window.desk.calendar().events.push(e); calendarChanged(); },
      drop: (id) => { const c = window.desk.calendar(); c.events = c.events.filter((e) => e.id !== id); calendarChanged(); },
    },
    classes: {
      places: () => { const w = inUse('timetable').find((x) => x.data.items?.length); if (w) openClasses(w, classesChanged, 'places'); },
      items: () => inUse('timetable').flatMap((w) => w.data.items || []),
      cancel: (list, day, off) => { const before = changeDay(inUse('timetable').map((w) => w.data), list, day, off); classesChanged(); return () => { before(); classesChanged(); }; },
      add: (c) => { const w = inUse('timetable').find((x) => x.data.items?.length), e = { id: Math.random().toString(36).slice(2, 10), ...c }; w.data.items.push(e); classesChanged(); return () => { w.data.items = w.data.items.filter((x) => x !== e); classesChanged(); }; },
    },
    facts: () => { const sheets = inUse('timetable').map((w) => w.data).filter((d) => d.items?.length); return { items: sheets.flatMap((d) => d.items), sheets, events: updateReminders.events?.() || ownEvents(), book: window.desk.money(), time: fmtTime }; },
    see: (what) => { if (what === 'money') return openMoney(searchEl.querySelector('.sr-input')); const w = inUse('timetable').find((x) => x.data.items?.length); if (w) openClasses(w, classesChanged, what); },
    control: (c) => window.desk.ask('control', 'control', { what: c.what, to: c.to ?? null }).catch(() => ({ error: 'Desk could not do it' })),
    used: () => { state.settings.commandsUsed = (state.settings.commandsUsed || 0) + 1; save(); },
    fresh: () => (state?.settings?.commandsUsed || 0) < 5, // the examples go away once you know them
  },`,
  ],
  [
    '    hints: state?.settings?.searchHints !== false,',
    '    hints: state?.settings?.searchHints !== false,\n    commands: state?.settings?.searchCommands !== false,',
  ],
  [
    "        type: 'toggle', label: 'Remember last service',",
    "        type: 'toggle', label: 'Understand what you type', when: () => searchShown(),\n        hint: 'Spending, reminders, timers, sums, class changes, laptop controls and questions, such as 120 lunch, cancel physics tomorrow, volume 30 or am I free friday',\n        get: () => state.settings.searchCommands !== false, set: (v) => { state.settings.searchCommands = v; save(); },\n      },\n      {\n        type: 'toggle', label: 'Remember last service',",
  ],
  [
    "      { type: 'custom', render: renderLocationRow, refresh: refreshLocationRow },",
    "      { type: 'custom', when: () => !places.both(), render: renderLocationRow, refresh: refreshLocationRow },\n      { type: 'custom', render: (el) => { el.classList.add('pl'); places.draw(el); }, refresh: () => { const box = document.querySelector('.pl'); if (box && !places.editing() && !box.querySelector('input')?.value) places.draw(box); } },\n      { type: 'custom', render: weatherCredit },",
  ],
  [
    'settings: remind, fmt: fmtTime,',
    'settings: remind, fmt: fmtTime,\n  timer: () => (state.timer ? { end: state.timer.end, said: sayLength(state.timer.ms) } : null),\n  tell: (news) => deskNotch.tell(news),',
  ],
  [
    '/* ============================ keep watching ============================ */',
    `// Home and college: everything that showed one of the two follows to the other.
const places = startPlaces({
  get: () => { const p = (state.settings.places = state.settings.places || { list: [null, null], mode: 'auto', now: null }); return p; },
  save: () => save(),
  refresh: () => settingsUI?.refresh(),
  go: (to, list) => {
    const at = { name: to.name, lat: to.lat, lon: to.lon };
    state.settings.weatherLoc = { ...at, detail: to.detail };
    for (const w of everyWidget()) if (w.data?.place && list.some((p) => p && kmBetween(p, w.data.place) < 60)) w.data.place = { ...at };
    save(); refreshWeather(true); widgets.reset();
  },
});

/* ============================ keep watching ============================ */`,
  ],
  [
    "import { startReminders, DEFAULTS as REMIND } from './reminders.js';",
    "import { startReminders, DEFAULTS as REMIND } from './reminders.js';\nimport { sayLength } from './commands.js';\nimport { startDock } from './dock.js';\nimport { startNotch } from './notch.js';\nimport { bottomEdge } from './room.js';\nimport { agenda } from './agenda.js';",
  ],
  // The dock in place of the Windows taskbar: see src/page/js/dock.js.
  [
    '/* ---------- icon queue (3 at a time) ---------- */',
    `const deskNotch = startNotch({
  twentyFour: () => !!state?.settings.clock24,
  fmt: fmtTime,
  changed: () => { if (state) settingsUI.refresh(); },
});
const deskDock = startDock({
  apps: () => (state ? profile().apps : []),
  iconOf: iconSrc,
  addressOf: (app) => laptopFor(app.url),
  onPage: (app) => !!app.builtin || hasDate(app),
  twentyFour: () => !!state?.settings.clock24,
  changed: () => { if (!state) return; settingsUI.refresh(); widgets.reset(); },
  asks: {
    add: () => { if (!addSheet.open) $('#addBtn').click(); },
    settings: (fromWindow) => {
      if (addSheet.open) addSheet.close();
      if (fromWindow) openSettings();
      else $('#settingsBtn').click();
    },
    open: (id) => dock.querySelector(\`.tile[data-id="\${id}"]\`)?.click(),
    remove: (id) => { const app = findApp(id); if (app) removeApp(app); },
    keep: (app) => laptop.keep(app),
    agenda: (when) => window.desk.send('agenda', agenda(when, { events: updateReminders.events?.() || ownEvents(), classes: inUse('timetable').flatMap((w) => w.data.items || []), time: fmtTime })),
    timer: (minutes) => { state.timer = minutes ? { end: Date.now() + minutes * 60000, ms: minutes * 60000 } : null; save(); updateReminders(); },
    order: (ids) => { profile().apps.sort((a, b) => ids.indexOf(a.id) - ids.indexOf(b.id)); save(); renderDock(); },
  },
});

/* ---------- icon queue (3 at a time) ---------- */`,
  ],
  [
    '  for (const app of apps) if (needsIcon(app)) queueIcon(app);\n}',
    "  for (const app of apps) if (needsIcon(app)) queueIcon(app);\n  for (const app of apps) darken(app);\n  deskDock.update();\n}\n\n// Once for each laptop app: draws the light tile it was saved with again, as a dark one.\nasync function darken(app) {\n  const tile = iconCache.get(app.id);\n  if (!tile || !isLaptop(app) || app.icon?.source !== 'custom' || app.icon.pv >= ICON_PIPELINE) return;\n  app.icon.pv = ICON_PIPELINE;\n  if (await isLightTile(tile)) queueIcon(app);\n  else save();\n}",
  ],
  [
    '.forEach((old) => old.replaceWith(tileFor(app)));',
    '.forEach((old) => old.replaceWith(tileFor(app)));\n  deskDock.update();',
  ],
  [
    "onChange: (v) => { setClock24(v); lastMinute = ''; widgets.reset(); },",
    "onChange: (v) => { setClock24(v); lastMinute = ''; widgets.reset(); deskDock.update(); updateReminders(); },",
  ],
  ["    title: 'App bar',", "    title: 'Dock',"],
  [
    "summary: () => `${state.settings.barStyle === 'drawer'",
    "summary: () => deskDock.isOn() ? 'In place of the Windows taskbar' : `${state.settings.barStyle === 'drawer'",
  ],
  [
    "      {\n        type: 'segment', key: 'barStyle', label: 'Style',",
    "      deskDock.setting,\n      deskNotch.setting,\n      {\n        type: 'segment', key: 'barStyle', label: 'Style', when: () => !deskDock.isOn(),",
  ],
  ["key: 'barScale', label: 'Bar size',", "key: 'barScale', label: 'Bar size', when: () => !deskDock.isOn(),"],
  ["key: 'barCount', label: 'Icons shown',", "key: 'barCount', label: 'Icons shown', when: () => !deskDock.isOn(),"],
]);
// A photo covers its whole widget and is a button, so dragging it picks the widget up, and a click still changes it
edit('js/widgets.js', [
  [
    '      if (e.target.closest(\'button, a, input, textarea, select, label, [contenteditable="true"]\')) return;\n      const r = el',
    "      const onPicture = !!e.target.closest('.gp');\n      if (!onPicture && e.target.closest('button, a, input, textarea, select, label, [contenteditable=\"true\"]')) return;\n      const r = el",
  ],
  ['if (!onHead && !onEdge) { holdToLift', 'if (!onHead && !onEdge && !onPicture) { holdToLift'],
  // Shifted as a finished picture, not laid out and drawn again for every step
  [
    "      el.style.left = p.x + 'px';\n      el.style.top = p.y + 'px';\n      if (!snapping) return;",
    '      el.style.translate = `${p.x - r.left}px ${p.y - r.top}px`;\n      if (!snapping) return;',
  ],
  [
    "      el.classList.remove('dragging');\n      el.style.width = '';",
    "      el.classList.remove('dragging');\n      el.style.width = '';\n      el.style.translate = '';",
  ],
  [
    '        off();\n        getSelection()?.removeAllRanges();',
    '        off();\n        eatClick(pid);\n        getSelection()?.removeAllRanges();',
  ],
  [
    "      // the click that ends this press shouldn't also press whatever is under the pointer\n      const eat = (ev) => { ev.preventDefault(); ev.stopPropagation(); };\n      addEventListener('click', eat, true);\n      const dropEat = (ev) => { if (ev.pointerId !== pid) return; removeEventListener('pointerup', dropEat, true); setTimeout(() => removeEventListener('click', eat, true), 0); };\n      addEventListener('pointerup', dropEat, true);\n",
    '      eatClick(pid);\n',
  ],
  [
    '  function settle(el, from) {',
    "  // The click that ends a move shouldn't also press whatever is under the pointer.\n  function eatClick(pid) {\n    const eat = (ev) => { ev.preventDefault(); ev.stopPropagation(); };\n    const done = (ev) => {\n      if (ev.pointerId !== pid) return;\n      removeEventListener('pointerup', done, true);\n      removeEventListener('pointercancel', done, true);\n      setTimeout(() => removeEventListener('click', eat, true), 0);\n    };\n    addEventListener('click', eat, true);\n    addEventListener('pointerup', done, true);\n    addEventListener('pointercancel', done, true);\n  }\n\n  function settle(el, from) {",
  ],
]);

// Things other programs leave for Desk: see src/page/js/inbox.js.
edit('js/widgets.js', [
  [
    "      draw();\n    },\n    chips: (w) => [\n      { label: 'Tasks left',",
    `      draw();
      const redraw = () => {
        if (!body.isConnected) document.removeEventListener('desk-todos', redraw);
        else if (!list.querySelector('.todo-edit')) draw(); // a task being edited draws the list when it is done
      };
      document.addEventListener('desk-todos', redraw);
    },
    chips: (w) => [
      { label: 'Tasks left',`,
  ],
]);
edit('js/app.js', [
  [
    "import { startReminders, DEFAULTS as REMIND } from './reminders.js';",
    "import { startReminders, DEFAULTS as REMIND } from './reminders.js';\nimport { startInbox } from './inbox.js';",
  ],
  [
    'let clockShown = false;\n',
    `const beginInbox = () => startInbox({
  todos: () => [profile(), ...state.profiles.filter((p) => p !== profile())].flatMap((p) => p.widgets || []).filter((w) => w.type === 'todo').map((w) => w.data),
  saveTodos: () => { save(); document.dispatchEvent(new Event('desk-todos')); },
  spent: () => window.desk.money().entries || [],
  sheets: () => inUse('timetable').map((w) => w.data),
  saveClasses: () => classesChanged(),
  countdowns: () => [profile(), ...state.profiles.filter((p) => p !== profile())].flatMap((p) => p.widgets || []).filter((w) => w.type === 'countdown').map((w) => w.data),
  calendar: () => window.desk.calendar().events,
  saveDates: () => calendarChanged(),
});
let clockShown = false;
`,
  ],
  ["window.desk.send('ready')));\n}", "window.desk.send('ready')));\n  beginInbox();\n}"],
]);
// Dark tiles behind website icons too. A black logo keeps its white one, or it would disappear.
edit('js/icons.js', [
  ['export const ICON_PIPELINE = 4;', 'export const ICON_PIPELINE = 5;'],
  [
    / {6}const tint = [\s\S]*?colourful logo → soft tinted white\n/,
    "      top = '#2d353a'; bottom = '#252b30';             // colourful logo → dark tile\n",
  ],
]);

// Colours that follow the wallpaper: see src/page/js/theme.js.
edit('js/app.js', [
  [
    "import { startInbox } from './inbox.js';",
    "import { startInbox } from './inbox.js';\nimport { coloursFor, wear } from './theme.js';\nimport { gather, deal, warm } from './shuffle.js';\nimport { TURNS, turnOf, turnHint, setTurn, turnDue, nextPicture, show as showTurn, planNext, tellPictures, withTick } from './turns.js';",
  ],
  [
    'function readWallPalette() {\n  wallPalette = pictureColors(wallBg);\n',
    `function followWallpaper() {
  wear(state.settings.ownColours ? null : coloursFor(wallPalette));
}
function readWallPalette() {
  wallPalette = pictureColors(wallBg);
  followWallpaper();
`,
  ],
  [
    "      { type: 'slider', key: 'wallBlur',",
    `      {
        type: 'toggle', label: 'Colours follow the wallpaper',
        hint: 'Widgets, buttons, the dock and the notch take their colour from the picture',
        get: () => !state.settings.ownColours,
        set: (v) => { state.settings.ownColours = !v; save(); followWallpaper(); },
      },
      { type: 'slider', key: 'wallBlur',`,
  ],
  [
    "  widgetLayer.classList.add('mode-out');\n  await wait(220);\n",
    '  const next = BUILTINS[profile().wallpaper] || {};\n  warm(next.bg, next.fg);\n  await Promise.all([gather(widgetLayer), wait(220)]);\n',
  ],
  ["  requestAnimationFrame(() => widgetLayer.classList.remove('mode-out'));\n", '  deal(widgetLayer);\n'],
]);
// The wallpaper that moves, matchday, and Marvel mode: see alive.js, matchday.js and marvel.js in src/page/js.
edit('js/app.js', [
  [
    "import { coloursFor, wear } from './theme.js';",
    "import { coloursFor, wear } from './theme.js';\nimport { bringToLife, stopLife } from './alive.js';\nimport { startMatchday, matchLook, skipMatch, refreshMatch } from './matchday.js';\nimport { isMarvel, marvelMode, suitColours, suitOf, SUIT_CHOICES, openRing } from './marvel.js';",
  ],
  // On a matchday every mode shows the same picture, and keeps its own for afterwards.
  [
    "const wallKey = (p) => p?.wallpaper || 'builtin';",
    "const wallKey = (p) => matchLook()?.picture || p?.wallpaper || 'builtin';",
  ],
  [
    "  let id = profile().wallpaper || 'builtin';\n  tellDesk();",
    '  let id = wallKey(profile());\n  const throughRing = ringNext;\n  ringNext = false;\n  tellDesk();',
  ],
  // The ring cuts a hole in this copy, so then it has to be able to be see-through.
  ['function flatWall() {', 'function flatWall(alpha) {'],
  ["c.getContext('2d', { alpha: false })", "c.getContext('2d', { alpha })"],
  ['const ghosts = first ? [] : [flatWall()];', 'const ghosts = first ? [] : [flatWall(throughRing)];'],
  [
    '  const first = shownWall === null;\n  shownWall = id;\n',
    '  const first = shownWall === null;\n  shownWall = id;\n  stopLife();\n',
  ],
  [
    "    ghosts.forEach((g) => g.classList.remove('ready'));\n  });\n  await wait(first ? 0 : 600);\n",
    "    if (!throughRing) ghosts.forEach((g) => g.classList.remove('ready'));\n  });\n  await (throughRing && ghosts.length ? openRing(ghosts[0]) : wait(first ? 0 : 600));\n",
  ],
  [
    '  wallUrls.forEach(URL.revokeObjectURL);\n  wallUrls = urls;\n}',
    '  wallUrls.forEach(URL.revokeObjectURL);\n  wallUrls = urls;\n  setTimeout(liven, first ? LIFE_WAITS : 0);\n}',
  ],
  [
    'let shownWall = null;\n',
    `let shownWall = null;
let ringNext = false; // the next picture comes through the ring of sparks
const LIFE_WAITS = 2500; // after the start, so moving pictures never slow it
let outside = null; // the weather code, once it is known
function liven() {
  if (!shownWall) return;
  bringToLife(wallBg, shownWall, {
    code: state.settings.weatherOn ? outside : null,
    glow: isMarvel(profile()),
    life: currentWallRec?.life,
    on: !state.settings.wallStill,
  });
}
addEventListener('resize', () => { clearTimeout(liven.t); liven.t = setTimeout(liven, 400); });
`,
  ],
  [
    'function paintWeather(w) {\n',
    'function paintWeather(w) {\n  const before = outside;\n  outside = w && state.settings.weatherOn ? w.code : null;\n  if (outside !== before) liven();\n',
  ],
  [
    '  wear(state.settings.ownColours ? null : coloursFor(wallPalette));',
    '  wear(matchLook()?.colours || suitColours(profile()) || (state.settings.ownColours ? null : coloursFor(wallPalette)));',
  ],
  [
    '  const prev = state.activeProfile;\n  stashClock();\n  state.activeProfile = id;\n',
    '  const prev = state.activeProfile;\n  stashClock();\n  state.activeProfile = id;\n  ringNext = !matchLook() && state.profiles.some((p) => isMarvel(p) && [prev, id].includes(p.id));\n',
  ],
  ['  const next = BUILTINS[profile().wallpaper] || {};\n', '  const next = BUILTINS[wallKey(profile())] || {};\n'],
  // Picking another picture on a matchday ends it.
  [
    '  if (switching || id === p.wallpaper) return;\n  stashClock();\n',
    '  if (switching || id === p.wallpaper) return;\n  if (!unseen) skipMatch();\n  stashClock();\n',
  ],
  [
    "  const p = profile();\n  if ((p.wallpaper || 'builtin') === id) return;\n",
    "  const p = profile();\n  if ((p.wallpaper || 'builtin') === id) return;\n",
  ],
  ['      profile().wallTurnedAt = Date.now();\n', '      profile().wallTurnedAt = Date.now();\n      skipMatch();\n'],
  [
    "  tellPictures(p.wallpaper || 'builtin', next, {",
    "  const dressed = matchLook()?.picture;\n  tellPictures(dressed || p.wallpaper || 'builtin', dressed ? null : next, {",
  ],
  [
    '  return [...BUILTIN_ORDER, ...(ownPictures || [])].filter((id) => !taken.includes(id));',
    '  const own = ownPictures || [];\n  return (isMarvel(p) && own.length ? own : [...BUILTIN_ORDER, ...own]).filter((id) => !taken.includes(id));',
  ],
  [
    '  setTimeout(showClockFirst',
    '  startMatchday({ settings: () => state.settings, save, changed: matchChanged });\n  setTimeout(showClockFirst',
  ],
  [
    'let dockDay = new Date().toDateString();\n',
    `let dressed = null; // the matchday picture that is up
function matchChanged() {
  const picture = matchLook()?.picture || null;
  if (picture === dressed || !booted) return;
  dressed = picture;
  loadClock();
  applyWallpaper(null, { rise: true });
}
let dockDay = new Date().toDateString();
`,
  ],
  [
    "      { type: 'slider', key: 'wallBlur',",
    `      {
        type: 'segment', label: 'Suit', options: SUIT_CHOICES, when: () => isMarvel(profile()),
        hint: 'The colours of widgets, the dock and the notch in this mode',
        get: () => suitOf(profile()),
        set: (v) => { profile().suit = v; save(); followWallpaper(); },
      },
      {
        type: 'toggle', label: 'Moving wallpaper',
        hint: 'Rain, snow, fog, stars and city lights that move a little, and the weather outside. Rests while a window covers the desktop',
        get: () => !state.settings.wallStill,
        set: (v) => { state.settings.wallStill = !v; save(); liven(); },
      },
      {
        type: 'toggle', label: 'Matchday',
        hint: 'Old Trafford, red glass and a countdown when Manchester United play. Needs the notch, which follows the matches',
        get: () => !state.settings.matchOff,
        set: (v) => { state.settings.matchOff = !v; state.settings.matchSkip = null; save(); refreshMatch(); },
      },
      { type: 'slider', key: 'wallBlur',`,
  ],
  [
    '  box.append(add);\n}\n',
    `  box.append(add);
  if (full || state.profiles.some(isMarvel)) return;
  const marvel = document.createElement('button');
  marvel.type = 'button';
  marvel.className = 'btn sm ghost';
  marvel.textContent = 'Add Marvel mode';
  marvel.title = 'Uses the photos you add yourself';
  marvel.addEventListener('click', () => {
    const mode = marvelMode(ownPictures || []);
    state.profiles.push(mode);
    if (state.settings.splitModes) state.modeSettings[mode.id] = { ...state.settings };
    save(); renderProfiles(); settingsUI.refresh();
  });
  box.append(marvel);
}
`,
  ],
  // Dune left the set.
  [
    '  if (!state.sceneDefault) {',
    "  for (const p of state.profiles) {\n    if (p.wallpaper === 'dune') p.wallpaper = 'glacier';\n    if (p.wallNext === 'dune') delete p.wallNext;\n  }\n  if (!state.sceneDefault) {",
  ],
]);
// Every dark panel takes the shade that theme.js sets.
{
  const file = path.join(out, 'styles.css');
  const styles = fs.readFileSync(file, 'utf8');
  fs.writeFileSync(file, styles.replace(/rgba\(8, 12, 14, ([.\d]+)\)/g, 'rgb(var(--shade) / $1)'));
}
