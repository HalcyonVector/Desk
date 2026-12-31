// A golden city at the edge of the sky, at the end of a bridge of light.
import { H, W, clouds, glow, grain, random, sky } from './brush.mjs';

const COLOURS = ['#ff5f7e', '#ff9a56', '#ffe07a', '#7ff0b0', '#62c8ff', '#a98bff'];

function spire(brush, x, base, width, height) {
  const gold = brush.createLinearGradient(x - width, 0, x + width, 0);
  gold.addColorStop(0, '#5a3413');
  gold.addColorStop(0.42, '#ffd98a');
  gold.addColorStop(0.6, '#d9933a');
  gold.addColorStop(1, '#3b200d');
  brush.fillStyle = gold;
  brush.beginPath();
  brush.moveTo(x - width, base);
  brush.quadraticCurveTo(x - width * 0.62, base - height * 0.55, x - width * 0.16, base - height * 0.8);
  brush.lineTo(x, base - height);
  brush.lineTo(x + width * 0.16, base - height * 0.8);
  brush.quadraticCurveTo(x + width * 0.62, base - height * 0.55, x + width, base);
  brush.fill();
}

// Tall pipes that grow towards the middle, like an organ.
function palace(brush, x, base) {
  for (let i = 9; i >= 0; i--) {
    [-1, 1].forEach((side) => spire(brush, x + side * i * 27, base, 19, 330 - i ** 1.25 * 17));
  }
  spire(brush, x, base, 30, 420);
}

function stars(brush, seed, count) {
  const next = random(seed);
  for (let i = 0; i < count; i++) {
    const [x, y, size] = [next() * W, next() * H * 0.8, 0.8 + next() ** 4 * 3];
    brush.globalAlpha = 0.3 + next() * 0.7;
    brush.fillStyle = ['#ffffff', '#cfe0ff', '#ffe3c2'][Math.floor(next() * 3)];
    brush.beginPath();
    brush.arc(x, y, size, 0, 7);
    brush.fill();
  }
  brush.globalAlpha = 1;
}

function bridge(brush) {
  const far = { x: 960, y: 798, half: 16 };
  const near = { x: 960, y: H + 10, half: 440 };
  COLOURS.forEach((colour, i) => {
    const [left, right] = [i / 6, (i + 1) / 6].map((share) => share * 2 - 1);
    const light = brush.createLinearGradient(0, far.y, 0, near.y);
    light.addColorStop(0, '#fff6df');
    light.addColorStop(0.3, colour);
    light.addColorStop(1, `${colour}dd`);
    brush.fillStyle = light;
    brush.beginPath();
    brush.moveTo(far.x + left * far.half, far.y);
    brush.lineTo(far.x + right * far.half + 1, far.y);
    brush.lineTo(near.x + right * near.half + 1, near.y);
    brush.lineTo(near.x + left * near.half, near.y);
    brush.fill();
  });
  // Facets, closer together the farther away they are.
  brush.strokeStyle = 'rgba(255, 255, 255, 0.4)';
  for (let i = 1; i < 22; i++) {
    const share = (i / 22) ** 2.4;
    const y = far.y + (near.y - far.y) * share;
    const half = far.half + (near.half - far.half) * share;
    brush.lineWidth = 0.6 + share * 2.4;
    brush.beginPath();
    brush.moveTo(far.x - half, y);
    for (let step = 1; step <= 6; step++) {
      brush.lineTo(far.x - half + (step / 6) * half * 2, y + (step % 2 ? 1 : -1) * 13 * share);
    }
    brush.stroke();
  }
}

export default function rainbow(back, front) {
  sky(back, [
    [0, '#070716'],
    [0.5, '#1c1747'],
    [0.78, '#5a3478'],
    [1, '#120c2a'],
  ]);
  const cloth = ['rgba(120,86,220,.17)', 'rgba(230,110,190,.12)', 'rgba(60,150,230,.14)', 'rgba(8,8,30,.3)'];
  clouds(back, 71, 110, { x: -100, y: -40, w: 2100, h: 760 }, cloth, 330, 0.7);
  stars(back, 27, 620);
  glow(back, 960, 700, 780, 'rgba(255, 206, 130, 0.5)');
  back.fillStyle = '#c9b8f5';
  back.beginPath();
  back.arc(430, 300, 118, 0, 7);
  back.fill();
  glow(back, 480, 340, 190, 'rgba(16, 10, 46, 0.92)', 'source-over');
  grain(back, 8, 0.045);

  const cliff = front.createLinearGradient(0, 760, 0, H);
  cliff.addColorStop(0, '#4b2f5e');
  cliff.addColorStop(1, '#0d0820');
  palace(front, 960, 800);
  front.fillStyle = cliff;
  front.beginPath();
  front.moveTo(560, 806);
  front.quadraticCurveTo(960, 772, 1360, 806);
  front.quadraticCurveTo(1240, 900, 1110, 926);
  front.quadraticCurveTo(960, 1010, 810, 926);
  front.quadraticCurveTo(680, 900, 560, 806);
  front.fill();
  // Water runs off the edge of the land.
  const next = random(64);
  for (let i = 0; i < 90; i++) {
    const x = 590 + next() * 740;
    if (Math.abs(x - 960) < 60) continue;
    const top = 806 + next() * 10;
    const fall = front.createLinearGradient(0, top, 0, top + 230);
    fall.addColorStop(0, 'rgba(214, 226, 255, 0.5)');
    fall.addColorStop(1, 'transparent');
    front.fillStyle = fall;
    front.fillRect(x, top, 2 + next() * 6, 230);
  }
  const mist = ['rgba(150,120,220,.22)', 'rgba(20,14,48,.5)'];
  clouds(front, 90, 60, { x: -100, y: 930, w: 2100, h: 220 }, mist, 300, 0.4);
  // The bridge lights up the mist on both sides of it.
  glow(front, 960, 1080, 620, 'rgba(180, 150, 255, 0.4)', 'source-over');
  bridge(front);
  glow(front, 960, 800, 240, 'rgba(255, 226, 160, 0.5)', 'source-over');
}
