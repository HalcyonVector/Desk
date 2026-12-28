// Spending: type "120 lunch" and see what is left this month, and where the money went.
// Both modes share one list, kept with the rest of Desk's settings on this laptop.
const pad = (n) => String(n).padStart(2, '0');
const keyOf = (d) => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
const dateOf = (k) => {
  const [y, m, d] = k.split('-').map(Number);
  return new Date(y, m - 1, d);
};
const monthOf = (d) => keyOf(d).slice(0, 7);
const stepMonth = (m, n) => {
  const [y, k] = m.split('-').map(Number);
  return monthOf(new Date(y, k - 1 + n, 1));
};
const lengthOf = (m) => {
  const [y, k] = m.split('-').map(Number);
  return new Date(y, k, 0).getDate();
};
const el = (tag, cls = '', text) => {
  const e = document.createElement(tag);
  if (cls) e.className = cls;
  if (text != null) e.textContent = text;
  return e;
};
const button = (cls, text, run) => {
  const b = el('button', cls, text);
  b.type = 'button';
  b.addEventListener('click', run);
  return b;
};
const sum = (list) => Math.round(list.reduce((a, e) => a + e.amt, 0) * 100) / 100;

/* ---------- the list ---------- */
const book = () => {
  const b = window.desk.money();
  b.entries = b.entries || [];
  b.budgets = b.budgets || {};
  b.learnt = b.learnt || {};
  return b;
};
const changed = () => {
  window.desk.saveMoney();
  document.dispatchEvent(new Event('desk-money'));
};
export const showMoney = (n) => money(n);
export function addSpend(got) {
  const entry = {
    id: got.id || Math.random().toString(36).slice(2, 10),
    amt: got.amt,
    what: got.what,
    type: typeFor(got.what),
    date: got.date || keyOf(new Date()),
  };
  book().entries.push(entry);
  changed();
  return entry;
}
export const dropSpend = (id) => {
  book().entries = book().entries.filter((e) => e.id !== id);
  changed();
};
const money = (n) =>
  (n < 0 ? '-' : '') +
  (book().sign || '₹') +
  Math.abs(n).toLocaleString(book().sign && book().sign !== '₹' ? undefined : 'en-IN', {
    minimumFractionDigits: Number.isInteger(n) ? 0 : 2,
    maximumFractionDigits: 2,
  });
// A budget counts from the month it was set until the next change, so old months keep theirs.
export function budgetFor(budgets, month) {
  const k = Object.keys(budgets)
    .filter((x) => x <= month)
    .sort()
    .at(-1);
  return k ? budgets[k] : 0;
}
const setBudget = (text) => {
  const n = Math.round(parseFloat(String(text).replace(/[^\d.]/g, '')) || 0);
  book().budgets[monthOf(new Date())] = n;
  changed();
};

const TYPES = [
  [
    'Food',
    /\b(food|lunch|dinner|breakfast|brunch|snacks?|swiggy|zomato|mess|canteen|cafe|chai|tea|coffee|pizza|burger|biryani|dosa|momos?|maggi|juice|ice ?cream|restaurant|dominos|mcdonalds?|kfc|starbucks|subway)\b/i,
  ],
  [
    'Groceries',
    /\b(grocer(y|ies)|blinkit|zepto|instamart|bigbasket|dmart|milk|bread|eggs?|fruits?|vegetables?|supermarket)\b/i,
  ],
  [
    'Travel',
    /\b(travel|uber|ola|rapido|auto|rickshaw|cab|taxi|bus|metro|train|irctc|flight|indigo|petrol|fuel|parking|toll|ticket)\b/i,
  ],
  [
    'Study',
    /\b(books?|notebooks?|prints?|printouts?|xerox|photocop(y|ies)|stationery|pens?|course|udemy|exam|fees?|lab)\b/i,
  ],
  ['Bills', /\b(bills?|recharge|rent|hostel|laundry|wifi|internet|electricity|jio|airtel|vi|haircut|salon)\b/i],
  ['Fun', /\b(movies?|cinema|pvr|netflix|prime|spotify|youtube|games?|steam|party|concert|bowling|trip|outing)\b/i],
  [
    'Shopping',
    /\b(shopping|amazon|flipkart|myntra|ajio|meesho|clothes|shirt|tshirt|jeans|shoes|bag|gift|decathlon)\b/i,
  ],
  ['Health', /\b(medicines?|doctor|pharmacy|chemist|apollo|hospital|gym|dentist|health)\b/i],
  ['Other', /$^/],
];
// The type a name is known by, or '' when Desk has never heard of it.
export const typeKnown = (what) => {
  const t = typeFor(what);
  return t === 'Other' && !book().learnt[what.toLowerCase()] ? '' : t;
};
const typeFor = (what) => book().learnt[what.toLowerCase()] || TYPES.find(([, r]) => r.test(what))?.[0] || 'Other';

