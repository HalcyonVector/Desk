// A local train under summer clouds.
import { H, W, glow, grain, random, ridge, sky } from './brush.mjs';

function cumulus(brush, seed, x, base, width, height) {
  const next = random(seed);
  const puffs = [];
  for (let i = 0; i < 150; i++) {
    const up = next() ** 1.25;
    const spread = (1 - up * 0.72) * width * 0.5;
    puffs.push({ x: x + (next() * 2 - 1) * spread, y: base - up * height, r: 34 + next() * 74 * (1.15 - up * 0.5) });
  }
  // A solid middle, so no sky shows through between the puffs.
  for (let i = 0; i < 90; i++) {
    const up = i / 90;
    puffs.push({
      x: x + Math.sin(i * 2.4) * width * 0.4 * (1 - up * 0.8),
      y: base - up * height * 0.85,
      r: 105 * (1.15 - up * 0.5),
      solid: true,
    });
  }
  [
    ['#8fb6de', 0, 16],
    ['#cfe2f4', -8, 4],
    ['#ffffff', -22, -14],
  ].forEach(([colour, dx, dy], layer) => {
    brush.fillStyle = colour;
    puffs.forEach((puff) => {
      brush.beginPath();
      brush.arc(puff.x + dx, puff.y + dy, puff.r * (puff.solid ? 1 : 1 - layer * 0.17), 0, 7);
      brush.fill();
    });
  });
}

export default function summer(back, front) {
  sky(back, [
    [0, '#0f57b8'],
    [0.4, '#2f8fe6'],
    [0.72, '#9fd8f7'],
    [1, '#e9f6ef'],
  ]);
  cumulus(back, 12, 1500, 860, 900, 620);
  cumulus(back, 23, 240, 880, 760, 400);
  cumulus(back, 35, 900, 890, 620, 200);
  glow(back, 520, 90, 620, 'rgba(255, 255, 255, 0.45)');
  grain(back, 9, 0.025);

  ridge(front, 14, 900, 80, '#4c93a3');
  ridge(front, 25, 945, 74, '#2c7a62');
  const grass = front.createLinearGradient(0, 930, 0, H);
  grass.addColorStop(0, '#2f8a45');
  grass.addColorStop(1, '#123f2a');
  front.fillStyle = grass;
  front.fillRect(0, 985, W, 100);
  front.fillStyle = '#21372f';
  front.fillRect(0, 966, W, 8);
  // A small local train on the line, and the poles beside it.
  for (let i = 0; i < 3; i++) {
    const x = 640 + i * 214;
    front.fillStyle = '#f4f1e6';
    front.fillRect(x, 888, 206, 70);
    front.fillStyle = '#e2583e';
    front.fillRect(x, 930, 206, 12);
    front.fillStyle = '#23495f';
    for (let w = 0; w < 5; w++) front.fillRect(x + 14 + w * 38, 900, 28, 22);
    front.fillStyle = '#1b2a2a';
    front.fillRect(x + 20, 956, 44, 12);
    front.fillRect(x + 142, 956, 44, 12);
  }
  front.strokeStyle = '#1d2f38';
  [120, 560, 1360, 1800].forEach((x) => {
    front.fillStyle = '#1d2f38';
    front.fillRect(x - 6, 560, 12, 430);
    front.fillRect(x - 66, 596, 132, 8);
    front.fillRect(x - 48, 640, 96, 8);
  });
  front.lineWidth = 2.4;
  [596, 640].forEach((y, row) => {
    [-60, 60].forEach((side) => {
      front.beginPath();
      front.moveTo(-320 + side, y);
      [120, 560, 1360, 1800, 2240].forEach((x, i, all) => {
        const from = i ? all[i - 1] : -320;
        front.quadraticCurveTo((from + x) / 2 + side, y + 62 + row * 8, x + side * 0.8, y);
      });
      front.stroke();
    });
  });
}
