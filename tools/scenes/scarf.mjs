// A knitted scarf in green and gold, the colours of Newton Heath, the club that became Manchester United.
import { H, W, glow, random } from './brush.mjs';

const GREEN = [22, 92, 58];
const GOLD = [236, 178, 52];
const WIDE = 15; // one stitch
const TALL = 12;

function shade([r, g, b], light) {
  return `rgb(${r * light}, ${g * light}, ${b * light})`;
}

export default function scarf(back) {
  back.fillStyle = '#06170f';
  back.fillRect(0, 0, W, H);
  back.save();
  back.translate(W / 2, H / 2);
  back.rotate(-0.13);
  back.translate(-1120, -760);
  const next = random(18);
  back.lineCap = 'round';
  back.lineWidth = 8.4;
  for (let row = 0; row < 130; row++) {
    for (let column = 0; column < 150; column++) {
      // The cloth hangs in soft folds, which move the bars and the light with them.
      const fold = Math.sin(column * 0.075 + Math.sin(row * 0.028) * 1.5);
      const bar = Math.floor((row + fold * 2.6 + 6) / 22);
      const gold = bar % 2 === 1;
      const thin = !gold && Math.abs(((row + fold * 2.6 + 6) % 22) - 11) < 1.2;
      const slope = Math.cos(column * 0.075 + Math.sin(row * 0.028) * 1.5);
      const light = 0.62 + slope * 0.3 + (next() - 0.5) * 0.1;
      const colour = gold || thin ? GOLD : GREEN;
      const x = column * WIDE;
      const y = row * TALL + fold * 24;
      [-1, 1].forEach((side) => {
        back.strokeStyle = shade(colour, light * (side < 0 ? 0.86 : 1.04));
        back.beginPath();
        back.moveTo(x + side * 6.4, y - 6);
        back.lineTo(x + side * 1.4, y + 6);
        back.stroke();
      });
    }
  }
  back.restore();
  // Darker towards the edges and behind the clock, so white figures stand out.
  glow(back, 960, 400, 900, 'rgba(2, 16, 10, 0.55)', 'source-over');
  const edge = back.createRadialGradient(960, 500, 420, 960, 540, 1240);
  edge.addColorStop(0, 'transparent');
  edge.addColorStop(1, 'rgba(1, 10, 6, 0.86)');
  back.fillStyle = edge;
  back.fillRect(0, 0, W, H);
}
