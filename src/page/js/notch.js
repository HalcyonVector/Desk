// The notch at the top of the screen. Desk.exe draws it; the page tells it what is coming up and which
// timer is running.
import { dueSoon } from './reminders.js';

const KEPT = 8; // the notch shows three, and moves on to the next by itself
const EVERYTHING = { events: true, classes: true, days: true, early: 0 };

// The next few events and classes, including the one going on now.
export function comingUp({ events, classes, now = new Date(), fmt }) {
  return dueSoon({ events, classes, now, fmt, settings: EVERYTHING, untilOver: true })
    .slice(0, KEPT)
    .map(({ title, note, start, until, allDay }) => ({ title, note, start, until, allDay }));
}

export function startNotch({ twentyFour, fmt, changed }) {
  let on = false;
  let sent = '';

  window.chrome?.webview?.addEventListener('message', ({ data }) => {
    if (data.type !== 'notchstate') return;
    on = data.value;
    changed();
  });
  window.desk.send('notch?');

  return {
    tell({ events, classes, timer }) {
      const news = { plan: comingUp({ events, classes, fmt }), timerEnd: timer?.end ?? null, twentyFour: twentyFour() };
      const text = JSON.stringify(news);
      if (text === sent) return;
      sent = text;
      window.desk.send('notch', news);
    },
    setting: {
      type: 'toggle',
      label: 'Notch at the top of the screen',
      hint: 'Music, a timer, what is next, the sound of each app, a shelf for files, the clipboard and Manchester United. Reminders appear in it too',
      get: () => on,
      set: (value) => window.desk.send('notchon', !!value),
    },
  };
}
