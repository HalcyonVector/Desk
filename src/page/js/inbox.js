// Carries out what another program on this laptop left for Desk: something to add, to tick off, to mark, or to take
// back. See src/Inbox.cs. Each keeps the name it came with, so the same one is never carried out twice.
import { changeDay, markKey } from './attendance.js';
import { keyOf, planned } from './classes.js';
import { addSpend, dropSpend, readSpend, showMoney } from './money.js';

const LONGEST = 120; // the same as in the To-do widget
const LONGEST_NAME = 50; // the same as in the Countdown widget
const SAVED = 200; // milliseconds. The page saves shortly after a change, and the answer should come after that.

const trimmed = (text, most) =>
  String(text ?? '')
    .trim()
    .slice(0, most);

/** "2027-01-14" as a day, or null when there is no such day. */
function dayOf(key) {
  const [year, month, day] = String(key ?? '')
    .split('-')
    .map(Number);
  const date = new Date(year, month - 1, day);
  return keyOf(date) === key ? date : null;
}

// todos: the data of every To-do widget, the current mode's first. saveTodos: keeps them and shows them again.
// spent: every purchase. sheets: the data of every Timetable widget. saveClasses: keeps them and shows them again.
// countdowns: the data of every Countdown widget. calendar: your own events. saveDates: keeps both.
export function startInbox({ todos, saveTodos, spent, sheets, saveClasses, countdowns, calendar, saveDates }) {
  // What was changed since Desk opened, with the way back.
  const changed = new Map();
  const listWith = (id) => todos().find((list) => list.items?.some((item) => item.id === id));

  function addTodo({ id, text }) {
    const words = trimmed(text, LONGEST);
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

  // The same task can be on the list of both modes, so it is ticked off on each.
  function tickTodo({ id, text }) {
    const wanted = trimmed(text, LONGEST).toLowerCase();
    const before = [];
    let words = '';
    for (const list of todos()) {
      const item = list.items?.find((one) => !one.done && one.text.trim().toLowerCase() === wanted);
      if (!item) continue;
      words = item.text;
      before.push({ list, item, place: list.items.indexOf(item) });
      item.done = true;
      if (list.completed === 'remove') list.items = list.items.filter((one) => one !== item);
    }
    if (!words) return { problem: 'notodo' };
    saveTodos();
    const answer = { text: words };
    changed.set(id, {
      answer,
      back() {
        for (const { list, item, place } of before) {
          item.done = false;
          if (!list.items.includes(item)) list.items.splice(place, 0, item);
        }
        saveTodos();
      },
    });
    return answer;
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

  // went: true, false, or null for a class that was cancelled.
  function markClasses({ id, classes, went }) {
    const ways = [];
    for (const { name, from, date } of Array.isArray(classes) ? classes : []) {
      const day = dayOf(date);
      const isIt = (one) => one.name === name && one.from === from && day && planned(one, day);
      const holders = sheets().filter(({ items }) => items?.some(isIt));
      if (!holders.length) continue;
      if (went === null) ways.push(changeDay(holders, holders[0].items.filter(isIt), day, true));
      else ways.push(...holders.map((sheet) => answerFor(sheet, markKey({ name, from }, day), went ? 1 : 0)));
    }
    if (!ways.length) return { problem: 'noclass' };
    saveClasses();
    const answer = { count: ways.length };
    changed.set(id, {
      answer,
      back() {
        for (const back of ways.reverse()) back();
        saveClasses();
      },
    });
    return answer;
  }

  function answerFor(sheet, key, value) {
    sheet.marks = sheet.marks || {};
    const before = sheet.marks[key];
    sheet.marks[key] = value;
    return () => {
      if (before == null) delete sheet.marks[key];
      else sheet.marks[key] = before;
    };
  }

  const datesWith = (id) =>
    [...countdowns().map((data) => data.items), calendar()].find((all) => all?.some((one) => one.id === id));

  // Into the Countdown widget, or into the calendar when there is none.
  function addDate({ id, text, date }) {
    const name = trimmed(text, LONGEST_NAME);
    if (!name) return { problem: 'empty' };
    if (!dayOf(date)) return { problem: 'nodate' };
    const [data] = countdowns();
    if (!datesWith(id)) {
      if (data) data.items.push({ id, name, date });
      else calendar().push({ id, date, title: name });
      saveDates();
    }
    return { text: name, date, list: data ? 'Countdown' : 'calendar' };
  }

  function takeBack({ of }) {
    const known = changed.get(of);
    if (known) {
      changed.delete(of);
      known.back();
      return known.answer;
    }
    const list = listWith(of);
    if (list) {
      const { text } = list.items.find((item) => item.id === of);
      list.items = list.items.filter((item) => item.id !== of);
      saveTodos();
      return { text };
    }
    const dates = datesWith(of);
    if (dates) {
      const [gone] = dates.splice(
        dates.findIndex((one) => one.id === of),
        1,
      );
      saveDates();
      return { text: gone.name ?? gone.title };
    }
    const entry = spent().find((one) => one.id === of);
    if (!entry) return { problem: 'gone' };
    dropSpend(of);
    return describe(entry);
  }

  const KINDS = {
    todo: addTodo,
    tick: tickTodo,
    spend: addPurchase,
    mark: markClasses,
    countdown: addDate,
    undo: takeBack,
  };

  function carryOut(one) {
    if (!Object.hasOwn(KINDS, one.kind)) return { problem: 'unknown' };
    return changed.get(one.id)?.answer ?? KINDS[one.kind](one);
  }

  window.chrome?.webview?.addEventListener('message', ({ data }) => {
    if (data.type !== 'inbox') return;
    for (const one of data.value) {
      const answer = carryOut(one);
      setTimeout(() => window.desk.send('inboxdone', { id: one.id, done: !answer.problem, ...answer }), SAVED);
    }
  });
  window.desk.send('inbox?');
}
