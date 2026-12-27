// Sun times, moon phase, and which built-in scene fits the time of day. Worked out here, no service needed.
const RAD = Math.PI / 180,
  DAY = 86400000;

// Sunrise equation (accurate to a few minutes, which is plenty for a desktop).
export function sunTimes(lat, lon, when = new Date()) {
  const noon = new Date(when);
  noon.setHours(12, 0, 0, 0);
  const n = Math.round(noon.getTime() / DAY - 0.5 + 2440588 - 2451545 + lon / 360);
  const j = n - lon / 360;
  const m = (357.5291 + 0.98560028 * j) % 360;
  const c = 1.9148 * Math.sin(m * RAD) + 0.02 * Math.sin(2 * m * RAD) + 0.0003 * Math.sin(3 * m * RAD);
  const l = (m + c + 282.9372) % 360;
  const transit = 2451545 + j + 0.0053 * Math.sin(m * RAD) - 0.0069 * Math.sin(2 * l * RAD);
  const dec = Math.asin(Math.sin(l * RAD) * Math.sin(23.4397 * RAD));
  const cos = (Math.sin(-0.833 * RAD) - Math.sin(lat * RAD) * Math.sin(dec)) / (Math.cos(lat * RAD) * Math.cos(dec));
  const date = (jd) => new Date((jd - 2440587.5) * DAY);
  if (cos > 1 || cos < -1) return { noon: date(transit), always: cos < -1 ? 'day' : 'night' };
  const w = Math.acos(cos) / RAD / 360;
  return { rise: date(transit - w), noon: date(transit), set: date(transit + w) };
}

// 0 new, 0.5 full, back to 1.
export function moonPhase(when = new Date()) {
  const p = ((when.getTime() - Date.UTC(2000, 0, 6, 18, 14)) / DAY / 29.530588853) % 1;
  return p < 0 ? p + 1 : p;
}
export const moonName = (p) =>
  [
    'New moon',
    'Waxing crescent',
    'First quarter',
    'Waxing gibbous',
    'Full moon',
    'Waning gibbous',
    'Last quarter',
    'Waning crescent',
  ][Math.round(p * 8) % 8];

// Mist in the morning, the glen by day, dusk around sunset, starlit mountains at night.
// `taken`: pictures the other modes are using, so two modes never look the same.
export function sceneFor(when = new Date(), place = null, taken = []) {
  const best = sceneAt(when, place),
    next = { builtin: 'dusk', dusk: 'glen', glen: 'mist', mist: 'glen' };
  let pick = best;
  for (let i = 0; i < 4 && taken.includes(pick); i++) pick = next[pick];
  return taken.includes(pick) ? best : pick;
}
function sceneAt(when, place) {
  const at = (h) => {
    const d = new Date(when);
    d.setHours(0, h * 60, 0, 0);
    return d.getTime();
  };
  const s = place ? sunTimes(place.lat, place.lon, when) : {};
  const rise = s.rise?.getTime() ?? at(6.5),
    set = s.set?.getTime() ?? at(18),
    t = when.getTime(),
    hour = 3600000;
  if (s.always) return s.always === 'day' ? 'glen' : 'builtin';
  if (t < rise - 0.7 * hour || t >= set + 1.2 * hour) return 'builtin';
  if (t < rise + 3 * hour) return 'mist';
  return t < set - 1.5 * hour ? 'glen' : 'dusk';
}
