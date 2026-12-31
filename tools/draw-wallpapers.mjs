// Draws Desk's own wallpapers with a browser's canvas and saves them in src/page/assets.
// Run it with: node tools/draw-wallpapers.mjs [scene ...]
import { spawn } from 'node:child_process';
import fs from 'node:fs';
import http from 'node:http';
import os from 'node:os';
import path from 'node:path';

const here = import.meta.dirname;
const assets = path.join(here, '../src/page/assets');
const scenes = path.join(here, 'scenes');
const edge = path.join(process.env['ProgramFiles(x86)'], 'Microsoft/Edge/Application/msedge.exe');
const all = fs.readdirSync(scenes).map((file) => path.basename(file, '.mjs'));
const names = process.argv.length > 2 ? process.argv.slice(2) : all.filter((name) => name !== 'brush');

// Runs in the browser. A scene that takes one brush has nothing in front of the clock.
async function draw(scene) {
  const { default: paint } = await import(`/${scene}.mjs`);
  const canvases = Array.from({ length: paint.length }, () => new OffscreenCanvas(1920, 1080));
  paint(...canvases.map((canvas) => canvas.getContext('2d')));
  const save = async (canvas, name, type, quality) => {
    await fetch(`/${name}`, { method: 'POST', body: await canvas.convertToBlob({ type, quality }) });
  };
  const [back, front] = canvases;
  await save(back, `wallpaper-${scene}.jpg`, 'image/jpeg', 0.9);
  if (front) await save(front, `wallpaper-${scene}-fg.webp`, 'image/webp', 0.88);
  const small = new OffscreenCanvas(480, 270);
  const brush = small.getContext('2d');
  brush.imageSmoothingQuality = 'high';
  canvases.forEach((canvas) => brush.drawImage(canvas, 0, 0, 480, 270));
  await save(small, `wallpaper-${scene}-thumb.jpg`, 'image/jpeg', 0.86);
}

const page = `<!doctype html><script type="module">
${draw}
const names = ${JSON.stringify(names)};
let problem = '';
for (const name of names) await draw(name).catch((error) => { problem += name + ': ' + error.stack + '\\n'; });
await fetch('/done', { method: 'POST', body: problem });
</script>`;

const server = http.createServer(async (request, response) => {
  const name = path.basename(request.url);
  if (request.method === 'GET') {
    const file = path.join(scenes, name);
    const script = name.endsWith('.mjs') && fs.existsSync(file);
    response.setHeader('Content-Type', script ? 'text/javascript' : 'text/html');
    response.end(script ? fs.readFileSync(file) : page);
    return;
  }
  const parts = [];
  for await (const part of request) parts.push(part);
  const body = Buffer.concat(parts);
  response.end();
  if (name !== 'done') {
    fs.writeFileSync(path.join(assets, name), body);
    console.log(name, Math.round(body.length / 1024), 'KB');
    return;
  }
  if (body.length) console.error(body.toString());
  process.exitCode = body.length ? 1 : 0;
  browser.kill();
  server.close();
  server.closeAllConnections();
});

let browser;
server.listen(0, '127.0.0.1', () => {
  const profile = path.join(os.tmpdir(), 'desk-draw-wallpapers');
  const address = `http://127.0.0.1:${server.address().port}/`;
  browser = spawn(edge, ['--headless=new', '--disable-gpu', '--no-first-run', `--user-data-dir=${profile}`, address]);
});
