// What the wallpapers are painted with. Everything is drawn from fixed seeds, so a picture always comes out the same.
export const W = 1920;
export const H = 1080;

export function random(seed) {
  let state = seed;
  return () => {
    state = (state * 16807) % 2147483647;
    return state / 2147483647;
  };
}

export function sky(brush, stops) {
  const fill = brush.createLinearGradient(0, 0, 0, H);
  stops.forEach(([at, colour]) => fill.addColorStop(at, colour));
  brush.fillStyle = fill;
  brush.fillRect(0, 0, W, H);
}

export function glow(brush, x, y, radius, colour, mode = 'screen') {
  const fill = brush.createRadialGradient(x, y, 0, x, y, radius);
  fill.addColorStop(0, colour);
  fill.addColorStop(1, 'transparent');
  brush.save();
  brush.globalCompositeOperation = mode;
  brush.fillStyle = fill;
  brush.fillRect(x - radius, y - radius, radius * 2, radius * 2);
  brush.restore();
}

export function ridge(brush, seed, base, height, colour, step = 24) {
  const next = random(seed);
  const waves = [1, 2, 4, 8, 16].map((times) => ({ times, shift: next() * 7, size: height / times ** 0.9 }));
  brush.beginPath();
  brush.moveTo(0, H);
  for (let x = 0; x <= W + step; x += step) {
    const lift = waves.reduce((sum, wave) => sum + Math.sin((x / W) * 3.1 * wave.times + wave.shift) * wave.size, 0);
    brush.lineTo(x, base - lift * 0.5 - next() * height * 0.05);
  }
  brush.lineTo(W, H);
  brush.fillStyle = colour;
  brush.fill();
}

export function clouds(brush, seed, count, area, colours, size, squash = 0.5) {
  const next = random(seed);
  for (let i = 0; i < count; i++) {
    const x = area.x + next() * area.w;
    const y = area.y + next() * area.h;
    const radius = size * (0.4 + next());
    brush.save();
    brush.translate(x, y);
    brush.scale(1, squash);
    const fill = brush.createRadialGradient(0, 0, 0, 0, 0, radius);
    fill.addColorStop(0, colours[Math.floor(next() * colours.length)]);
    fill.addColorStop(1, 'transparent');
    brush.fillStyle = fill;
    brush.fillRect(-radius, -radius, radius * 2, radius * 2);
    brush.restore();
  }
}

export function grain(brush, seed, strength) {
  const next = random(seed);
  brush.save();
  brush.globalAlpha = strength;
  for (let i = 0; i < 26000; i++) {
    brush.fillStyle = next() > 0.5 ? '#fff' : '#000';
    brush.fillRect(next() * W, next() * H, 1.6, 1.6);
  }
  brush.restore();
}