// "120 lunch", "auto 60 yesterday", "₹1,200 books on 21". Gives { amt, what, date } or null when there is no amount.
export function readSpend(text, now = new Date()) {
  let t = ` ${text.trim()} `,
    date = null;
  const back = (n) => keyOf(new Date(now.getFullYear(), now.getMonth(), now.getDate() - n));
  t = t.replace(/\s(yesterday|today)\s/i, (m, w) => {
    date = back(/y/i.test(w[0]) ? 1 : 0);
    return ' ';
  });
  if (!date)
    t = t.replace(/\son (\d{1,2})(?:st|nd|rd|th)?\s/i, (m, d) => {
      let day = new Date(now.getFullYear(), now.getMonth(), +d);
      if (day > now) day = new Date(now.getFullYear(), now.getMonth() - 1, +d);
      if (!+d || day.getDate() !== +d) return m;
      date = keyOf(day);
      return ' ';
    });
  const found = [...t.matchAll(/(?<=\s)(₹|rs\.?|inr|[$€£])?\s?(\d[\d,]*(?:\.\d{1,2})?)(k)?(?:\/-)?(?=\s)/gi)]
    .map((m) => ({ m, n: Math.round(parseFloat(m[2].replace(/,/g, '')) * (m[3] ? 1000 : 1) * 100) / 100 }))
    .filter((x) => x.n > 0 && x.n < 1e8);
  if (!found.length) return null;
  const best = found.find((x) => x.m[1]) || found.reduce((a, b) => (b.n > a.n ? b : a)); // "2 coffees 120" is 120
  const what = (t.slice(0, best.m.index) + ' ' + t.slice(best.m.index + best.m[0].length))
    .replace(/\s+/g, ' ')
    .trim()
    .replace(/^(for|on|at|to)\s+/i, '')
    .slice(0, 60);
  return { amt: best.n, what: what ? what[0].toUpperCase() + what.slice(1) : 'No note', date };
}

export function tally(entries, by) {
  const out = new Map();
  for (const e of entries) {
    const name = by === 'place' ? e.what : e.type,
      k = name.toLowerCase(),
      had = out.get(k) || { k, name, amt: 0, n: 0 };
    had.amt = Math.round((had.amt + e.amt) * 100) / 100;
    had.n++;
    out.set(k, had);
  }
  return [...out.values()].sort((a, b) => b.amt - a.amt || a.name.localeCompare(b.name));
}

// What the month looks like in one figure and one line.
function headline(month, now = new Date()) {
  const b = book(),
    here = monthOf(now),
    list = b.entries.filter((e) => e.date.startsWith(month)),
    spent = sum(list),
    budget = budgetFor(b.budgets, month);
  const left = Math.round((budget - spent) * 100) / 100,
    days = lengthOf(month) - now.getDate() + 1;
  if (budget && month === here)
    return left >= 0
      ? {
          big: money(left),
          word: 'left',
          line: days > 1 ? `${money(Math.floor(left / days))} a day for ${days} days` : 'Last day of the month',
        }
      : { big: money(-left), word: 'over', line: `Your budget was ${money(budget)}`, over: true };
  if (budget)
    return {
      big: money(spent),
      word: 'spent',
      line: left >= 0 ? `${money(left)} under your budget` : `${money(-left)} over your budget`,
      over: left < 0,
    };
  const before = b.entries.filter(
      (e) => e.date.startsWith(stepMonth(month, -1)) && (month !== here || +e.date.slice(8) <= now.getDate()),
    ),
    was = sum(before);
  const gap = Math.round((spent - was) * 100) / 100;
  return {
    big: money(spent),
    word: 'spent',
    line: !was
      ? month === here
        ? 'this month so far'
        : `in ${list.length} ${list.length === 1 ? 'purchase' : 'purchases'}`
      : gap
        ? `${money(Math.abs(gap))} ${gap > 0 ? 'more' : 'less'} than ${month === here ? 'this time last month' : 'the month before'}`
        : 'Same as the month before',
  };
}

