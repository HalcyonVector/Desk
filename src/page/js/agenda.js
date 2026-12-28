// What is planned on each day, for the calendar in the notifications panel.
import { onDay } from './widgets-more.js';
import { keyOf, meets } from './classes.js';

const endOf = (day) => new Date(day.getFullYear(), day.getMonth(), day.getDate() + 1).getTime();
const clockTime = (day, hm) => new Date(`${keyOf(day)}T${hm}`);

// from: the first day, as "2026-12-28". events: from the calendar. classes: from the timetable. time: writes a clock time.
export function agenda({ from, days }, { events, classes, time }) {
  const [year, month, first] = from.split('-').map(Number);
  const out = {};
  for (let i = 0; i < days; i++) {
    const day = new Date(year, month - 1, first + i);
    const span = (start, end) => time(start) + (end ? ` to ${time(end)}` : '');
    const planned = [
      ...events
        .filter((event) => onDay(event, day))
        .map((event) => ({
          title: event.title,
          when: event.allDay ? event.note || 'All day' : span(event.start, event.end),
          at: event.allDay ? 0 : event.start.getTime(),
          ends: event.allDay ? endOf(day) : (event.end || event.start).getTime(),
        })),
      ...classes
        .filter((one) => meets(one, day))
        .map((one) => ({
          title: one.name,
          when: span(clockTime(day, one.from), one.to && clockTime(day, one.to)) + (one.room ? `, ${one.room}` : ''),
          at: clockTime(day, one.from).getTime(),
          ends: clockTime(day, one.to || one.from).getTime(),
        })),
    ];
    if (planned.length)
      out[keyOf(day)] = planned.sort((a, b) => a.at - b.at).map(({ title, when, ends }) => ({ title, when, ends }));
  }
  return out;
}
