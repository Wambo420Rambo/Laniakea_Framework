import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {test} from 'node:test';

const read = path => readFileSync(new URL(path, import.meta.url), 'utf8');
test('Showcase describes the browser preview and names the actual F1 action', () => {
  const page = read('../src/pages/showcase.js');
  const app = read('../src/components/Showcase.js');
  assert.match(page, /browser preview/i);
  assert.doesNotMatch(page, /working copy/i);
  assert.match(app, /useHotkey\('F1'[\s\S]{0,100}enabled: !o\.enabled/);
  assert.match(page, /F1<\/kbd> to toggle Enabled/);
  assert.match(page, /does not reproduce native search/i);
});
