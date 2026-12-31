// A city at night from a rooftop, with a web strung across the corner.
import { H, W, clouds, glow, grain, random, sky } from './brush.mjs';

function towers(brush, seed, base, tallest, colour, lit) {
  const next = random(seed);
  for (let x = -40; x < W + 40;) {
    const width = 60 + next() * 110;
    const height = tallest * (0.35 + next() * 0.65);
    const top = base - height;
    brush.fillStyle = colour;
    brush.fillRect(x, top, width, height + 600);
    if (next() > 0.55) brush.fillRect(x + width * 0.25, top - 26, width * 0.5, 30);
    if (next() > 0.7) brush.fillRect(x + width * 0.48, top - 110, 4, 112);
    for (let y = top + 16; y < H; y += 19) {
      for (let across = x + 10; across < x + width - 12; across += 15) {
        if (next() > lit) continue;
        brush.fillStyle = ['#ffd9a0', '#ffc27a', '#bcd9ff'][Math.floor(next() * 3)];
        brush.globalAlpha = 0.25 + next() * 0.65;
        brush.fillRect(across, y, 6, 9);
      }
    }
    brush.globalAlpha = 1;
    x += width + next() * 14;
  }
}

// Threads run out from one point, and shorter ones sag between them.
function web(brush, x, y, from, to, reach) {
  const threads = 9;
  const ends = Array.from({ length: threads }, (_, i) => {
    const angle = from + ((to - from) * i) / (threads - 1);
    return { angle, length: reach * (0.82 + 0.18 * Math.sin(i * 2.3)) };
  });
  brush.save();
  brush.strokeStyle = 'rgba(232, 240, 255, 0.62)';
  brush.shadowColor = 'rgba(190, 215, 255, 0.7)';
  brush.shadowBlur = 8;
  brush.lineWidth = 1.8;
  ends.forEach(({ angle, length }) => {
    brush.beginPath();
    brush.moveTo(x, y);
    brush.lineTo(x + Math.cos(angle) * length, y + Math.sin(angle) * length);
    brush.stroke();
  });
  brush.lineWidth = 1.3;
  for (let ring = 1; ring < 10; ring++) {
    const share = (ring / 10) ** 1.18;
    brush.beginPath();
    ends.forEach(({ angle, length }, i) => {
      const at = [x + Math.cos(angle) * length * share, y + Math.sin(angle) * length * share];
      if (!i) return brush.moveTo(...at);
      const before = ends[i - 1];
      const middle = (before.angle + angle) / 2;
      const sag = ((before.length + length) / 2) * share * 0.86;
      return brush.quadraticCurveTo(x + Math.cos(middle) * sag, y + Math.sin(middle) * sag, ...at);
    });
    brush.stroke();
  }
  brush.restore();
}

function waterTank(brush, x, y) {
  brush.fillStyle = '#07060f';
  [-46, -16, 14, 42].forEach((leg) => brush.fillRect(x + leg, y, 6, 190));
  brush.fillRect(x - 58, y - 4, 116, 10);
  brush.fillRect(x - 52, y - 118, 104, 116);
  brush.beginPath();
  brush.moveTo(x - 60, y - 116);
  brush.lineTo(x, y - 170);
  brush.lineTo(x + 60, y - 116);
  brush.fill();
  brush.strokeStyle = 'rgba(255, 96, 104, 0.35)';
  brush.lineWidth = 2;
  brush.strokeRect(x - 52, y - 118, 104, 116);
}

export default function rooftops(back, front) {
  sky(back, [
    [0, '#070a1f'],
    [0.42, '#1a1c4a'],
    [0.72, '#7c2a4e'],
    [1, '#2a0d22'],
  ]);
  const next = random(19);
  back.fillStyle = '#fff';
  for (let i = 0; i < 260; i++) {
    back.globalAlpha = next() * 0.7;
    back.fillRect(next() * W, next() * 480, 2, 2);
  }
  back.globalAlpha = 1;
  glow(back, 1330, 330, 620, 'rgba(255, 214, 200, 0.35)');
  back.fillStyle = '#ffeadb';
  back.beginPath();
  back.arc(1330, 330, 176, 0, 7);
  back.fill();
  [
    [1280, 280, 40],
    [1390, 350, 54],
    [1310, 410, 30],
    [1400, 250, 22],
  ].forEach(([x, y, size]) => glow(back, x, y, size * 1.5, 'rgba(196, 150, 160, 0.5)', 'source-over'));
  const drift = { x: -100, y: 420, w: 2100, h: 260 };
  clouds(back, 7, 46, drift, ['rgba(255,110,120,.13)', 'rgba(20,16,50,.4)'], 320, 0.22);
  towers(back, 41, 800, 380, '#251a45', 0.1);
  grain(back, 5, 0.045);

  towers(front, 87, 960, 330, '#120e2b', 0.2);
  glow(front, 960, 960, 900, 'rgba(255, 70, 90, 0.16)', 'source-over');
  front.fillStyle = '#07060f';
  front.fillRect(0, 990, W, 100);
  front.fillStyle = '#14101f';
  front.fillRect(0, 984, W, 10);
  waterTank(front, 300, 860);
  web(front, W + 6, -6, Math.PI * 0.5, Math.PI, 660);
}
