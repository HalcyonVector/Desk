// What the glass folder says about its files, and the colour it takes from each.

export const countText = (count) => (count === 1 ? '1 item' : `${count || 'No'} items`);

export function endingOf({ name, folder }) {
  if (folder) return 'folder';
  const dot = name.lastIndexOf('.');
  return dot > 0 ? name.slice(dot + 1, dot + 5).toLowerCase() : 'file';
}

const BRIGHT = 214; // the strongest of red, green and blue, so a night photo doesn't make muddy glass

// The colour a picture gives off: vivid parts count most. Null when it is see-through or grey.
export function colourOf(pixels) {
  const sum = [0, 0, 0];
  let weight = 0;
  for (let i = 0; i < pixels.length; i += 4) {
    const rgb = [pixels[i], pixels[i + 1], pixels[i + 2]];
    const vivid = ((Math.max(...rgb) - Math.min(...rgb)) * pixels[i + 3]) / 255;
    rgb.forEach((value, at) => (sum[at] += value * vivid));
    weight += vivid;
  }
  if (weight < (pixels.length / 4) * 6) return null;
  const strongest = Math.max(...sum);
  return sum.map((value) => Math.round((value / strongest) * BRIGHT));
}
