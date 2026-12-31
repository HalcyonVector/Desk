// A goal for United: one word across the desktop, and paper in the club's colours coming down.
const LASTS = 5200;
const PAPERS = 120;
const COLOURS = ['#da291c', '#ffffff', '#ffe500', '#8f0d14'];
const still = matchMedia('(prefers-reduced-motion: reduce)');
const between = (low, high) => low + Math.random() * (high - low);

function paperRain(canvas) {
  const g = canvas.getContext('2d');
  const papers = Array.from({ length: PAPERS }, (_, i) => ({
    x: Math.random() * canvas.width,
    y: -between(0, canvas.height * 0.8),
    wide: between(5, 10),
    high: between(9, 16),
    fall: between(210, 380),
    sway: between(20, 70),
    turn: between(0, 7),
    spin: between(2, 6),
    colour: COLOURS[i % COLOURS.length],
  }));
  let began = 0;
  let last = 0;
  const frame = (now) => {
    if (!canvas.isConnected) return;
    began ||= last = now;
    const seconds = Math.min(0.06, (now - last) / 1000);
    last = now;
    g.clearRect(0, 0, canvas.width, canvas.height);
    g.globalAlpha = Math.min(1, Math.max(0, (LASTS - (now - began)) / 700));
    for (const paper of papers) {
      paper.y += paper.fall * seconds;
      paper.turn += paper.spin * seconds;
      g.fillStyle = paper.colour;
      g.save();
      g.translate(paper.x + Math.sin(paper.turn * 0.6) * paper.sway, paper.y);
      g.rotate(paper.turn * 0.5);
      g.scale(1, Math.cos(paper.turn));
      g.fillRect(-paper.wide / 2, -paper.high / 2, paper.wide, paper.high);
      g.restore();
    }
    requestAnimationFrame(frame);
  };
  requestAnimationFrame(frame);
}

export function celebrate(word, score) {
  document.querySelector('.goal')?.remove();
  const layer = document.createElement('div');
  layer.className = 'goal';
  layer.setAttribute('role', 'status');
  const words = Object.assign(document.createElement('div'), { className: 'goal-word', textContent: word });
  const under = Object.assign(document.createElement('div'), { className: 'goal-score', textContent: score });
  layer.append(words, under);
  document.body.append(layer);
  if (!still.matches) {
    const canvas = document.createElement('canvas');
    canvas.width = innerWidth;
    canvas.height = innerHeight;
    layer.prepend(canvas);
    paperRain(canvas);
  }
  setTimeout(() => layer.remove(), LASTS);
}
