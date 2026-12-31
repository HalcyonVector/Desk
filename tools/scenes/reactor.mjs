// A glowing reactor core in a dark red and gold shell.
import { H, W, glow, grain, random, sky } from './brush.mjs';

const X = 960;
const Y = 470;

function ring(brush, radius, width, colour, blur = 0) {
  brush.save();
  brush.strokeStyle = colour;
  brush.lineWidth = width;
  brush.shadowColor = '#7fe6ff';
  brush.shadowBlur = blur;
  brush.beginPath();
  brush.arc(X, Y, radius, 0, Math.PI * 2);
  brush.stroke();
  brush.restore();
}

function each(count, work) {
  for (let i = 0; i < count; i++) work((i / count) * Math.PI * 2, i);
}

function turned(brush, angle, work) {
  brush.save();
  brush.translate(X, Y);
  brush.rotate(angle);
  work();
  brush.restore();
}

// Plates of the shell, each cut by a gold seam.
function shell(brush) {
  each(12, (angle, i) =>
    turned(brush, angle, () => {
      const metal = brush.createLinearGradient(0, -470, 0, -1500);
      metal.addColorStop(0, i % 2 ? '#5d1016' : '#741820');
      metal.addColorStop(0.35, '#2b070b');
      metal.addColorStop(1, '#0c0304');
      brush.fillStyle = metal;
      brush.beginPath();
      brush.moveTo(-122, -468);
      brush.lineTo(122, -468);
      brush.lineTo(400, -1500);
      brush.lineTo(-400, -1500);
      brush.fill();
      brush.strokeStyle = 'rgba(232, 178, 92, 0.55)';
      brush.lineWidth = 3;
      brush.stroke();
      brush.fillStyle = 'rgba(255, 214, 150, 0.6)';
      brush.beginPath();
      brush.arc(0, -545, 7, 0, 7);
      brush.fill();
    }),
  );
}

export default function reactor(back) {
  sky(back, [
    [0, '#140507'],
    [1, '#050203'],
  ]);
  shell(back);
  const bowl = back.createRadialGradient(X, Y, 60, X, Y, 470);
  bowl.addColorStop(0, '#0d4a63');
  bowl.addColorStop(0.45, '#0a2230');
  bowl.addColorStop(1, '#05090d');
  back.fillStyle = bowl;
  back.beginPath();
  back.arc(X, Y, 466, 0, 7);
  back.fill();
  ring(back, 466, 16, '#c48a3c');
  ring(back, 452, 4, '#3a2411');
  // Ten coils around the core, each wound with copper.
  each(10, (angle) =>
    turned(back, angle, () => {
      back.shadowColor = '#7fe6ff';
      back.shadowBlur = 40;
      back.fillStyle = 'rgba(150, 236, 255, 0.85)';
      back.beginPath();
      back.moveTo(-74, -424);
      back.lineTo(74, -424);
      back.lineTo(56, -318);
      back.lineTo(-56, -318);
      back.fill();
      back.shadowBlur = 0;
      for (let turn = -4; turn <= 4; turn++) {
        const copper = back.createLinearGradient(0, -430, 0, -312);
        copper.addColorStop(0, '#8a4a22');
        copper.addColorStop(0.5, '#2a130a');
        copper.addColorStop(1, '#a86431');
        back.fillStyle = copper;
        back.fillRect(turn * 14 - 4, -430, 8, 120);
      }
    }),
  );
  ring(back, 296, 7, '#dff9ff', 46);
  ring(back, 262, 2, 'rgba(150, 236, 255, 0.6)', 10);
  each(72, (angle, i) =>
    turned(back, angle, () => {
      back.fillStyle = i % 6 ? 'rgba(150, 236, 255, 0.45)' : '#eafcff';
      back.fillRect(-1.5, -252, 3, i % 6 ? 12 : 24);
    }),
  );
  // Dim in the middle, because the clock stands there.
  glow(back, X, Y, 620, 'rgba(90, 214, 255, 0.34)');
  glow(back, X, Y, 230, 'rgba(6, 30, 42, 0.7)', 'source-over');
  const next = random(12);
  for (let i = 0; i < 150; i++) {
    const [angle, far] = [next() * 7, 300 + next() * 700];
    glow(back, X + Math.cos(angle) * far, Y + Math.sin(angle) * far, 3 + next() * 7, 'rgba(255, 190, 120, 0.7)');
  }
  const low = back.createLinearGradient(0, 760, 0, H);
  low.addColorStop(0, 'transparent');
  low.addColorStop(1, 'rgba(4, 1, 2, 0.85)');
  back.fillStyle = low;
  back.fillRect(0, 760, W, 320);
  grain(back, 15, 0.05);
}