// The month as a climbing line: spending so far, against an even pace to the budget, or last month when there is none.
function drawMonth(month, W, H, now = new Date()) {
  const b = book(),
    n = lengthOf(month),
    here = monthOf(now),
    last = month === here ? now.getDate() : n,
    budget = budgetFor(b.budgets, month);
  const climb = (m, upto) => {
    const day = Array(upto + 1).fill(0);
    for (const e of b.entries) if (e.date.startsWith(m) && +e.date.slice(8) <= upto) day[+e.date.slice(8)] += e.amt;
    for (let i = 1; i <= upto; i++) day[i] += day[i - 1];
    return day;
  };
  const mine = climb(month, last),
    prev = stepMonth(month, -1),
    old = budget ? null : climb(prev, lengthOf(prev));
  const top = Math.max(budget, mine.at(-1), old?.at(-1) || 0, 1) * 1.06,
    base = H - 18;
  const x = (d) => ((d / n) * W).toFixed(1),
    y = (v) => (base - (v / top) * (base - 6)).toFixed(1);
  const steps = (list) =>
    list.slice(1).reduce((p, v, i) => p + `H${x(i)}V${y(v)}`, `M0 ${y(0)}`) + `H${x(Math.min(n, list.length - 1))}`;
  const line = steps(mine),
    guide = budget
      ? `<path class="mo-pace" d="M0 ${y(0)}L${W} ${y(budget)}"/>`
      : old.at(-1)
        ? `<path class="mo-pace" d="${steps(old)}"/>`
        : '';
  const over = budget && mine.at(-1) > budget ? ' over' : '';
  const ticks = [1, 10, 20, n]
    .map(
      (d) =>
        `<text x="${d === 1 ? 0 : d === n ? W : x(d - 0.5)}" y="${H - 3}" text-anchor="${d === 1 ? 'start' : d === n ? 'end' : 'middle'}">${d}</text>`,
    )
    .join('');
  return `<svg viewBox="0 0 ${W} ${H}" class="mo-chart${over}" aria-hidden="true"><path class="mo-base" d="M0 ${base}H${W}"/>${mine.at(-1) ? `<path class="mo-fill" d="${line}V${base}H0Z"/>` : ''}${guide}${mine.at(-1) ? `<path class="mo-line" d="${line}"/><circle class="mo-dot" cx="${x(last)}" cy="${y(mine.at(-1))}" r="3.5"/>` : ''}${ticks}</svg>`;
}
const guideName = (month) =>
  budgetFor(book().budgets, month)
    ? 'Dashed: an even pace to your budget'
    : book().entries.some((e) => e.date.startsWith(stepMonth(month, -1)))
      ? 'Dashed: the month before'
      : '';

function addForm(onAdd, say) {
  const f = el('form', 'mo-add'),
    i = Object.assign(el('input', 'w-input'), {
      type: 'text',
      name: 'spend',
      maxLength: 90,
      autocomplete: 'off',
      placeholder: '120 lunch…',
    }),
    b = el('button', '', '+');
  i.setAttribute('aria-label', 'Add what you spent, such as 120 lunch');
  b.type = 'submit';
  b.setAttribute('aria-label', 'Add');
  f.append(i, b);
  f.addEventListener('submit', (e) => {
    e.preventDefault();
    if (!i.value.trim()) return i.focus();
    const got = readSpend(i.value);
    if (!got) {
      say('Add an amount too, like 120 lunch');
      return i.focus();
    }
    i.value = '';
    const entry = addSpend(got);
    if (onAdd) {
      onAdd(entry);
      redraw?.();
    }
    i.focus();
  });
  return f;
}
const newest = (list) =>
  list
    .map((e, i) => [e, i])
    .sort((a, b) => b[0].date.localeCompare(a[0].date) || b[1] - a[1])
    .map(([e]) => e);

