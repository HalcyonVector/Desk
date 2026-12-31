// Marvel mode: a mode like the others that takes only your own photos, can wear a suit's colours, and is entered
// through a ring of sparks.
export const MARVEL = 'marvel';

// accent: buttons, marks and lines. second: small details. shade: the glass, as red, green and blue.
const SUITS = {
  iron: { label: 'Iron', accent: '#ffcf7d', second: '#ff8b78', shade: [38, 8, 9] },
  loki: { label: 'Mischief', accent: '#a5e6b0', second: '#f0cf7a', shade: [7, 24, 15] },
  panther: { label: 'Vibranium', accent: '#d0b8ff', second: '#9fd8ff', shade: [15, 10, 28] },
  doom: { label: 'Doom', accent: '#f2d48a', second: '#e8e6df', shade: [22, 21, 20] },
  tva: { label: 'TVA', accent: '#ffb877', second: '#ffe0b0', shade: [32, 17, 7] },
};
export const SUIT_CHOICES = [
  { value: 'picture', label: 'Picture' }, // like every other mode: the colours of the photo
  ...Object.entries(SUITS).map(([value, { label }]) => ({ value, label })),
];

export const suitOf = (mode) => mode.suit || 'picture';
export const isMarvel = (mode) => mode.id === MARVEL;
export const suitColours = (mode) => (isMarvel(mode) ? SUITS[suitOf(mode)] || null : null);

export const marvelMode = (pictures) => ({
  id: MARVEL,
  name: 'Marvel',
  apps: [],
  widgets: [],
  wallpaper: pictures[0] || 'builtin',
  wallTurn: 'unlock',
});

/* ---------- the ring of sparks ---------- */

const OPENS = 1050;
const SPARKS = 190;
const still = matchMedia('(prefers-reduced-motion: reduce)');

function newSpark(centre, radius, spin) {
  const angle = Math.random() * Math.PI * 2;
  const speed = 90 + Math.random() * 260;
  return {
    x: centre.x + Math.cos(angle) * radius,
    y: centre.y + Math.sin(angle) * radius,
    // Thrown off sideways, the way the ring turns, and a little outwards.
    right: (-Math.sin(angle) * spin + Math.cos(angle) * 0.35) * speed,
    down: (Math.cos(angle) * spin + Math.sin(angle) * 0.35) * speed,
    age: 0,
    life: 0.2 + Math.random() * 0.4,
  };
}

function drawRing(g, centre, radius, strength) {
  for (const [wide, alpha, colour] of [
    [16, 0.16, '#ff6a1f'],
    [6, 0.45, '#ff9a3d'],
    [2, 0.95, '#ffe0a8'],
  ]) {
    g.globalAlpha = alpha * strength;
    g.strokeStyle = colour;
    g.lineWidth = wide;
    g.beginPath();
    g.arc(centre.x, centre.y, radius, 0, Math.PI * 2);
    g.stroke();
  }
}

// `old`: a canvas with the picture that is going away. A growing hole in it shows the new one underneath.
export function openRing(old) {
  if (still.matches) return Promise.resolve();
  const canvas = document.createElement('canvas');
  canvas.className = 'ring-sparks';
  canvas.width = innerWidth;
  canvas.height = innerHeight;
  old.after(canvas);
  const g = canvas.getContext('2d');
  const hole = old.getContext('2d');
  hole.globalCompositeOperation = 'destination-out';
  const centre = { x: canvas.width / 2, y: canvas.height * 0.46 };
  const furthest = Math.hypot(centre.x, canvas.height - centre.y) + 30;
  const bigger = old.width / canvas.width;
  const sparks = [];
  let began = 0;
  let last = 0;
  const opened = new Promise((done) => {
    const frame = (now) => {
      began ||= last = now; // a frame's own time can be a little before the call that asked for it
      const part = Math.min(1, (now - began) / OPENS);
      const seconds = Math.min(0.06, (now - last) / 1000);
      last = now;
      // It holds as a small ring for a moment, and then opens.
      const radius =
        part < 0.35 ? 70 * Math.sin((part / 0.35) * (Math.PI / 2)) : 70 + furthest * ((part - 0.35) / 0.65) ** 2.2;
      hole.beginPath();
      hole.arc(centre.x * bigger, centre.y * bigger, radius * bigger, 0, Math.PI * 2);
      hole.fill();
      g.clearRect(0, 0, canvas.width, canvas.height);
      drawRing(g, centre, radius, 1);
      while (sparks.length < SPARKS && part < 0.92) sparks.push(newSpark(centre, radius, 1));
      g.lineWidth = 1.6;
      for (let i = sparks.length - 1; i >= 0; i--) {
        const spark = sparks[i];
        spark.age += seconds;
        if (spark.age > spark.life) {
          sparks.splice(i, 1);
          continue;
        }
        spark.down += 420 * seconds;
        spark.x += spark.right * seconds;
        spark.y += spark.down * seconds;
        g.globalAlpha = 1 - spark.age / spark.life;
        g.strokeStyle = spark.age < 0.12 ? '#fff0cf' : '#ff9b42';
        g.beginPath();
        g.moveTo(spark.x, spark.y);
        g.lineTo(spark.x - spark.right * 0.035, spark.y - spark.down * 0.035);
        g.stroke();
      }
      if (part < 1) {
        requestAnimationFrame(frame);
        return;
      }
      done();
    };
    requestAnimationFrame(frame);
  });
  // The desktop waits for this, so it ends even if Windows stops giving frames.
  const enough = new Promise((done) => setTimeout(done, OPENS * 2));
  return Promise.race([opened, enough]).then(() => canvas.remove());
}
