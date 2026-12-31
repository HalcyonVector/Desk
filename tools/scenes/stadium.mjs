// A full ground under floodlights.
import { H, W, clouds, glow, grain, random, sky } from './brush.mjs';

export default function stadium(back, front) {
  sky(back, [
    [0, '#0d0407'],
    [0.4, '#3d0a10'],
    [0.68, '#a81c1c'],
    [0.8, '#e2562f'],
    [1, '#1c0507'],
  ]);
  clouds(
    back,
    17,
    80,
    { x: -100, y: 260, w: 2100, h: 440 },
    ['rgba(255,86,52,.17)', 'rgba(30,4,8,.45)', 'rgba(210,26,30,.2)'],
    330,
    0.45,
  );
  const lamps = [
    [190, 250],
    [540, 330],
    [1380, 330],
    [1730, 250],
  ];
  lamps.forEach(([x, y], i) => {
    glow(back, x, y, 520, 'rgba(255, 226, 190, 0.34)');
    back.save();
    back.globalCompositeOperation = 'screen';
    for (let beam = -2; beam <= 2; beam++) {
      const reach = 960 + (i < 2 ? 260 : -260) + beam * 210;
      const fill = back.createLinearGradient(x, y, reach, 940);
      fill.addColorStop(0, 'rgba(255, 232, 205, 0.2)');
      fill.addColorStop(1, 'transparent');
      back.fillStyle = fill;
      back.beginPath();
      back.moveTo(x - 30, y);
      back.lineTo(x + 30, y);
      back.lineTo(reach + 130, 960);
      back.lineTo(reach - 130, 960);
      back.fill();
    }
    back.restore();
    back.fillStyle = '#14060a';
    back.fillRect(x - 7, y, 14, 600);
    back.fillRect(x - 62, y - 42, 124, 78);
    for (let row = 0; row < 3; row++) {
      for (let column = 0; column < 5; column++) {
        back.fillStyle = '#fff6e4';
        back.beginPath();
        back.arc(x - 46 + column * 23, y - 26 + row * 23, 8, 0, 7);
        back.fill();
      }
    }
  });
  grain(back, 4, 0.05);

  // The far stand, with the crowd as thousands of small lights, and flags held up in front.
  front.fillStyle = '#16060a';
  front.beginPath();
  front.moveTo(0, 640);
  front.quadraticCurveTo(960, 800, W, 640);
  front.lineTo(W, H);
  front.lineTo(0, H);
  front.fill();
  const next = random(77);
  for (let i = 0; i < 5200; i++) {
    const x = next() * W;
    const top = 662 + 150 * (1 - ((x - 960) / 960) ** 2) * 0.52;
    const y = top + next() * 170;
    front.fillStyle = ['#7c1518', '#b3221f', '#4a0d12', '#e9d9c8', '#d8452f'][Math.floor(next() ** 1.4 * 5)];
    front.globalAlpha = 0.35 + next() * 0.5;
    front.fillRect(x, y, 3.4, 4.4);
  }
  front.globalAlpha = 1;
  const pitch = front.createLinearGradient(0, 860, 0, H);
  pitch.addColorStop(0, '#2a4a26');
  pitch.addColorStop(1, '#0a130a');
  front.fillStyle = pitch;
  front.fillRect(0, 880, W, 200);
  for (let i = -9; i < 9; i += 2) {
    front.fillStyle = 'rgba(255,255,255,.045)';
    front.beginPath();
    front.moveTo(960 + i * 105, 880);
    front.lineTo(960 + (i + 1) * 105, 880);
    front.lineTo(960 + (i + 1) * 190, H);
    front.lineTo(960 + i * 190, H);
    front.fill();
  }
  front.fillStyle = 'rgba(12, 3, 5, 0.75)';
  front.fillRect(0, 862, W, 20);
  [
    [250, 700, -0.2],
    [520, 770, 0.14],
    [1330, 772, -0.1],
    [1640, 712, 0.2],
  ].forEach(([x, y, tilt], i) => {
    front.save();
    front.translate(x, y);
    front.rotate(tilt);
    front.fillStyle = '#0d0305';
    front.fillRect(-3, -150, 6, 260);
    [
      ['#c8161d', 0],
      ['#f3ece2', 26],
      ['#c8161d', 52],
    ].forEach(([colour, down]) => {
      front.fillStyle = colour;
      front.beginPath();
      front.moveTo(3, -150 + down);
      front.bezierCurveTo(50, -176 + down, 90, -118 + down, 150, -146 + down + i * 2);
      front.lineTo(150, -120 + down + i * 2);
      front.bezierCurveTo(90, -92 + down, 50, -150 + down, 3, -124 + down);
      front.fill();
    });
    front.restore();
  });
  clouds(
    front,
    41,
    34,
    { x: -100, y: 760, w: 2100, h: 190 },
    ['rgba(235,48,36,.16)', 'rgba(255,140,90,.09)'],
    300,
    0.4,
  );
}
