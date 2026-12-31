// Howrah Bridge over the Hooghly at sunset, with country boats on the water.
import { H, W, clouds, glow, grain, random, sky } from './brush.mjs';

const DECK = 812;
const TOWERS = [560, 1360];

// The bridge's upper line: up to each tower, and a shallow dip between them.
function upperLine(x) {
  const [left, right] = TOWERS;
  if (x < left) return DECK - 12 - 330 * Math.max(0, 1 - (left - x) / 420) ** 1.25;
  if (x > right) return DECK - 12 - 330 * Math.max(0, 1 - (x - right) / 420) ** 1.25;
  const share = Math.abs(x - 960) / 400;
  return DECK - 96 - 246 * share ** 1.7;
}

function span(brush, dy, colour, width) {
  brush.strokeStyle = colour;
  brush.lineCap = 'round';
  const stops = [];
  for (let x = 140; x <= 1780; x += 40) stops.push(x);
  brush.lineWidth = width * 2.2;
  brush.beginPath();
  stops.forEach((x, i) => brush[i ? 'lineTo' : 'moveTo'](x + dy, upperLine(x) - dy * 0.4));
  brush.stroke();
  brush.lineWidth = width;
  brush.beginPath();
  stops.forEach((x, i) => {
    const top = upperLine(x) - dy * 0.4;
    brush.moveTo(x + dy, top);
    brush.lineTo(x + dy, DECK);
    const next = stops[i + 1];
    if (!next || DECK - top < 30) return;
    // Two rows of crossed girders, as on the real bridge.
    const middle = (top + DECK) / 2;
    const nextTop = upperLine(next) - dy * 0.4;
    const nextMiddle = (nextTop + DECK) / 2;
    const falls = i % 2 === 0;
    brush.moveTo(x + dy, falls ? top : middle);
    brush.lineTo(next + dy, falls ? nextMiddle : nextTop);
    brush.moveTo(x + dy, falls ? DECK : middle);
    brush.lineTo(next + dy, falls ? nextMiddle : DECK);
  });
  brush.stroke();
}

function boat(brush, x, y, size, colour) {
  brush.save();
  brush.translate(x, y);
  brush.scale(size, Math.abs(size));
  brush.fillStyle = colour;
  brush.beginPath();
  brush.moveTo(-110, -22);
  brush.quadraticCurveTo(-60, 14, 10, 14);
  brush.quadraticCurveTo(80, 14, 124, -34);
  brush.quadraticCurveTo(70, -4, 0, -4);
  brush.quadraticCurveTo(-60, -4, -110, -22);
  brush.fill();
  brush.beginPath();
  brush.moveTo(-46, -4);
  brush.quadraticCurveTo(-36, -46, 2, -46);
  brush.quadraticCurveTo(40, -46, 46, -4);
  brush.fill();
  // The boatman, standing at the back with a long oar.
  brush.fillRect(72, -66, 9, 48);
  brush.beginPath();
  brush.arc(77, -74, 8, 0, 7);
  brush.fill();
  brush.lineWidth = 4;
  brush.strokeStyle = colour;
  brush.beginPath();
  brush.moveTo(66, -58);
  brush.lineTo(136, 26);
  brush.stroke();
  brush.restore();
}

function water(brush) {
  const river = brush.createLinearGradient(0, 850, 0, H);
  river.addColorStop(0, '#e98a4a');
  river.addColorStop(0.35, '#8f3f45');
  river.addColorStop(1, '#22132c');
  brush.fillStyle = river;
  brush.fillRect(0, 850, W, 230);
  const next = random(52);
  for (let i = 0; i < 900; i++) {
    const depth = next() ** 1.4;
    const y = 852 + depth * 228;
    const x = next() * W;
    const near = Math.max(0, 1 - Math.abs(x - 960) / (150 + depth * 420));
    brush.fillStyle = next() < 0.25 + near * 0.6 ? '#ffd58c' : '#3a1b36';
    brush.globalAlpha = 0.1 + near * 0.5 + next() * 0.12;
    brush.fillRect(x, y, 14 + depth * 70 * next(), 1.4 + depth * 3);
  }
  brush.globalAlpha = 1;
}

export default function howrah(back, front) {
  sky(back, [
    [0, '#2b1c4d'],
    [0.34, '#8c3560'],
    [0.6, '#f0774b'],
    [0.76, '#ffc870'],
    [1, '#7a3a3c'],
  ]);
  glow(back, 960, 690, 760, 'rgba(255, 220, 140, 0.6)');
  back.fillStyle = '#fff0c0';
  back.beginPath();
  back.arc(960, 690, 104, 0, 7);
  back.fill();
  const streaks = ['rgba(255,150,110,.2)', 'rgba(80,30,80,.3)', 'rgba(255,210,150,.16)'];
  clouds(back, 29, 80, { x: -100, y: 60, w: 2100, h: 500 }, streaks, 340, 0.16);
  back.strokeStyle = 'rgba(50, 20, 45, 0.8)';
  back.lineWidth = 3;
  const next = random(83);
  for (let i = 0; i < 17; i++) {
    const [x, y, wing] = [1180 + next() * 520, 170 + next() * 220, 9 + next() * 9];
    back.beginPath();
    back.moveTo(x - wing, y - wing * 0.4);
    back.quadraticCurveTo(x - wing * 0.4, y - wing * 0.7, x, y);
    back.quadraticCurveTo(x + wing * 0.4, y - wing * 0.7, x + wing, y - wing * 0.4);
    back.stroke();
  }
  grain(back, 21, 0.045);

  // The far bank: ghats, temples and low houses.
  const bank = random(38);
  for (let x = -10; x < W;) {
    const width = 26 + bank() * 60;
    const height = 18 + bank() * 46;
    front.fillStyle = '#6d2f42';
    front.fillRect(x, 852 - height, width + 1, height);
    if (bank() > 0.86) {
      front.beginPath();
      front.moveTo(x, 852 - height);
      front.quadraticCurveTo(x + width * 0.5, 852 - height - 66, x + width, 852 - height);
      front.fill();
    }
    x += width;
  }
  water(front);
  span(front, 14, '#5a2540', 3);
  span(front, 0, '#2a1029', 4);
  front.fillStyle = '#220c22';
  front.fillRect(0, DECK, W, 15);
  TOWERS.forEach((x) => {
    front.fillRect(x - 13, DECK - 352, 26, 366);
    front.fillRect(x - 34, DECK + 14, 82, 50);
  });
  for (let x = 20; x < W; x += 54) {
    front.fillStyle = '#ffe3a0';
    front.fillRect(x, DECK - 13, 4, 4);
    glow(front, x + 2, DECK - 11, 17, 'rgba(255, 214, 130, 0.55)', 'source-over');
  }
  boat(front, 1390, 930, 0.72, '#2c1230');
  boat(front, 1690, 902, -0.44, '#4a1f3a');
  boat(front, 470, 968, 1.12, '#170a1c');
}
