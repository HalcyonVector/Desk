import test from 'node:test';
import assert from 'node:assert/strict';
import { arrange, readEpisode, readRelease } from '../src/page/js/marvel.js';

const release = (title, date, type = 'Movie') => readRelease({ id: title.length, title, type, release_date: date });
const episode = (name, airdate, season = 2, number = 1) =>
  readEpisode({ name, _embedded: { nextepisode: { id: 7, season, number, airdate } } });

test('an answer without a title or a real date is left out', () => {
  assert.equal(readRelease(null), null);
  assert.equal(readRelease({}), null);
  assert.equal(readRelease({ title: 'Blade', release_date: null }), null);
  assert.equal(readEpisode({ name: 'X-Men', _embedded: {} }), null);
  assert.equal(readEpisode({ name: 'X-Men' }), null);
});

test('a season says when it starts, and which episode is next after that', () => {
  assert.equal(episode('Zombies', '2027-10-01').kind, 'Season 2');
  assert.equal(episode('Zombies', '2027-10-08', 2, 3).kind, 'Season 2, episode 3');
});

test('what is out today still counts as coming, and the rest is newest first', () => {
  const list = [release('Old', '2024-07-24'), release('Newer', '2025-07-23'), release('Now', '2027-01-01')];
  const { coming, out } = arrange([...list, release('Later', '2027-12-15')], [], '2027-01-01');
  assert.deepEqual(
    coming.map((one) => one.title),
    ['Now', 'Later'],
  );
  assert.deepEqual(
    out.map((one) => one.title),
    ['Newer', 'Old'],
  );
});

test('episodes stand between the films by date, past ones go, and a new show is not listed twice', () => {
  const films = [release('Film', '2027-12-15'), release('Show', '2027-03-04', 'TV Show')];
  const { coming } = arrange(films, [episode('Show', '2027-03-04', 1), episode('Gone', '2026-12-30')], '2027-01-01');
  assert.deepEqual(
    coming.map((one) => `${one.title} ${one.kind}`),
    ['Show Season 1', 'Film Film'],
  );
});
