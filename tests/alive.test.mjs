import './globals.mjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

const { sceneOf, weatherScene } = await import('../src/page/js/alive.js');
const { brightestSpot, findLights } = await import('../src/page/js/alive-lights.js');
const kinds = (scene) => scene?.map((effect) => effect.kind) ?? null;

test('weather codes become the right scene', () => {
  assert.deepEqual(kinds(weatherScene(61)), ['rain']);
  assert.deepEqual(kinds(weatherScene(73)), ['snow']);
  assert.deepEqual(kinds(weatherScene(86)), ['snow']);
  assert.deepEqual(kinds(weatherScene(45)), ['fog']);
  assert.deepEqual(kinds(weatherScene(95)), ['rain', 'lightning']);
  assert.equal(weatherScene(0), null);
});

test('weather outside comes first, except indoors and in your own photos', () => {
  assert.deepEqual(kinds(sceneOf('tokyo', { code: 61 })), ['rain']);
  assert.deepEqual(kinds(sceneOf('tokyo', { code: 0 })), ['lights']);
  assert.deepEqual(kinds(sceneOf('durga', { code: 61 })), ['embers']);
  assert.deepEqual(kinds(sceneOf('mine', { code: 61, glow: true })), ['embers']);
  assert.deepEqual(kinds(sceneOf('mine', { life: 'pulse' })), ['pulse']);
  assert.equal(sceneOf('mine'), null);
});

function pictureWith(...spots) {
  const width = 100;
  const height = 60;
  const data = new Uint8ClampedArray(width * height * 4);
  for (const [x, y] of spots) data.set([255, 255, 255, 255], (y * width + x) * 4);
  return { data, width, height };
}

test('finds lights where they are, and only between the given heights', () => {
  const picture = pictureWith([20, 10], [70, 50]);
  assert.deepEqual(
    findLights(picture).map(({ x, y }) => [x, y]),
    [
      [0.2, 10 / 60],
      [0.7, 50 / 60],
    ],
  );
  assert.equal(findLights(picture, { to: 0.5 }).length, 1);
  assert.equal(findLights(picture, { most: 1 }).length, 1);
});

test('finds the middle of the brightest part', () => {
  assert.equal(brightestSpot(pictureWith([39, 30], [41, 30])).x, 0.4);
});
