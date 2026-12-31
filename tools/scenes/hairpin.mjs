// A mountain pass before sunrise, drawn by the lights of the cars that have gone up it.
import { H, W, clouds, glow, grain, random, ridge, sky } from './brush.mjs';

// The road, from the pass down to the camera. Each stop has its place and how wide the road is there.
const ROAD = [
  [1010, 640, 3],
  [1120, 664, 5],
  [900, 694, 8],
  [760, 716, 11],
  [1080, 752, 17],
  [1300, 786, 23],
  [960, 834, 34],
  [600, 884, 48],
  [900, 962, 76],
  [1500, 1110, 140],
];

// A smooth line through every stop.
function along(work) {
  for (let i = 0; i < ROAD.length - 1; i++) {
    const [a, b, c, d] = [-1, 0, 1, 2].map((by) => ROAD[Math.max(0, Math.min(ROAD.length - 1, i + by))]);
    for (let step = 0; step < 90; step++) {
      const t = step / 90;
      const [x, y, width] = [0, 1, 2].map(
        (k) =>
          0.5 *
          (2 * b[k] +
            (c[k] - a[k]) * t +
            (2 * a[k] - 5 * b[k] + 4 * c[k] - d[k]) * t * t +
            (3 * b[k] - a[k] - 3 * c[k] + d[k]) * t * t * t),
      );
      work(x, y, Math.max(1, width), i + t);
    }
  }
}

function surface(brush) {
  [
    ['#0a1418', 1.2],
    ['#22323a', 1],
  ].forEach(([colour, wide]) => {
    brush.fillStyle = colour;
    along((x, y, width) => {
      brush.beginPath();
      brush.ellipse(x, y, width * wide, width * 0.42 * wide, 0, 0, 7);
      brush.fill();
    });
  });
}

function trail(brush, side, colour, core) {
  [
    [colour, 0.34, 22],
    [core, 0.09, 0],
  ].forEach(([ink, thick, blur]) => {
    brush.save();
    brush.strokeStyle = ink;
    brush.shadowColor = colour;
    brush.shadowBlur = blur;
    brush.lineCap = 'round';
    let last = null;
    along((x, y, width) => {
      const at = [x + side * width * 0.42, y - width * 0.12];
      if (last) {
        brush.lineWidth = Math.max(0.8, width * thick * 0.5);
        brush.beginPath();
        brush.moveTo(...last);
        brush.lineTo(...at);
        brush.stroke();
      }
      last = at;
    });
    brush.restore();
  });
}

function pines(brush, seed, count, top, spread, colour) {
  const next = random(seed);
  brush.fillStyle = colour;
  const all = Array.from({ length: count }, () => ({ x: next() * W, down: next() })).sort((a, b) => a.down - b.down);
  all.forEach(({ x, down }) => {
    const y = top + down * spread;
    const tall = 20 + down ** 1.5 * 130;
    let clear = true;
    along((roadX, roadY, width) => {
      if (Math.abs(roadX - x) < width * 1.3 + tall * 0.2 && y > roadY - 4 && y - tall < roadY + width * 0.4)
        clear = false;
    });
    if (!clear) return;
    for (let layer = 0; layer < 4; layer++) {
      const from = y - (tall * layer) / 5;
      const half = tall * 0.24 * (1 - layer * 0.2);
      brush.beginPath();
      brush.moveTo(x - half, from);
      brush.lineTo(x, from - tall * 0.42);
      brush.lineTo(x + half, from);
      brush.fill();
    }
  });
}

export default function hairpin(back, front) {
  sky(back, [
    [0, '#0b1d36'],
    [0.32, '#2a5a75'],
    [0.54, '#e39a7a'],
    [0.62, '#ffd3a0'],
    [1, '#2b4a55'],
  ]);
  glow(back, 1240, 610, 700, 'rgba(255, 210, 150, 0.55)');
  const next = random(9);
  back.fillStyle = '#fff';
  for (let i = 0; i < 170; i++) {
    back.globalAlpha = next() * 0.65;
    back.fillRect(next() * W, next() ** 1.6 * 330, 2, 2);
  }
  back.globalAlpha = 1;
  const veil = ['rgba(255,190,150,.16)', 'rgba(20,50,76,.26)'];
  clouds(back, 14, 60, { x: -100, y: 200, w: 2100, h: 300 }, veil, 330, 0.17);
  ridge(back, 91, 620, 260, '#54788a', 14);
  ridge(back, 35, 650, 170, '#33596b', 14);
  grain(back, 17, 0.04);

  ridge(front, 54, 676, 120, '#1f404e', 16);
  clouds(front, 61, 34, { x: -100, y: 660, w: 2100, h: 90 }, ['rgba(255,206,170,.16)'], 330, 0.2);
  const slope = front.createLinearGradient(0, 690, 0, H);
  slope.addColorStop(0, '#1d3d45');
  slope.addColorStop(1, '#07131a');
  front.fillStyle = slope;
  front.beginPath();
  front.moveTo(0, 730);
  front.quadraticCurveTo(500, 690, 1000, 636);
  front.quadraticCurveTo(1400, 690, W, 712);
  front.lineTo(W, H);
  front.lineTo(0, H);
  front.fill();
  surface(front);
  trail(front, -1, '#ff3d3d', '#ffc4b0');
  trail(front, 1, '#ffe2b0', '#ffffff');
  pines(front, 26, 900, 712, 400, '#0a1c22');
}
