/*
 * Plain language:
 * Check that advancement saves a world that can be reopened with matching
 * history, and that duplicate scheduled checks do not add the same turns again.
 *
 * Technical role:
 * Node tests create disposable directories, call advanceFiles and readWorldFiles,
 * and launch the real CLI in a child process. Cover manual/scheduled bookkeeping,
 * local locks, validation and preparation failures without editing Clio's files.
 * These checks do not exercise abrupt power loss or remote Actions deployment.
 */
import assert from 'node:assert/strict';
import { copyFileSync, existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';
import { spawnSync } from 'node:child_process';
import test from 'node:test';
import type { TestContext } from 'node:test';
import { advanceFiles, readWorldFiles } from '../scripts/advance.ts';

function fixture(t: TestContext): string {
  const directory = mkdtempSync(join(tmpdir(), 'clio-day-zero-'));
  mkdirSync(join(directory, 'data'));
  const initial = JSON.parse(readFileSync(new URL('../data/world.json', import.meta.url), 'utf8'));
  initial.turn = 0; initial.scheduledTurns = 0; initial.lastAdvancedAt = null;
  writeFileSync(join(directory, 'data/world.json'), JSON.stringify(initial));
  writeFileSync(join(directory, 'CHRONICLE.md'), '# Test Chronicle\n\n## Day Zero\n\nTurn: 0.\n');
  t.after(() => {
    assert.ok(resolve(directory).startsWith(join(resolve(tmpdir()), 'clio-day-zero-')));
    rmSync(directory, { recursive: true, force: true });
  });
  return directory;
}

function bytes(directory: string): string[] {
  return ['data/world.json', 'CHRONICLE.md'].map(path => readFileSync(join(directory, path), 'utf8'));
}

test('manual batches persist and reload, with one concise Chronicle entry per batch', t => {
  const directory = fixture(t);
  const before = readWorldFiles(directory).world;
  advanceFiles(directory, { mode: 'manual', turns: 1 }, new Date('2026-12-17T01:00:00Z'));
  advanceFiles(directory, { mode: 'manual', turns: 1000 }, new Date('2026-12-17T02:00:00Z'));
  const { world, chronicle } = readWorldFiles(directory);
  assert.equal(world.turn, 1001);
  assert.equal(world.scheduledTurns, 0);
  assert.equal(world.lastAdvancedAt, '2026-12-17T02:00:00.000Z');
  assert.deepEqual(world.grid, before.grid);
  assert.equal((chronicle.match(/— Manual advancement/g) ?? []).length, 2);
  assert.match(chronicle, /1,000 turns passed/);
  assert.match(chronicle, /Turn: 1001\./);
  assert.ok(!existsSync(join(directory, '.clio-advance.lock')));
});

test('missed scheduled runs catch up once; later duplicate checks are byte-for-byte no-ops', t => {
  const directory = fixture(t);
  const first = new Date('2026-12-20T06:00:00Z');
  assert.equal(advanceFiles(directory, { mode: 'automatic' }, first), 3);
  const after = bytes(directory);
  assert.equal(advanceFiles(directory, { mode: 'automatic' }, first), 0);
  assert.equal(advanceFiles(directory, { mode: 'automatic' }, new Date('2026-12-20T12:00:00Z')), 0);
  assert.deepEqual(bytes(directory), after);
  const { world, chronicle } = readWorldFiles(directory);
  assert.equal(world.turn, 3);
  assert.equal(world.scheduledTurns, 3);
  assert.equal(world.lastAdvancedAt, first.toISOString());
  assert.equal((chronicle.match(/— Automatic advancement/g) ?? []).length, 1);
});

test('large manual jumps before and after a scheduled run do not change the daily bookkeeping', t => {
  const directory = fixture(t);
  advanceFiles(directory, { mode: 'manual', turns: 1000 }, new Date('2026-12-17T12:00:00Z'));
  advanceFiles(directory, { mode: 'automatic' }, new Date('2026-12-20T00:00:00Z'));
  advanceFiles(directory, { mode: 'manual', turns: 1000 }, new Date('2026-12-20T12:00:00Z'));
  assert.equal(advanceFiles(directory, { mode: 'automatic' }, new Date('2026-12-22T00:00:00Z')), 2);
  const { world } = readWorldFiles(directory);
  assert.equal(world.turn, 2005);
  assert.equal(world.scheduledTurns, 5);
});

test('invalid requests and backward timestamps leave saved files untouched', t => {
  const directory = fixture(t);
  const original = bytes(directory);
  for (const turns of [-1, 0.5, Infinity, Number.MAX_SAFE_INTEGER + 1]) {
    assert.throws(() => advanceFiles(directory, { mode: 'manual', turns }));
    assert.deepEqual(bytes(directory), original);
  }
  assert.throws(() => advanceFiles(directory, { mode: 'manual', turns: 1 }, new Date('2026-12-16T00:00:00Z')), /precede/);
  assert.deepEqual(bytes(directory), original);
  advanceFiles(directory, { mode: 'manual', turns: 1 }, new Date('2026-12-18T00:00:00Z'));
  const advanced = bytes(directory);
  assert.throws(() => advanceFiles(directory, { mode: 'manual', turns: 1 }, new Date('2026-12-17T12:00:00Z')), /precede/);
  assert.deepEqual(bytes(directory), advanced);
});

test('another local writer holds the lock and cannot be overwritten', t => {
  const directory = fixture(t);
  const before = bytes(directory);
  writeFileSync(join(directory, '.clio-advance.lock'), 'another writer');
  assert.throws(() => advanceFiles(directory, { mode: 'manual', turns: 1 }), /acquire/);
  assert.deepEqual(bytes(directory), before);
  assert.equal(readFileSync(join(directory, '.clio-advance.lock'), 'utf8'), 'another writer');
});

test('failure while preparing the second file leaves the world and Chronicle unchanged', t => {
  const directory = fixture(t);
  const before = bytes(directory);
  writeFileSync(join(directory, 'CHRONICLE.md.tmp'), 'recovery evidence');
  assert.throws(() => advanceFiles(directory, { mode: 'manual', turns: 1 }, new Date('2026-12-17T12:00:00Z')));
  assert.deepEqual(bytes(directory), before);
  assert.equal(readFileSync(join(directory, 'CHRONICLE.md.tmp'), 'utf8'), 'recovery evidence');
  assert.ok(!existsSync(join(directory, 'data/world.json.tmp')));
  assert.ok(!existsSync(join(directory, '.clio-advance.lock')));
});

test('an interrupted or edited file pair is detected before any further advancement', t => {
  const directory = fixture(t);
  writeFileSync(join(directory, 'CHRONICLE.md'), '# Incomplete Chronicle\n\nTurn: 9.\n');
  const before = bytes(directory);
  assert.throws(() => advanceFiles(directory, { mode: 'automatic' }, new Date('2026-12-20T00:00:00Z')), /disagree/);
  assert.deepEqual(bytes(directory), before);
});

test('Windows line endings in the Chronicle are accepted', t => {
  const directory = fixture(t);
  writeFileSync(join(directory, 'CHRONICLE.md'), '# Chronicle\r\n\r\nTurn: 0.\r\n');
  assert.equal(readWorldFiles(directory).world.turn, 0);
});

test('the real CLI advances a saved world and reports invalid arguments with a nonzero exit', t => {
  const directory = fixture(t);
  mkdirSync(join(directory, 'src'));
  mkdirSync(join(directory, 'scripts'));
  for (const path of ['src/world.ts', 'src/worldcraft.ts', 'src/simulation.ts', 'scripts/advance.ts']) {
    copyFileSync(new URL(`../${path}`, import.meta.url), join(directory, path));
  }
  writeFileSync(join(directory, 'package.json'), '{"type":"module"}');
  const script = join(directory, 'scripts/advance.ts');
  const result = spawnSync(process.execPath, [script, '1000'], { encoding: 'utf8' });
  assert.equal(result.status, 0, result.stderr);
  assert.equal(readWorldFiles(directory).world.turn, 1000);
  const check = spawnSync(process.execPath, [script, '--check'], { encoding: 'utf8' });
  assert.equal(check.status, 0, check.stderr);
  const before = bytes(directory);
  const invalid = spawnSync(process.execPath, [script, '1e3'], { encoding: 'utf8' });
  assert.equal(invalid.status, 1);
  assert.match(invalid.stderr, /Usage/);
  assert.deepEqual(bytes(directory), before);
});