function bars(rows, total, most, pick, chosen) {
  const ul = el('ul', 'mo-bars');
  for (const r of rows.slice(0, most)) {
    const li = el('li'),
      b = button('', null, () => pick(r)),
      track = el('i');
    track.style.setProperty('--w', r.amt / rows[0].amt);
    b.append(el('span', '', r.name), el('b', '', money(r.amt)), track);
    b.title = `${r.n} ${r.n === 1 ? 'time' : 'times'}, ${Math.round((r.amt / total) * 100)}% of the month`;
    if (chosen !== undefined) b.setAttribute('aria-pressed', String(chosen === r.k));
    li.append(b);
    ul.append(li);
  }
  return ul;
}

/* ---------- the widget ---------- */
function mountMoney(body, size) {
  const root = el('div', `mo mo-${size}`),
    top = button('mo-top', null, () => openMoney(root.querySelector('.mo-top'))),
    mid = el('div', 'mo-mid');
  let told = 0;
  const say = (t) => {
    root.querySelector('.mo-line-text').textContent = t;
    clearTimeout(told);
    told = setTimeout(draw, 3500);
  };
  const form = addForm(null, say);
  if (size === '4x2') {
    const left = el('div', 'mo-side');
    left.append(top, form);
    root.append(left, mid);
  } else root.append(top, ...(size === '4x4' ? [mid] : []), form);
  body.replaceChildren(root);
  function draw() {
    if (!root.isConnected) return;
    const month = monthOf(new Date()),
      h = headline(month),
      list = book().entries.filter((e) => e.date.startsWith(month));
    const fig = el('span', `mo-fig${h.over ? ' over' : ''}`),
      line = el('small', 'mo-line-text', h.line);
    line.setAttribute('role', 'status');
    fig.append(el('b', '', h.big), ` ${h.word}`);
    top.replaceChildren(fig, line);
    top.title = 'See the whole month';
    if (size === '2x2') return;
    if (!list.length)
      return mid.replaceChildren(
        el('p', 'mo-none', 'Nothing spent yet this month. Type an amount and what it was for.'),
      );
    const total = sum(list),
      most = bars(tally(list, 'type'), total, size === '4x4' ? 4 : 4, (r) => openMoney(top, r.k));
    if (size === '4x4') {
      const c = el('div');
      c.innerHTML = drawMonth(month, 370, 104);
      mid.replaceChildren(c.firstChild, most);
    } else mid.replaceChildren(most);
  }
  let day = keyOf(new Date());
  const stop = () => {
    clearInterval(timer);
    document.removeEventListener('desk-money', update);
  };
  const update = () => {
    if (root.isConnected) draw();
    else stop();
  };
  const timer = setInterval(() => {
    if (!root.isConnected) return stop();
    const k = keyOf(new Date());
    if (k !== day) {
      day = k;
      draw();
    }
  }, 60000);
  document.addEventListener('desk-money', update);
  draw();
  requestAnimationFrame(draw);
}

/* ---------- the whole month ---------- */
let panel = null,
  opener = null,
  redraw = null,
  escape = null;
