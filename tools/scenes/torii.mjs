// A red gate standing in a still lake, with petals on the wind.
import { H, W, clouds, glow, grain, random, ridge, sky } from './brush.mjs';

const WATER = 842;

function gate(brush, x, base, size, ink, light) {
  const paint = brush.createLinearGradient(0, base - 430 * size, 0, base);
  paint.addColorStop(0, light);
  paint.addColorStop(1, ink);
  brush.save();
  brush.translate(x, base);
  brush.scale(size, size);
  brush.fillStyle = paint;
  [-1, 1].forEach((side) => {
    brush.beginPath();
    brush.moveTo(side * 196, 0);
    brush.lineTo(side * 240, 0);
    brush.lineTo(side * 214, -372);
    brush.lineTo(side * 178, -372);
    brush.fill();
    brush.fillRect(side * 218 - 32, -26, 64, 26);
  });
  brush.fillRect(-268, -296, 536, 30);
  brush.fillRect(-19, -372, 38, 80);
  brush.beginPath();
  brush.moveTo(-318, -420);
  brush.quadraticCurveTo(0, -384, 318, -420);
  brush.lineTo(304, -374);
  brush.quadraticCurveTo(0, -346, -304, -374);
  brush.fill();
  brush.fillStyle = '#2a1424';
  brush.beginPath();
  brush.moveTo(-338, -444);
  brush.quadraticCurveTo(0, -402, 338, -444);
  brush.lineTo(320, -416);
  brush.quadraticCurveTo(0, -380, -320, -416);
  brush.fill();
  brush.restore();
}

function branch(brush) {
  brush.strokeStyle = '#2b1524';
  brush.lineCap = 'round';
  const next = random(48);
  const tips = [];
  const grow = (x, y, angle, length, width) => {
    const [toX, toY] = [x + Math.cos(angle) * length, y + Math.sin(angle) * length];
    brush.lineWidth = width;
    brush.beginPath();
    brush.moveTo(x, y);
    brush.quadraticCurveTo((x + toX) / 2, (y + toY) / 2 - length * 0.1, toX, toY);
    brush.stroke();
    if (width < 5) tips.push([toX, toY]);
    if (width < 2.4) return;
    grow(toX, toY, angle * 0.7 - 0.12 - next() * 0.4, length * (0.6 + next() * 0.2), width * 0.66);
    grow(toX, toY, angle * 0.7 + 0.12 + next() * 0.4, length * (0.56 + next() * 0.2), width * 0.6);
  };
  grow(-30, 250, 0.12, 180, 26);
  grow(-30, 60, 0.32, 130, 16);
  tips.forEach(([x, y]) => {
    for (let i = 0; i < 15; i++) {
      const [angle, far] = [next() * 7, next() ** 0.6 * 30];
      brush.fillStyle = ['#ffd3dd', '#ffb3c6', '#ff94b0', '#fff0f2'][Math.floor(next() * 4)];
      brush.beginPath();
      brush.arc(x + Math.cos(angle) * far, y + Math.sin(angle) * far, 3 + next() * 5, 0, 7);
      brush.fill();
    }
  });
}

export default function torii(back, front) {
  sky(back, [
    [0, '#3b3f78'],
    [0.36, '#a8628f'],
    [0.62, '#f59c8f'],
    [0.78, '#ffd9b0'],
    [1, '#ffd9b0'],
  ]);
  glow(back, 960, 560, 640, 'rgba(255, 236, 200, 0.5)');
  back.fillStyle = '#fff1d8';
  back.beginPath();
  back.arc(960, 560, 210, 0, 7);
  back.fill();
  const drift = ['rgba(255,220,210,.22)', 'rgba(110,70,130,.2)'];
  clouds(back, 57, 60, { x: -100, y: 120, w: 2100, h: 420 }, drift, 340, 0.15);
  ridge(back, 63, 760, 190, '#b87a98');
  ridge(back, 12, 800, 130, '#8d5c86');
  clouds(back, 58, 40, { x: -100, y: 730, w: 2100, h: 90 }, ['rgba(255,214,200,.3)'], 340, 0.2);
  grain(back, 31, 0.035);

  ridge(front, 77, 838, 60, '#5b3d66');
  const lake = front.createLinearGradient(0, WATER, 0, H);
  lake.addColorStop(0, '#f2b1a0');
  lake.addColorStop(0.4, '#a6688c');
  lake.addColorStop(1, '#35294f');
  front.fillStyle = lake;
  front.fillRect(0, WATER, W, H - WATER);
  front.save();
  front.beginPath();
  front.rect(0, WATER + 54, W, H);
  front.clip();
  front.globalAlpha = 0.42;
  front.translate(0, (WATER + 54) * 2);
  front.scale(1, -1);
  gate(front, 960, WATER + 54, 0.92, '#a3263a', '#e2473f');
  front.restore();
  const next = random(66);
  for (let i = 0; i < 420; i++) {
    const depth = next();
    front.globalAlpha = 0.08 + next() * 0.24;
    front.fillStyle = next() > 0.4 ? '#ffe2cf' : '#563a63';
    front.fillRect(next() * W, WATER + 4 + depth * 234, 20 + next() * 110 * (0.3 + depth), 1.4 + depth * 2);
  }
  front.globalAlpha = 1;
  gate(front, 960, WATER + 54, 0.92, '#a3263a', '#ee5648');
  branch(front);
  for (let i = 0; i < 70; i++) {
    front.save();
    front.translate(next() * W, 120 + next() * 900);
    front.rotate(next() * 7);
    front.globalAlpha = 0.5 + next() * 0.5;
    front.fillStyle = next() > 0.5 ? '#ffd3dd' : '#ff9db8';
    front.beginPath();
    front.ellipse(0, 0, 5 + next() * 6, 3 + next() * 2, 0, 0, 7);
    front.fill();
    front.restore();
  }
}
