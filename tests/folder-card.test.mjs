import test from 'node:test';
import assert from 'node:assert/strict';
import { colourOf, countText, endingOf } from '../src/page/js/folder-facts.js';

const pixels = (...colours) => colours.flatMap((colour) => Array(50).fill(colour).flat());

test('a file is known by its ending', () => {
  assert.equal(endingOf({ name: 'Notes.PDF' }), 'pdf');
  assert.equal(endingOf({ name: 'archive.tar.gz' }), 'gz');
  assert.equal(endingOf({ name: 'README' }), 'file');
  assert.equal(endingOf({ name: 'Photos.old', folder: true }), 'folder');
});

test('the count reads naturally', () => {
  assert.deepEqual([0, 1, 2].map(countText), ['No items', '1 item', '2 items']);
});

test('a folder takes the vivid colour of a file, not its greys', () => {
  assert.deepEqual(colourOf(pixels([214, 40, 40, 255], [128, 128, 128, 255])), [214, 40, 40]);
  assert.deepEqual(colourOf(pixels([107, 20, 20, 255])), [214, 40, 40]); // a dark one is made brighter
  assert.equal(colourOf(pixels([90, 90, 90, 255])), null);
  assert.equal(colourOf(pixels([255, 0, 0, 0])), null);
});