export function closeMoney() {
  if (!panel) return;
  document.removeEventListener('desk-money', redraw);
  panel.remove();
  panel = null;
  if (opener?.isConnected) opener.focus({ preventScroll: true });
}
export function openMoney(from, type = null) {
  closeMoney();
  opener = from || null;
  const now = new Date();
  let month = monthOf(now),
    by = 'type',
    chosen = type,
    editing = null;
  panel = el('div', 'mo-panel mo');
  panel.setAttribute('role', 'dialog');
  panel.setAttribute('aria-label', 'Spending');
  const head = el('header'),
    title = el('h2'),
    left = el('section', 'mo-left'),
    right = el('section', 'mo-right'),
    status = el('p', 'mo-status');
  status.setAttribute('role', 'status');
  const back = button('cl-step', '‹', () => go(-1)),
    next = button('cl-step', '›', () => go(1));
  back.setAttribute('aria-label', 'Previous month');
  next.setAttribute('aria-label', 'Next month');
  const shut = button('mo-shut', 'Close', closeMoney);
  head.append(title, back, next, shut);
  const go = (n) => {
    month = stepMonth(month, n);
    chosen = null;
    editing = null;
    status.textContent = '';
    draw();
  };
  const say = (t) => {
    status.textContent = t;
  };
  const form = addForm((e) => {
    month = e.date.slice(0, 7);
    chosen = null;
    editing = null;
    say(`Added ${money(e.amt)} under ${e.type}`);
  }, say);
  const list = el('div', 'mo-list'),
    what = el('div', 'mo-what');
  right.append(form, status, what, list);
  panel.append(head, left, right);
  document.body.append(panel);

  const budget = el('label', 'mo-budget'),
    field = Object.assign(el('input', 'w-input'), {
      type: 'text',
      inputMode: 'numeric',
      name: 'budget',
      maxLength: 9,
      autocomplete: 'off',
      placeholder: 'Not set',
    });
  budget.append(el('span', '', 'Monthly budget'), field);
  field.addEventListener('change', () => setBudget(field.value));
  field.addEventListener('keydown', (e) => {
    if (e.key === 'Enter') field.blur();
  });

  function row(e) {
    const li = el('li');
    if (editing !== e.id) {
      const b = button('mo-row', null, () => {
        editing = e.id;
        draw();
        list.querySelector('.mo-edit input')?.focus();
      });
      const t = el('span');
      t.append(el('b', '', e.what), el('small', '', e.type));
      b.append(t, el('strong', '', money(e.amt)));
      b.title = 'Change or remove';
      b.dataset.id = e.id;
      li.append(b);
      return li;
    }
    const f = el('form', 'mo-edit'),
      i = Object.assign(el('input', 'w-input'), {
        type: 'text',
        name: 'edit',
        maxLength: 90,
        autocomplete: 'off',
        value: `${e.amt} ${e.what}`,
      }),
      s = el('select', 'w-input');
    i.setAttribute('aria-label', 'Amount and what it was for');
    s.name = 'type';
    s.setAttribute('aria-label', 'Type');
    s.append(...TYPES.map(([n]) => new Option(n, n, false, n === e.type)));
    const save = el('button', 'mo-save', 'Save');
    save.type = 'submit';
    const gone = button('', 'Remove', () => {
      if (!gone.classList.contains('sure')) {
        gone.classList.add('sure');
        gone.textContent = 'Really remove?';
        return;
      }
      book().entries = book().entries.filter((x) => x !== e);
      editing = null;
      say(`Removed ${e.what}`);
      changed();
      form.querySelector('input').focus();
    });
    gone.addEventListener('blur', () => {
      gone.classList.remove('sure');
      gone.textContent = 'Remove';
    });
    f.append(i, s, save, gone);
    f.addEventListener('submit', (ev) => {
      ev.preventDefault();
      const got = readSpend(i.value);
      if (!got) {
        say('Keep an amount in it, like 120 lunch');
        return i.focus();
      }
      const renamed = got.what !== e.what,
        moved = s.value !== e.type;
      Object.assign(e, {
        amt: got.amt,
        what: got.what,
        type: moved || !renamed ? s.value : typeFor(got.what),
        ...(got.date && { date: got.date }),
      });
      if (moved) book().learnt[got.what.toLowerCase()] = s.value; // next time it goes to the same place
      editing = null;
      say('Saved');
      changed();
      list.querySelector(`[data-id="${e.id}"]`)?.focus();
    });
    li.append(f);
    return li;
  }

  function draw() {
    const all = book().entries.filter((e) => e.date.startsWith(month)),
      total = sum(all),
      h = headline(month),
      rows = tally(all, by);
    title.textContent = dateOf(month + '-01').toLocaleDateString(undefined, { month: 'long', year: 'numeric' });
    next.disabled = month >= monthOf(new Date());
    const fig = el('p', `mo-fig${h.over ? ' over' : ''}`);
    fig.append(el('b', '', h.big), ` ${h.word}`);
    const chart = el('div');
    chart.innerHTML = drawMonth(month, 340, 120);
    const tabs = el('div', 'mo-tabs');
    tabs.setAttribute('role', 'group');
    tabs.setAttribute('aria-label', 'Group by');
    for (const [k, n] of [
      ['type', 'By type'],
      ['place', 'By place'],
    ]) {
      const b = button('', n, () => {
        by = k;
        chosen = null;
        draw();
        left.querySelector(`[data-by="${k}"]`).focus();
      });
      b.dataset.by = k;
      b.setAttribute('aria-pressed', String(by === k));
      tabs.append(b);
    }
    if (document.activeElement !== field)
      field.value = budgetFor(book().budgets, month) ? budgetFor(book().budgets, month).toLocaleString('en-IN') : '';
    budget.hidden = month !== monthOf(new Date());
    const where = rows.length
      ? bars(
          rows,
          total,
          40,
          (r) => {
            chosen = chosen === r.k ? null : r.k;
            editing = null;
            draw();
            left.querySelectorAll('.mo-bars button')[rows.indexOf(rows.find((x) => x.k === r.k))]?.focus();
          },
          chosen,
        )
      : el('p', 'mo-none', 'Nothing here yet.');
    const at = left.querySelector('.mo-bars')?.scrollTop || 0,
      note = guideName(month);
    left.replaceChildren(
      fig,
      el(
        'p',
        'mo-sub',
        budgetFor(book().budgets, month) && month === monthOf(new Date())
          ? `${h.line}. ${money(total)} spent so far`
          : h.line,
      ),
      chart.firstChild,
      ...(note ? [el('p', 'mo-note', note)] : []),
      tabs,
      where,
      budget,
    );
    where.scrollTop = at;

    const show = newest(all.filter((e) => !chosen || (by === 'place' ? e.what : e.type).toLowerCase() === chosen)),
      pickd = rows.find((r) => r.k === chosen);
    what.replaceChildren(
      ...(pickd
        ? [
            el('h3', '', `${pickd.name}, ${money(pickd.amt)}`),
            button('', 'Show all', () => {
              chosen = null;
              draw();
            }),
          ]
        : []),
    );
    const days = [];
    for (const e of show) {
      if (days.at(-1)?.[0] !== e.date) days.push([e.date, []]);
      days.at(-1)[1].push(e);
    }
    const k = keyOf(new Date()),
      y = keyOf(new Date(new Date().setDate(new Date().getDate() - 1)));
    const top = list.scrollTop;
    list.replaceChildren(
      ...(days.length
        ? days.map(([d, es]) => {
            const box = el('div'),
              hd = el('h4'),
              ul = el('ul');
            hd.append(
              el(
                'span',
                '',
                d === k
                  ? 'Today'
                  : d === y
                    ? 'Yesterday'
                    : dateOf(d).toLocaleDateString(undefined, { weekday: 'short', day: 'numeric', month: 'short' }),
              ),
              el('span', '', money(sum(es))),
            );
            ul.append(...es.map(row));
            box.append(hd, ul);
            return box;
          })
        : [
            el(
              'p',
              'mo-none',
              month === monthOf(new Date())
                ? 'Type an amount and what it was for, such as 120 lunch, auto 60 yesterday, or 450 books on 12.'
                : 'Nothing was added this month.',
            ),
          ]),
    );
    list.scrollTop = top;
  }
  redraw = draw;
  document.addEventListener('desk-money', redraw);
  escape = () => {
    if (editing) {
      const id = editing;
      editing = null;
      draw();
      list.querySelector(`[data-id="${id}"]`)?.focus();
    } else closeMoney();
  };
  draw();
  form.querySelector('input').focus({ preventScroll: true });
}
document.addEventListener('pointerdown', (e) => {
  if (panel && !panel.contains(e.target) && !opener?.contains(e.target)) {
    opener = null;
    closeMoney();
  }
});

