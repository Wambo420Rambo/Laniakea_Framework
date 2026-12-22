import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {test} from 'node:test';

test('No locked parse5 copy is affected by GHSA-wp8c-jm64-5g84', () => {
  const lock = JSON.parse(readFileSync(new URL('../package-lock.json', import.meta.url), 'utf8'));
  const parsers = Object.entries(lock.packages).filter(([path]) =>
    path.endsWith('/node_modules/parse5') || path === 'node_modules/parse5');
  assert.ok(parsers.length > 0);
  for (const [path, {version}] of parsers) {
    assert.match(version, /^\d+\.\d+\.\d+$/);
    const [major, minor, patch] = version.split('.').map(Number);
    assert.ok(major > 8 || (major === 8 && (minor > 1 || (minor === 1 && patch >= 1))),
      `${path} must use parse5 8.1.1 or later (found ${version})`);
  }
});
