// A car on a neon road, driving into the sunset.
import { H, W, glow, grain, random, sky } from './brush.mjs';

function car(brush, x, y) {
  brush.save();
  brush.translate(x, y);
  glow(brush, 0, 20, 330, 'rgba(255, 40, 60, 0.3)', 'source-over');
  const body = brush.createLinearGradient(0, -110, 0, 60);
  body.addColorStop(0, '#5b2a5e');
  body.addColorStop(0.35, '#1d1230');
  body.addColorStop(1, '#07050c');
  brush.fillStyle = body;
  brush.beginPath();
  brush.moveTo(-182, 40);
  brush.bezierCurveTo(-196, -10, -190, -34, -158, -44);
  brush.bezierCurveTo(-120, -54, -104, -100, -78, -108);
  brush.bezierCurveTo(-40, -116, 40, -116, 78, -108);
  brush.bezierCurveTo(104, -100, 120, -54, 158, -44);
  brush.bezierCurveTo(190, -34, 196, -10, 182, 40);
  brush.closePath();
  brush.fill();
  const glass = brush.createLinearGradient(0, -102, 0, -50);
  glass.addColorStop(0, '#ff9a76');
  glass.addColorStop(1, '#2a1236');
  brush.fillStyle = glass;
  brush.beginPath();
  brush.moveTo(-104, -52);
  brush.quadraticCurveTo(-84, -98, -66, -101);
  brush.quadraticCurveTo(0, -107, 66, -101);
  brush.quadraticCurveTo(84, -98, 104, -52);
  brush.fill();
  brush.fillStyle = '#0a0610';
  brush.fillRect(-190, -62, 380, 7);
  brush.fillRect(-140, -58, 8, 20);
  brush.fillRect(132, -58, 8, 20);
  brush.fillStyle = '#050309';
  brush.fillRect(-176, 34, 62, 40);
  brush.fillRect(114, 34, 62, 40);
  brush.save();
  brush.shadowColor = '#ff2b46';
  brush.shadowBlur = 30;
  brush.fillStyle = '#ff4a5c';
  brush.fillRect(-166, -22, 332, 7);
  brush.fillStyle = '#ffd0d0';
  brush.fillRect(-166, -20, 74, 3);
  brush.fillRect(92, -20, 74, 3);
  brush.restore();
  brush.fillStyle = '#120a1c';
  brush.fillRect(-46, 6, 92, 22);
  brush.restore();
}

export default function road(back, front) {
  sky(back, [
    [0, '#0b0a26'],
    [0.35, '#33155a'],
    [0.56, '#b3326f'],
    [0.66, '#ff8a52'],
    [0.67, '#1a0d2c'],
    [1, '#07060f'],
  ]);
  glow(back, 960, 690, 640, 'rgba(255, 150, 90, 0.55)');
  back.save();
  back.beginPath();
  back.arc(960, 590, 190, 0, 7);
  back.clip();
  const sun = back.createLinearGradient(0, 400, 0, 780);
  sun.addColorStop(0, '#ffe08a');
  sun.addColorStop(1, '#ff4f79');
  back.fillStyle = sun;
  back.fillRect(700, 380, 520, 420);
  back.restore();
  const next = random(33);
  back.fillStyle = '#fff';
  for (let i = 0; i < 240; i++) {
    back.globalAlpha = next() * 0.7;
    back.fillRect(next() * W, next() ** 1.7 * 420, 2, 2);
  }
  back.globalAlpha = 1;
  grain(back, 6, 0.045);

  // City on both sides, the road, and the car.
  const buildings = random(91);
  for (let x = -20; x < W;) {
    const width = 42 + buildings() * 74;
    const near = Math.abs(x + width / 2 - 960) / 960;
    const height = 40 + near * 300 * (0.55 + buildings() * 0.6);
    front.fillStyle = '#150b28';
    front.fillRect(x, 724 - height, width - 4, height + 10);
    for (let wy = 734 - height; wy < 712; wy += 15) {
      for (let wx = x + 7; wx < x + width - 12; wx += 13) {
        if (buildings() < 0.64) continue;
        front.fillStyle = ['#ffcf7d', '#ff7fae', '#7fd9ff'][Math.floor(buildings() * 3)];
        front.globalAlpha = 0.35 + buildings() * 0.6;
        front.fillRect(wx, wy, 5, 7);
      }
    }
    front.globalAlpha = 1;
    x += width;
  }
  const ground = front.createLinearGradient(0, 724, 0, H);
  ground.addColorStop(0, '#2b1638');
  ground.addColorStop(1, '#08060f');
  front.fillStyle = ground;
  front.fillRect(0, 722, W, 360);
  glow(front, 960, 730, 420, 'rgba(255, 130, 100, 0.35)', 'source-over');
  front.fillStyle = '#0c0914';
  front.beginPath();
  front.moveTo(925, 724);
  front.lineTo(995, 724);
  front.lineTo(1660, H);
  front.lineTo(260, H);
  front.fill();
  [
    [-1, '#ff4f8b'],
    [1, '#49d6ff'],
  ].forEach(([side, colour]) => {
    front.save();
    front.strokeStyle = colour;
    front.shadowColor = colour;
    front.shadowBlur = 22;
    front.lineWidth = 5;
    front.beginPath();
    front.moveTo(960 + side * 37, 724);
    front.lineTo(960 + side * 730, H);
    front.stroke();
    front.restore();
  });
  for (let i = 0; i < 7; i++) {
    const near = (i / 7) ** 2.1;
    front.fillStyle = `rgba(255, 220, 180, ${0.25 + near * 0.6})`;
    front.fillRect(960 - 2 - near * 8, 730 + near * 350, 4 + near * 16, 5 + near * 56);
  }
  car(front, 960, 936);
}
