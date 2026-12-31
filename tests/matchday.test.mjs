import './globals.mjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

const { middleOf, momentOf, resultWords, untilKickOff } = await import('../src/page/js/matchday.js');
const match = { id: 'a', home: true, start: 0, playing: true, over: false, clock: "52'", ours: 1, theirs: 0 };

test('counts down in hours, minutes and seconds', () => {
  assert.equal(untilKickOff(2 * 3600e3 + 14 * 60e3 + 8e3), '2:14:08');
  assert.equal(untilKickOff(500), '0:00:01');
  assert.equal(untilKickOff(-5), '0:00:00');
});

test('the home team is always on the left', () => {
  assert.equal(middleOf(match, 0).big, '1 - 0');
  assert.equal(middleOf({ ...match, home: false }, 0).big, '0 - 1');
});

test('shows the wait, then the minute, then the result', () => {
  assert.equal(middleOf({ ...match, playing: false, start: 60e3 }, 0).small, 'to kick-off');
  assert.equal(middleOf({ ...match, playing: false, start: 0 }, 1).small, 'kick-off');
  assert.equal(middleOf(match, 0).small, "52'");
  assert.equal(middleOf({ ...match, over: true }, 0).small, 'Full time, United win');
  assert.equal(resultWords({ ours: 1, theirs: 1 }), 'Full time, a draw');
});

test('celebrates only United goals and wins that happen while Desk watches', () => {
  assert.equal(momentOf(match, { ...match, ours: 2 }), 'Goal');
  assert.equal(momentOf(match, { ...match, theirs: 1 }), null);
  assert.equal(momentOf(null, match), null);
  assert.equal(momentOf({ ...match, id: 'b', ours: 0 }, match), null);
  assert.equal(momentOf(match, { ...match, over: true }), 'United win');
  assert.equal(momentOf({ ...match, over: true }, { ...match, over: true }), null);
});
