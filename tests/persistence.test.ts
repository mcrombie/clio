/*
 * Plain language:
 * Check that saved turns match daily history, New York dates follow midnight,
 * and quiet days or repeated refreshes do not invent simulation turns.
 *
 * Technical role:
 * Node tests create disposable directories, call advanceFiles and readWorldFiles,
 * and launch the real CLI in a child process. Fixed times exercise calendar
 * boundaries, daily totals, locks and failures without editing Clio's files.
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
import { calendarDay, readChronicle, updateChronicle } from '../src/chronicle.ts';

function fixture(t: TestContext, timeZone = 'UTC'): string {
  const directory = mkdtempSync(join(tmpdir(), 'clio-day-zero-'));
  mkdirSync(join(directory, 'data'));
  const initial = JSON.parse(readFileSync(new URL('../data/world.json', import.meta.url), 'utf8'));
  initial.turn = 0; initial.scheduledTurns = 0; initial.lastAdvancedAt = null;
  initial.calendar = { dayZero: '2026-12-17', timeZone };
  writeFileSync(join(directory, 'data/world.json'), JSON.stringify(initial));
  // Keep fixtures independent of tomorrow's authoritative history and counters.
  writeFileSync(join(directory, 'CHRONICLE.md'), `# The Chronicle of Clio

Calendar: ${timeZone}.

## Day Zero — December 17, 2026

The god Cromb created a lifeless ocean world with three small islands.

Status: In progress.
Turns: 0 → 0 (0 manual, 0 automatic).
Summary: No turns recorded so far. The land and ocean are unchanged.
Turn: 0.
`);
  t.after(() => {
    assert.ok(resolve(directory).startsWith(join(resolve(tmpdir()), 'clio-day-zero-')));
    rmSync(directory, { recursive: true, force: true });
  });
  return directory;
}

function bytes(directory: string): string[] {
  return ['data/world.json', 'CHRONICLE.md'].map(path => readFileSync(join(directory, path), 'utf8'));
}

test('manual batches persist and reload, accumulating in one daily Chronicle entry', t => {
  const directory = fixture(t);
  const before = readWorldFiles(directory).world;
  advanceFiles(directory, { mode: 'manual', turns: 1 }, new Date('2026-12-17T01:00:00Z'));
  advanceFiles(directory, { mode: 'manual', turns: 1000 }, new Date('2026-12-17T02:00:00Z'));
  const { world, chronicle } = readWorldFiles(directory);
  assert.equal(world.turn, 1001);
  assert.equal(world.scheduledTurns, 0);
  assert.equal(world.lastAdvancedAt, '2026-12-17T02:00:00.000Z');
  assert.deepEqual(world.grid, before.grid);
  assert.equal((chronicle.match(/^## /gm) ?? []).length, 1);
  assert.match(chronicle, /1001 manual, 0 automatic/);
  assert.match(chronicle, /1,001 turns recorded so far/);
  assert.match(chronicle, /The god Cromb created a lifeless ocean world with three small islands/);
  assert.match(chronicle, /Turn: 1001\./);
  assert.ok(!existsSync(join(directory, '.clio-advance.lock')));
});

test('New York midnight separates days regardless of how many turns were run', t => {
  const directory = fixture(t, 'America/New_York');
  advanceFiles(directory, { mode: 'manual', turns: 1000 }, new Date('2026-12-18T04:59:59Z'));
  advanceFiles(directory, { mode: 'manual', turns: 2 }, new Date('2026-12-18T05:00:00Z'));
  advanceFiles(directory, { mode: 'manual', turns: 3 }, new Date('2026-12-18T23:00:00Z'));
  const { world, chronicle } = readWorldFiles(directory);
  const days = readChronicle(world, chronicle).days;
  assert.equal(world.turn, 1005);
  assert.deepEqual(days.map(({ start, end, manual }) => [start, end, manual]), [[0, 1000, 1000], [1000, 1005, 5]]);
  assert.match(days[0].text, /^Status: Complete\.$/m);
  assert.match(days[0].text, /1,000 turns passed/);
  assert.match(days[1].text, /^Day 1 — December 18, 2026/);
  assert.match(days[1].text, /^Status: In progress\.$/m);
});

test('Chronicle-only catch-up records quiet dates and leaves world bytes untouched', t => {
  const directory = fixture(t, 'America/New_York');
  const originalWorld = bytes(directory)[0];
  assert.equal(advanceFiles(directory, { mode: 'chronicle' }, new Date('2026-12-20T05:17:00Z')), 0);
  const after = bytes(directory);
  assert.equal(after[0], originalWorld);
  const { world, chronicle } = readWorldFiles(directory);
  const days = readChronicle(world, chronicle).days;
  assert.equal(days.length, 4);
  assert.deepEqual(days.map(day => day.end), [0, 0, 0, 0]);
  assert.deepEqual(days.map(day => day.text.includes('Status: Complete.')), [true, true, true, false]);
  assert.equal(world.lastAdvancedAt, null);
  advanceFiles(directory, { mode: 'chronicle' }, new Date('2026-12-20T21:17:00Z'));
  assert.deepEqual(bytes(directory), after);
  assert.throws(() => advanceFiles(directory, { mode: 'chronicle' }, new Date('2026-12-20T04:59:59Z')), /precede/);
  assert.deepEqual(bytes(directory), after);
});

test('daily updates preserve authored story paragraphs and completed turn totals', t => {
  const directory = fixture(t, 'America/New_York');
  const path = join(directory, 'CHRONICLE.md');
  const note = 'Cromb named the three islands. This note remains part of their history.';
  writeFileSync(path, readFileSync(path, 'utf8').replace('Status:', `${note}\n\nStatus:`));
  advanceFiles(directory, { mode: 'manual', turns: 7 }, new Date('2026-12-17T12:00:00Z'));
  advanceFiles(directory, { mode: 'chronicle' }, new Date('2026-12-19T05:00:00Z'));
  const { world, chronicle } = readWorldFiles(directory);
  const days = readChronicle(world, chronicle).days;
  assert.ok(days[0].text.includes(note));
  assert.deepEqual(days.map(day => [day.start, day.end]), [[0, 7], [7, 7], [7, 7]]);
});

test('calendar dates cross both daylight-saving changes without assuming 24-hour days', t => {
  const { world } = readWorldFiles(fixture(t, 'America/New_York'));
  for (const [start, end, hours] of [
    ['2027-03-14T05:00:00Z', '2027-03-15T04:00:00Z', 23],
    ['2027-11-07T04:00:00Z', '2027-11-08T05:00:00Z', 25],
  ] as const) {
    const first = new Date(start);
    const next = new Date(end);
    assert.equal((next.getTime() - first.getTime()) / 3_600_000, hours);
    assert.equal(calendarDay(world, new Date(next.getTime() - 1)), calendarDay(world, first));
    assert.equal(calendarDay(world, next), calendarDay(world, first) + 1);
  }
  assert.throws(() => calendarDay(world, new Date('invalid')), /timestamp/);
});

test('daily history validation rejects missing dates, duplicate fields and mismatched counts', t => {
  const { world, chronicle } = readWorldFiles(fixture(t, 'America/New_York'));
  const tomorrow = updateChronicle(world, chronicle, new Date('2026-12-18T05:00:00Z'));
  for (const invalid of [
    tomorrow.replace('Day 1 — December 18', 'Day 2 — December 19'),
    chronicle.replace('Status: In progress.', 'Status: unknown.\nStatus: In progress.'),
    chronicle.replace('0 manual', '1 manual'),
    chronicle.replace('Turn: 0.', 'Turn: 1.'),
    chronicle.replace('Turn: 0.', 'Turn: 0.\nTurn: 0.'),
  ]) assert.throws(() => readChronicle(world, invalid));
  assert.throws(() => readChronicle({ ...world, turn: 1 }, chronicle), /disagree/);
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
  const days = readChronicle(world, chronicle).days;
  assert.equal(days.length, 4);
  assert.deepEqual(days.map(day => day.automatic), [0, 0, 0, 3]);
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
  const { world } = readWorldFiles(directory);
  writeFileSync(join(directory, 'data/world.json'), JSON.stringify({ ...world, turn: 9 }));
  const before = bytes(directory);
  assert.throws(() => advanceFiles(directory, { mode: 'automatic' }, new Date('2026-12-20T00:00:00Z')), /disagree/);
  assert.deepEqual(bytes(directory), before);
});

test('Windows line endings in the Chronicle are accepted', t => {
  const directory = fixture(t);
  const path = join(directory, 'CHRONICLE.md');
  const chronicle = readFileSync(path, 'utf8').replace(/\r\n/g, '\n');
  writeFileSync(path, chronicle.replaceAll('\n', '\r\n'));
  assert.equal(readWorldFiles(directory).world.turn, 0);
});

test('the real CLI advances a saved world and reports invalid arguments with a nonzero exit', t => {
  const directory = fixture(t);
  mkdirSync(join(directory, 'src'));
  mkdirSync(join(directory, 'scripts'));
  for (const path of ['src/world.ts', 'src/worldcraft.ts', 'src/simulation.ts', 'src/chronicle.ts', 'scripts/advance.ts']) {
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
  const refresh = spawnSync(process.execPath, [script, '--chronicle'], { encoding: 'utf8' });
  assert.equal(refresh.status, 0, refresh.stderr);
  assert.deepEqual(bytes(directory), before);
  const invalid = spawnSync(process.execPath, [script, '1e3'], { encoding: 'utf8' });
  assert.equal(invalid.status, 1);
  assert.match(invalid.stderr, /Usage/);
  assert.deepEqual(bytes(directory), before);
});
