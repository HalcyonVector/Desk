// A castle under green lightning.
import { H, clouds, glow, grain, random, ridge, sky } from './brush.mjs';

function bolt(brush, next, x, y, length, width) {
  const branches = [];
  let [across, down] = [x, y];
  brush.beginPath();
  brush.moveTo(x, y);
  while (down < y + length) {
    across += (next() - 0.5) * 54;
    down += 12 + next() * 26;
    brush.lineTo(across, down);
    if (next() > 0.84 && width > 1.6) branches.push([across, down]);
  }
  brush.lineWidth = width;
  brush.stroke();
  branches.forEach(([fromX, fromY]) => bolt(brush, next, fromX, fromY, length * 0.3, width * 0.45));
}

function tower(brush, x, base, width, height, roof) {
  brush.fillRect(x - width / 2, base - height, width, height + 400);
  brush.fillRect(x - width * 0.62, base - height, width * 1.24, width * 0.22);
  for (let i = 0; i < 4; i++) {
    brush.fillRect(x - width * 0.62 + i * width * 0.36, base - height - width * 0.16, width * 0.17, width * 0.18);
  }
  if (!roof) return;
  brush.beginPath();
  brush.moveTo(x - width * 0.56, base - height);
  brush.lineTo(x, base - height - roof);
  brush.lineTo(x + width * 0.56, base - height);
  brush.fill();
  brush.fillRect(x - 1.5, base - height - roof - 26, 3, 30);
}

export default function castle(back, front) {
  sky(back, [
    [0, '#030a08'],
    [0.45, '#0c2a1f'],
    [0.75, '#2b6b48'],
    [1, '#0a1712'],
  ]);
  glow(back, 1130, 520, 760, 'rgba(120, 220, 140, 0.5)');
  glow(back, 1130, 500, 260, 'rgba(220, 255, 205, 0.55)');
  clouds(
    back,
    11,
    90,
    { x: -100, y: -60, w: 2100, h: 520 },
    ['rgba(4,14,11,.55)', 'rgba(40,96,66,.28)', 'rgba(2,8,6,.6)'],
    300,
    0.34,
  );
  const next = random(61);
  back.save();
  back.strokeStyle = '#e2ffd8';
  back.shadowColor = '#7dff9a';
  back.shadowBlur = 34;
  bolt(back, next, 640, 0, 640, 5);
  bolt(back, next, 1400, 0, 560, 4);
  back.restore();
  glow(back, 640, 300, 420, 'rgba(140, 255, 160, 0.28)');
  ridge(back, 5, 770, 210, '#123527');
  ridge(back, 9, 850, 170, '#0b2219');
  grain(back, 3, 0.05);

  ridge(front, 21, 900, 150, '#06120d');
  front.fillStyle = '#040c09';
  front.beginPath();
  front.moveTo(560, H);
  [
    [640, 930],
    [730, 800],
    [800, 770],
    [850, 690],
    [1090, 660],
    [1210, 720],
    [1290, 800],
    [1390, 880],
    [1480, H],
  ].forEach(([x, y]) => front.lineTo(x, y));
  front.fill();
  tower(front, 800, 790, 58, 130, 96);
  tower(front, 880, 710, 74, 170, 130);
  tower(front, 1168, 720, 66, 140, 110);
  tower(front, 1262, 800, 50, 110, 84);
  front.fillRect(850, 590, 330, 220);
  tower(front, 960, 660, 92, 230, 178);
  tower(front, 1072, 660, 70, 160, 0);
  const light = random(8);
  [
    [880, 590],
    [960, 470],
    [960, 530],
    [1168, 620],
    [800, 700],
    [1072, 540],
    [920, 660],
    [1010, 650],
    [1120, 670],
    [1262, 735],
  ].forEach(([x, y]) => {
    front.fillStyle = light() > 0.3 ? '#d7ff9e' : '#8be59a';
    front.fillRect(x - 4, y, 8, 20);
    glow(front, x, y + 10, 46, 'rgba(160, 255, 150, 0.4)', 'source-over');
  });
  clouds(front, 31, 40, { x: -100, y: 880, w: 2100, h: 240 }, ['rgba(70,140,98,.16)', 'rgba(5,14,10,.6)'], 320, 0.3);
}
