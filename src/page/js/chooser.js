// The "Widgets" tab: a switch for every widget. Turning one off puts it away with its contents and place.
const GROUPS = [
  [
    'day',
    'Your day',
    ['calendar', 'agenda', 'todo', 'money', 'countdown', 'marvel', 'timetable', 'habits', 'pomodoro', 'year', 'photos'],
  ],
  ['outside', 'Outside', ['forecast', 'air', 'sky', 'worldclock']],
  ['laptop', 'This laptop', ['nowplaying', 'laptop', 'recent', 'glassfolder', 'folder']],
  ['notes', 'Notes and code', ['notes', 'capture', 'github']],
];
const MANY = ['todo', 'capture', 'folder', 'glassfolder', 'worldclock', 'forecast', 'countdown']; // ones people keep two of

// layer.add(type, saved) puts a widget on screen and returns it, or nothing when there is no room.
export function renderChooser(box, { types, profile, modeName, layer, save, show }) {
  const p = profile(),
    list = () => (p.widgets = p.widgets || []);
  p.putAway = p.putAway || {};
  const mine = (type) => list().filter((w) => w.type === type);
  const note = document.querySelector('#widgetNote');
  const count = () => {
    const n = list().length;
    note.textContent = `${n ? n : 'No'} widget${n === 1 ? '' : 's'} on${modeName() ? ` in ${modeName()}. Each mode keeps its own` : ''}.`;
    note.classList.remove('full');
  };
  const full = () => {
    note.textContent = 'There’s no room left for that one. Turn another off, or make one smaller, then try again.';
    note.classList.add('full');
    note.scrollIntoView({ block: 'nearest' });
  };

  function on(type) {
    show();
    const saved = p.putAway[type] || [];
    if (!saved.length) return !!layer.add(type);
    const waiting = saved.filter((w) => !layer.add(type, w));
    if (waiting.length) p.putAway[type] = waiting;
    else delete p.putAway[type];
    return waiting.length < saved.length;
  }
  function off(type) {
    p.putAway[type] = [...(p.putAway[type] || []), ...mine(type)];
    p.widgets = list().filter((w) => w.type !== type);
    save();
    layer.render();
  }

  box.replaceChildren(
    ...GROUPS.map(([, title, ids]) => {
      const sec = document.createElement('section'),
        h = document.createElement('h3'),
        grid = document.createElement('div');
      h.textContent = title;
      grid.className = 'wc-grid';
      for (const type of ids.filter((t) => types[t])) {
        const t = types[type],
          card = document.createElement('div'),
          b = document.createElement('button');
        card.className = 'widget-card';
        b.type = 'button';
        b.className = 'wc-switch';
        b.setAttribute('role', 'switch');
        b.innerHTML = `<span class="wc-icon">${t.icon}</span><span class="wc-text"><span class="wc-name"></span><span class="wc-desc"></span></span><span class="wc-knob" aria-hidden="true"></span>`;
        b.querySelector('.wc-name').textContent = t.name;
        b.querySelector('.wc-desc').textContent = t.description;
        card.append(b);
        const more = MANY.includes(type) && document.createElement('button');
        if (more) {
          more.type = 'button';
          more.className = 'wc-more';
          card.append(more);
        }
        const sync = () => {
          const n = mine(type).length;
          b.setAttribute('aria-checked', String(n > 0));
          if (more) {
            more.hidden = !n;
            more.textContent = n > 1 ? `Add another (${n} on)` : 'Add another';
          }
        };
        b.addEventListener('click', () => {
          const ok = mine(type).length ? (off(type), true) : on(type);
          save();
          sync();
          if (ok) count();
          else full();
        });
        if (more)
          more.addEventListener('click', () => {
            const ok = layer.add(type);
            sync();
            if (ok) count();
            else full();
          });
        sync();
        grid.append(card);
      }
      sec.append(h, grid);
      return sec;
    }),
  );
  count();
}
