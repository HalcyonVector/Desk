// Finds what shines in a picture, so that the moving wallpaper can make it twinkle in the right places.
const LOOK_WIDE = 640;

export function pixelsOf(picture) {
  const canvas = document.createElement('canvas');
  canvas.width = LOOK_WIDE;
  canvas.height = Math.round((LOOK_WIDE * picture.naturalHeight) / picture.naturalWidth);
  const g = canvas.getContext('2d', { willReadFrequently: true });
  g.drawImage(picture, 0, 0, canvas.width, canvas.height);
  return g.getImageData(0, 0, canvas.width, canvas.height);
}

function brightnessOf({ data, width, height }) {
  const bright = new Float32Array(width * height);
  for (let i = 0; i < bright.length; i++) {
    bright[i] = 0.3 * data[i * 4] + 0.59 * data[i * 4 + 1] + 0.11 * data[i * 4 + 2];
  }
  return bright;
}

const lift = (value) => Math.round(value + (255 - value) * 0.45);
const colourAt = (data, at) => (lift(data[at]) << 16) | (lift(data[at + 1]) << 8) | lift(data[at + 2]);

// The small bright spots: stars, lamps, windows, sun on water. `from` and `to` are heights in the picture, 0 to 1.
export function findLights(pixels, { from = 0, to = 1, most = 90 } = {}) {
  const { data, width, height } = pixels;
  const bright = brightnessOf(pixels);
  const found = [];
  for (let y = Math.max(4, Math.round(from * height)); y < Math.min(height - 4, to * height); y++) {
    for (let x = 4; x < width - 4; x++) {
      const own = bright[y * width + x];
      if (own < 90) continue;
      const around = [-4, 4].flatMap((step) => [bright[y * width + x + step], bright[(y + step) * width + x]]);
      const stands = own - Math.max(...around);
      if (stands > 34) found.push({ x, y, stands });
    }
  }
  found.sort((a, b) => b.stands - a.stands);
  const kept = [];
  for (const light of found) {
    if (kept.length >= most) break;
    if (kept.some((other) => Math.abs(other.x - light.x) + Math.abs(other.y - light.y) < 9)) continue;
    kept.push(light);
  }
  return kept.map(({ x, y }) => ({ x: x / width, y: y / height, colour: colourAt(data, (y * width + x) * 4) }));
}

// The middle of the brightest part, such as the light in Iron Man's chest.
export function brightestSpot(pixels) {
  const { data, width } = pixels;
  const bright = brightnessOf(pixels);
  const sum = { x: 0, y: 0, weight: 0 };
  bright.forEach((own, i) => {
    const weight = (own / 255) ** 8;
    sum.x += (i % width) * weight;
    sum.y += Math.floor(i / width) * weight;
    sum.weight += weight;
  });
  const x = Math.round(sum.x / (sum.weight || 1));
  const y = Math.round(sum.y / (sum.weight || 1));
  return { x: x / width, y: y / pixels.height, colour: colourAt(data, (y * width + x) * 4) };
}
