// What Marvel brings next, and what has come out since 2023. Films and new shows come from "When is the next MCU
// film?", and new seasons and episodes from TVmaze. Nothing about you is sent. Both are asked once a day.
const FILMS = 'https://www.whenisthenextmcufilm.com/api?date=';
const SHOWS = 'https://api.tvmaze.com/shows/';
const FIRST_DAY = '2023-05-01'; // the film service knows nothing older
const MOST_ASKS = 40;
const SAVED = 'desk-marvel';
const DAY = 24 * 60 * 60 * 1000;
const RETRY = 30 * 60 * 1000;

// Shows that come back for more seasons, by their number at TVmaze. The film service only knows a show's first day.
const RETURNING = [
  63234, // Daredevil: Born Again
  58951, // X-Men '97
  58952, // Your Friendly Neighborhood Spider-Man
  58949, // Marvel Zombies
];

/* ---------- reading the answers ---------- */

export function readRelease(its) {
  if (!its?.title || !/^\d{4}-\d{2}-\d{2}$/.test(its.release_date)) return null;
  const film = its.type === 'Movie';
  return {
    id: `${film ? 'film' : 'show'}-${its.id}`,
    title: its.title,
    kind: film ? 'Film' : 'Show',
    date: its.release_date,
    poster: its.poster_url || '',
  };
}

export function readEpisode(show) {
  const next = show?._embedded?.nextepisode;
  if (!next?.airdate) return null;
  const starts = next.number === 1;
  return {
    id: `episode-${next.id}`,
    title: show.name,
    kind: starts ? `Season ${next.season}` : `Season ${next.season}, episode ${next.number}`,
    date: next.airdate,
    poster: show.image?.original || '',
  };
}

const byDate = (a, b) => a.date.localeCompare(b.date);

// Coming has today in it. A show's first season can be in both lists, and then the film service's entry goes.
export function arrange(releases, episodes, today) {
  const isTwice = (one) => episodes.some((other) => other.title === one.title && other.date >= today);
  const coming = [...releases.filter((one) => one.date >= today && !isTwice(one)), ...episodes].filter(
    (one) => one.date >= today,
  );
  return {
    coming: coming.sort(byDate),
    out: releases
      .filter((one) => one.date < today)
      .sort(byDate)
      .reverse(),
  };
}

/* ---------- asking ---------- */

async function ask(address) {
  const answer = await fetch(address);
  if (!answer.ok) throw new Error('answer ' + answer.status);
  return answer.json();
}

// Each answer holds the next two after a date, so the list is walked two at a time.
async function readReleases() {
  const found = [];
  let after = FIRST_DAY;
  for (let asks = 0; asks < MOST_ASKS; asks++) {
    const answer = await ask(FILMS + after);
    const pair = [readRelease(answer), readRelease(answer.following_production)].filter(Boolean);
    found.push(...pair);
    if (pair.length < 2) break;
    after = pair[1].date;
  }
  if (!found.length) throw new Error('no releases');
  return found;
}

// A show that can't be read is left out, rather than losing the films with it.
async function readEpisodes() {
  const shows = await Promise.all(RETURNING.map((id) => ask(`${SHOWS}${id}?embed=nextepisode`).catch(() => null)));
  return shows.map(readEpisode).filter(Boolean);
}

function readSaved() {
  try {
    return JSON.parse(localStorage.getItem(SAVED));
  } catch {
    return null; // damaged: it is asked for again
  }
}

let asking = null;
let failedAt = 0;

async function renew() {
  const [releases, episodes] = await Promise.all([readReleases(), readEpisodes()]);
  const fresh = { at: Date.now(), releases, episodes };
  localStorage.setItem(SAVED, JSON.stringify(fresh));
  return fresh;
}

// Gives the last list at once when it is old or the internet is away, and null when there never was one.
export async function releases() {
  const saved = readSaved();
  const isFresh = saved && Date.now() - saved.at < DAY;
  if (isFresh || Date.now() - failedAt < RETRY) return saved;
  asking ??= renew()
    .catch(() => {
      failedAt = Date.now();
      return saved;
    })
    .finally(() => {
      asking = null;
    });
  return asking;
}
