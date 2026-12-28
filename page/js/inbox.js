// Adds what another program on this laptop left for Desk: a to-do, a purchase, or a wish to take one back.
// See src/Inbox.cs. Each keeps the name it came with, so the same one is never added twice.
import { keyOf } from './classes.js';
import { addSpend, dropSpend, readSpend, showMoney } from './money.js';

const LONGEST = 120; // the same as in the To-do widget
const SAVED = 200; // milliseconds. The page saves shortly after a change, and the answer should come after that.

// todos: the data of every To-do widget, the current mode's first. saveTodos: keeps them and shows them again.
// spent: every purchase.
export function startInbox({ todos, saveTodos, spent }) {
  const listWith = (id) => todos().find((list) => list.items?.some((item) => item.id === id));

  function addTodo({ id, text }) {
    const words = String(text ?? '')
      .trim()
      .slice(0, LONGEST);
    const [list] = todos();
    if (!list) return { problem: 'nolist' };
    if (!words) return { problem: 'empty' };
    if (!listWith(id)) {
      const item = { id, text: words, done: false };
      list.items = list.newOnTop ? [item, ...(list.items || [])] : [...(list.items || []), item];
      saveTodos();
    }
    return { text: words, list: list.title || 'To-do' };
  }

  const describe = ({ what, amt, type, date }) => ({ what, amount: showMoney(amt), type, date });

  function addPurchase({ id, text, made }) {
    const there = spent().find((entry) => entry.id === id);
    if (there) return describe(there);
    // It counts for the day it was asked, also when Desk opens later.
    const asked = new Date(Number(made) || Date.now());
    const got = readSpend(String(text ?? ''), asked);
    if (!got) return { problem: 'noamount' };
    return describe(addSpend({ ...got, id, date: got.date || keyOf(asked) }));
  }

  function takeBack({ of }) {
    const list = listWith(of);
    if (list) {
      const { text } = list.items.find((item) => item.id === of);
      list.items = list.items.filter((item) => item.id !== of);
      saveTodos();
      return { text };
    }
    const entry = spent().find((one) => one.id === of);
    if (!entry) return { problem: 'gone' };
    dropSpend(of);
    return describe(entry);
  }

  const KINDS = { todo: addTodo, spend: addPurchase, undo: takeBack };

  window.chrome?.webview?.addEventListener('message', ({ data }) => {
    if (data.type !== 'inbox') return;
    for (const one of data.value) {
      const answer = Object.hasOwn(KINDS, one.kind) ? KINDS[one.kind](one) : { problem: 'unknown' };
      setTimeout(() => window.desk.send('inboxdone', { id: one.id, done: !answer.problem, ...answer }), SAVED);
    }
  });
  window.desk.send('inbox?');
}