document.addEventListener(
  'keydown',
  (e) => {
    if (e.key === 'Escape' && panel) {
      e.preventDefault();
      e.stopPropagation();
      escape();
    }
  },
  true,
);

const icon =
  '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M7 5h10M7 9.500h10M7 5h3.500a4.500 4.500 0 0 1 0 9H7l7 6"/></svg>';
export const moneyWidget = {
  name: 'Spending',
  icon,
  hideName: true,
  description: 'Type “120 lunch” to add it. See what’s left this month and where it went.',
  size: '4x4',
  sizes: ['2x2', '4x2', '4x4'],
  create: () => ({}),
  mount: (body, w) => mountMoney(body, w.size),
  settings: () => [
    {
      label: 'Monthly budget',
      hint: 'Leave it empty to only track what you spend',
      text: true,
      max: 9,
      placeholder: '8000',
      get: () => budgetFor(book().budgets, monthOf(new Date())) || '',
      set: (v) => setBudget(v),
    },
    {
      label: 'Currency',
      choice: [
        ['₹', '₹'],
        ['$', '$'],
        ['€', '€'],
        ['£', '£'],
      ],
      get: () => book().sign || '₹',
      set: (v) => {
        book().sign = v;
        changed();
      },
    },
    { actions: [{ label: 'See the whole month', run: () => openMoney(null) }] },
  ],
};
