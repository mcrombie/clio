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
import fs from 'node:fs';
import { syncBuiltinESMExports } from 'node:module';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';
import { spawnSync } from 'node:child_process';
import test from 'node:test';
import type { TestContext } from 'node:test';
import { advanceFiles, readWorldFiles } from '../scripts/advance.ts';
import { calendarDay, readChronicle, updateChronicle } from '../src/technical-chronicle.ts';
import { advanceWorld } from '../src/simulation.ts';
import { assertHistoryContinues, checkCommittedHistory } from '../scripts/canonical.ts';

/** Create a disposable Day Zero world in the requested timezone and arrange cleanup after the test. */
function fixture(t: TestContext, timeZone = 'UTC'): string {
  const directory = mkdtempSync(join(tmpdir(), 'clio-day-zero-'));
  mkdirSync(join(directory, 'data'));
  const saved = JSON.parse(readFileSync(new URL('../data/world.json', import.meta.url), 'utf8'));
  const initial = saved.tectonics?.origin ?? saved;
  initial.turn = 0; initial.scheduledTurns = 0; initial.lastAdvancedAt = null;
  initial.forest = []; initial.rng.state = initial.rng.seed; initial.automationStartedAt = null;
  initial.calendar = { dayZero: '2026-12-17', timeZone };
  writeFileSync(join(directory, 'data/world.json'), JSON.stringify(initial));
  // Keep fixtures independent of tomorrow's authoritative history and counters.
  writeFileSync(join(directory, 'CHRONICLE.md'), `# The Chronicle of Clio

Calendar: ${timeZone}.

## Day Zero — December 17, 2026

The First God created a lifeless ocean world with three small islands.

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

/** Read both technical files exactly as text so a test can detect unintended changes. */
function bytes(directory: string): string[] {
  return ['data/world.json', 'CHRONICLE.md'].map(path => readFileSync(join(directory, path), 'utf8'));
}

/** Run Git inside a test fixture with a test identity, failing the test if the command fails. */
function git(directory: string, ...args: string[]): void {
  const result = spawnSync('git', ['-c', 'user.name=Clio tests', '-c', 'user.email=clio-tests@example.invalid', ...args], { cwd: directory, encoding: 'utf8' });
  assert.equal(result.status, 0, result.stderr);
}

/** Commit the fixture's world and Chronicle so continuity checks have saved history to compare. */
function commitFixture(directory: string): void {
  git(directory, 'add', '--', 'data/world.json', 'CHRONICLE.md');
  git(directory, 'commit', '-m', 'Save isolated test world');
}

test('manual batches persist and reload, accumulating in one daily Chronicle entry', t => {
  const directory = fixture(t);
  const before = readWorldFiles(directory).world;
  advanceFiles(directory, { mode: 'manual', turns: 1, expectedTurn: 0 }, new Date('2026-12-17T01:00:00Z'));
  advanceFiles(directory, { mode: 'manual', turns: 1000, expectedTurn: 1 }, new Date('2026-12-17T02:00:00Z'));
  const { world, chronicle } = readWorldFiles(directory);
  assert.equal(world.turn, 1001);
  assert.equal(world.scheduledTurns, 0);
  assert.equal(world.lastAdvancedAt, '2026-12-17T02:00:00.000Z');
  assert.deepEqual(world.grid, before.grid);
  assert.equal((chronicle.match(/^## /gm) ?? []).length, 1);
  assert.match(chronicle, /1001 manual, 0 automatic/);
  assert.match(chronicle, /1,001 turns recorded so far/);
  assert.match(chronicle, /The First God created a lifeless ocean world with three small islands/);
  assert.equal(readChronicle(world, chronicle).events.filter(event => event.kind === 'planting').length, 1);
  assert.deepEqual(world.forest, advanceWorld(before, 1001).world.forest);
  assert.deepEqual(world.rng, advanceWorld(before, 1001).world.rng);
  assert.match(chronicle, /Turn: 1001\./);
  assert.ok(!existsSync(join(directory, '.clio-advance.lock')));
});

test('New York midnight separates days regardless of how many turns were run', t => {
  const directory = fixture(t, 'America/New_York');
  advanceFiles(directory, { mode: 'manual', turns: 1000, expectedTurn: 0 }, new Date('2026-12-18T04:59:59Z'));
  advanceFiles(directory, { mode: 'manual', turns: 2, expectedTurn: 1000 }, new Date('2026-12-18T05:00:00Z'));
  advanceFiles(directory, { mode: 'manual', turns: 3, expectedTurn: 1002 }, new Date('2026-12-18T23:00:00Z'));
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
  const note = 'The First God named the three islands. This note remains part of their history.';
  writeFileSync(path, readFileSync(path, 'utf8').replace('Status:', `${note}\n\nStatus:`));
  advanceFiles(directory, { mode: 'manual', turns: 7, expectedTurn: 0 }, new Date('2026-12-17T12:00:00Z'));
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
  advanceFiles(directory, { mode: 'activate', expectedTurn: 0 }, new Date('2026-12-17T00:00:00Z'));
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
  advanceFiles(directory, { mode: 'activate', expectedTurn: 0 }, new Date('2026-12-17T00:00:00Z'));
  advanceFiles(directory, { mode: 'manual', turns: 1000, expectedTurn: 0 }, new Date('2026-12-17T12:00:00Z'));
  advanceFiles(directory, { mode: 'automatic' }, new Date('2026-12-20T00:00:00Z'));
  advanceFiles(directory, { mode: 'manual', turns: 1000, expectedTurn: 1003 }, new Date('2026-12-20T12:00:00Z'));
  assert.equal(advanceFiles(directory, { mode: 'automatic' }, new Date('2026-12-22T00:00:00Z')), 2);
  const { world } = readWorldFiles(directory);
  assert.equal(world.turn, 2005);
  assert.equal(world.scheduledTurns, 5);
});

test('invalid requests and backward timestamps leave saved files untouched', t => {
  const directory = fixture(t);
  const original = bytes(directory);
  for (const turns of [-1, 0.5, Infinity, Number.MAX_SAFE_INTEGER + 1]) {
    assert.throws(() => advanceFiles(directory, { mode: 'manual', turns, expectedTurn: 0 }));
    assert.deepEqual(bytes(directory), original);
  }
  assert.throws(() => advanceFiles(directory, { mode: 'manual', turns: 1, expectedTurn: 0 }, new Date('2026-12-16T00:00:00Z')), /precede/);
  assert.deepEqual(bytes(directory), original);
  advanceFiles(directory, { mode: 'manual', turns: 1, expectedTurn: 0 }, new Date('2026-12-18T00:00:00Z'));
  const advanced = bytes(directory);
  assert.throws(() => advanceFiles(directory, { mode: 'manual', turns: 1, expectedTurn: 1 }, new Date('2026-12-17T12:00:00Z')), /precede/);
  assert.deepEqual(bytes(directory), advanced);
});

test('another local writer holds the lock and cannot be overwritten', t => {
  const directory = fixture(t);
  const before = bytes(directory);
  writeFileSync(join(directory, '.clio-advance.lock'), 'another writer');
  assert.throws(() => readWorldFiles(directory), /interrupted save/);
  assert.throws(() => advanceFiles(directory, { mode: 'manual', turns: 1, expectedTurn: 0 }), /acquire/);
  assert.deepEqual(bytes(directory), before);
  assert.equal(readFileSync(join(directory, '.clio-advance.lock'), 'utf8'), 'another writer');
});

test('an orphaned temporary file blocks reads and publication until its recovery is reviewed', t => {
  const directory = fixture(t);
  const original = bytes(directory);
  writeFileSync(join(directory, 'data/world.json.tmp'), 'unreviewed result');
  assert.throws(() => readWorldFiles(directory), /interrupted save/);
  assert.throws(() => advanceFiles(directory, { mode: 'manual', turns: 1, expectedTurn: 0 }), /interrupted save/);
  assert.deepEqual(bytes(directory), original);
  assert.equal(readFileSync(join(directory, 'data/world.json.tmp'), 'utf8'), 'unreviewed result');
});

test('existing recovery evidence blocks advancement without overwriting either file', t => {
  const directory = fixture(t);
  const before = bytes(directory);
  writeFileSync(join(directory, 'CHRONICLE.md.tmp'), 'recovery evidence');
  assert.throws(() => advanceFiles(directory, { mode: 'manual', turns: 1, expectedTurn: 0 }, new Date('2026-12-17T12:00:00Z')));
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
  assert.throws(() => advanceFiles(directory, { mode: 'automatic' }, new Date('2026-12-20T00:00:00Z')), /First Planting|disagree/);
  assert.deepEqual(bytes(directory), before);
});

test('Windows line endings in the Chronicle are accepted', t => {
  const directory = fixture(t);
  const path = join(directory, 'CHRONICLE.md');
  const chronicle = readFileSync(path, 'utf8').replace(/\r\n/g, '\n');
  writeFileSync(path, chronicle.replaceAll('\n', '\r\n'));
  assert.equal(readWorldFiles(directory).world.turn, 0);
});

test('saving and loading mid-growth continues the same RNG and exact event sequence', t => {
  const directory = fixture(t);
  const initial = readWorldFiles(directory).world;
  advanceFiles(directory, { mode: 'manual', turns: 20, expectedTurn: 0 }, new Date('2026-12-17T12:00:00Z'));
  const partial = readWorldFiles(directory);
  assert.notEqual(partial.world.rng.state, initial.rng.state);
  advanceFiles(directory, { mode: 'manual', turns: 30, expectedTurn: 20 }, new Date('2026-12-18T12:00:00Z'));
  const final = readWorldFiles(directory);
  const whole = advanceWorld(initial, 50);
  assert.deepEqual(final.world.forest, whole.world.forest);
  assert.deepEqual(final.world.rng, whole.world.rng);
  assert.deepEqual(readChronicle(final.world, final.chronicle).events, whole.events);
  assert.ok(readChronicle(final.world, final.chronicle).days[0].text.includes('Status: Complete.'));
  const closed = readChronicle(final.world, final.chronicle).days[0].text.trimEnd();
  advanceFiles(directory, { mode: 'chronicle' }, new Date('2026-12-19T12:00:00Z'));
  const later = readWorldFiles(directory);
  assert.equal(readChronicle(later.world, later.chronicle).days[0].text.trimEnd(), closed);
});

test('failure after replacing the world rolls back the technical write and preserves existing history', t => {
  const directory = fixture(t);
  advanceFiles(directory, { mode: 'manual', turns: 20, expectedTurn: 0 }, new Date('2026-12-17T12:00:00Z'));
  const before = bytes(directory);
  const initial = readWorldFiles(directory).world;
  const rename = fs.renameSync;
  const failingRename = t.mock.method(fs, 'renameSync', (from: fs.PathLike, to: fs.PathLike) => {
    if (String(from).endsWith('CHRONICLE.md.tmp')) throw new Error('Injected second replacement failure');
    return rename(from, to);
  });
  syncBuiltinESMExports();
  try {
    assert.throws(() => advanceFiles(directory, { mode: 'manual', turns: 30, expectedTurn: 20 }, new Date('2026-12-17T13:00:00Z')), /Injected second replacement/);
  } finally {
    failingRename.mock.restore();
    syncBuiltinESMExports();
  }
  assert.deepEqual(bytes(directory), before);
  assert.ok(!existsSync(join(directory, '.clio-advance.lock')));
  advanceFiles(directory, { mode: 'manual', turns: 30, expectedTurn: 20 }, new Date('2026-12-17T13:00:00Z'));
  const after = readWorldFiles(directory);
  assert.deepEqual(after.world.rng, advanceWorld(initial, 30).world.rng);
  assert.ok(after.chronicle.includes('The First Planting'));
});

test('committed history detects restored older files, altered randomness and erased event records', t => {
  const directory = fixture(t);
  git(directory, 'init'); commitFixture(directory);
  const original = bytes(directory);
  advanceFiles(directory, { mode: 'manual', turns: 50, expectedTurn: 0 }, new Date('2026-12-17T12:00:00Z'), { canonical: true });
  commitFixture(directory);
  const committed = readWorldFiles(directory);
  assert.doesNotThrow(() => checkCommittedHistory(directory, committed.world, committed.chronicle));
  assert.throws(() => checkCommittedHistory(directory, { ...committed.world, rng: { ...committed.world.rng, state: 1 } }, committed.chronicle), /Iron Man/);
  assert.throws(() => checkCommittedHistory(directory, committed.world, committed.chronicle.replace(/^Event:.*\n/m, '')), /Planting|disagree/);
  writeFileSync(join(directory, 'data/world.json'), original[0]);
  writeFileSync(join(directory, 'CHRONICLE.md'), original[1]);
  assert.throws(() => advanceFiles(directory, { mode: 'manual', turns: 1, expectedTurn: 0 }, new Date('2026-12-17T13:00:00Z'), { canonical: true }), /Iron Man/);
  assert.deepEqual(bytes(directory), original);
});

test('activation adds no turns, ignores earlier development time, and cannot be reset', t => {
  const directory = fixture(t);
  const activation = new Date('2027-01-01T12:00:00Z');
  advanceFiles(directory, { mode: 'activate', expectedTurn: 0 }, activation);
  let saved = readWorldFiles(directory);
  assert.equal(saved.world.turn, 0);
  assert.equal(saved.world.createdAt, '2026-12-17T00:00:00.000Z');
  assert.equal(saved.world.automationStartedAt, activation.toISOString());
  assert.deepEqual(saved.world.forest, []);
  assert.equal(advanceFiles(directory, { mode: 'automatic' }, activation), 0);
  assert.throws(() => advanceFiles(directory, { mode: 'activate', expectedTurn: 0 }, new Date('2027-01-02T12:00:00Z')), /cannot be reset/);
  assert.equal(advanceFiles(directory, { mode: 'automatic' }, new Date('2027-01-04T12:00:00Z')), 3);
  saved = readWorldFiles(directory);
  assert.equal(saved.world.scheduledTurns, 3);
  assert.equal(readChronicle(saved.world, saved.chronicle).events.filter(event => event.kind === 'planting').length, 1);
});

test('launch day plants Turn 1; the next New York midnight adds exactly Turn 2 despite retries', t => {
  const directory = fixture(t, 'America/New_York');
  advanceFiles(directory, { mode: 'manual', turns: 1, expectedTurn: 0 }, new Date('2026-12-17T20:00:00Z'));
  advanceFiles(directory, { mode: 'activate', expectedTurn: 1 }, new Date('2026-12-17T20:01:00Z'));
  const planted = bytes(directory);
  assert.equal(advanceFiles(directory, { mode: 'automatic' }, new Date('2026-12-18T04:59:59Z')), 0);
  assert.deepEqual(bytes(directory), planted);
  assert.equal(advanceFiles(directory, { mode: 'automatic' }, new Date('2026-12-18T05:07:00Z')), 1);
  const tomorrow = readWorldFiles(directory);
  assert.equal(tomorrow.world.turn, 2);
  assert.equal(tomorrow.world.scheduledTurns, 1);
  assert.deepEqual(tomorrow.world.forest[0], [3, 3]);
  assert.equal(readChronicle(tomorrow.world, tomorrow.chronicle).events.filter(event => event.kind === 'planting').length, 1);
  const days = readChronicle(tomorrow.world, tomorrow.chronicle).days;
  assert.deepEqual(days.map(day => [day.start, day.end, day.manual, day.automatic]), [[0, 1, 1, 0], [1, 2, 0, 1]]);
  assert.match(days[1].text, days[1].events.length === 0 ? /No forest expansion was recorded/ : /1 natural expansions recorded/);
  const recorded = bytes(directory);
  for (const time of ['2026-12-18T05:17:00Z', '2026-12-18T15:00:00Z', '2026-12-19T04:59:59Z']) {
    assert.equal(advanceFiles(directory, { mode: 'automatic' }, new Date(time)), 0);
    assert.deepEqual(bytes(directory), recorded);
  }
});

test('existing turn totals cannot be moved into a different calendar day', t => {
  const directory = fixture(t);
  advanceFiles(directory, { mode: 'manual', turns: 1000, expectedTurn: 0 }, new Date('2026-12-17T12:00:00Z'));
  const before = readWorldFiles(directory);
  const tomorrow = updateChronicle(before.world, before.chronicle, new Date('2026-12-18T12:00:00Z'));
  const shifted = tomorrow
    .replace('Turns: 0 → 1000 (1000 manual, 0 automatic).', 'Turns: 0 → 999 (999 manual, 0 automatic).')
    .replace('Turn: 1000.', 'Turn: 999.')
    .replace('Turns: 1000 → 1000 (0 manual, 0 automatic).', 'Turns: 999 → 1000 (1 manual, 0 automatic).');
  assert.doesNotThrow(() => readChronicle(before.world, shifted));
  assert.throws(() => assertHistoryContinues(before.world, before.chronicle, before.world, shifted), /Iron Man/);
});

test('the real CLI advances a saved world and reports invalid arguments with a nonzero exit', t => {
  const directory = fixture(t);
  mkdirSync(join(directory, 'src'));
  mkdirSync(join(directory, 'scripts'));
  for (const path of ['src/world.ts', 'src/worldcraft.ts', 'src/world-expansion.ts', 'src/elevation.ts', 'src/plate-cycle.ts', 'src/globe.ts', 'src/surface.ts', 'src/history.ts', 'src/simulation.ts', 'src/technical-chronicle.ts', 'src/tectonics.ts', 'src/forest.ts', 'src/random.ts', 'scripts/advance.ts', 'scripts/canonical.ts']) {
    copyFileSync(new URL(`../${path}`, import.meta.url), join(directory, path));
  }
  writeFileSync(join(directory, 'package.json'), '{"type":"module"}');
  git(directory, 'init');
  commitFixture(directory);
  const script = join(directory, 'scripts/advance.ts');
  const result = spawnSync(process.execPath, [script, '1000', '--expect-turn', '0'], { encoding: 'utf8' });
  assert.equal(result.status, 0, result.stderr);
  assert.equal(readWorldFiles(directory).world.turn, 1000);
  const check = spawnSync(process.execPath, [script, '--check'], { encoding: 'utf8' });
  assert.equal(check.status, 0, check.stderr);
  const before = bytes(directory);
  const uncommitted = spawnSync(process.execPath, [script, '1', '--expect-turn', '1000'], { encoding: 'utf8' });
  assert.equal(uncommitted.status, 1);
  assert.match(uncommitted.stderr, /Commit the already saved/);
  assert.deepEqual(bytes(directory), before);
  commitFixture(directory);
  const retry = spawnSync(process.execPath, [script, '1000', '--expect-turn', '0'], { encoding: 'utf8' });
  assert.equal(retry.status, 1);
  assert.match(retry.stderr, /Expected turn 0, found 1000/);
  const refresh = spawnSync(process.execPath, [script, '--chronicle'], { encoding: 'utf8' });
  assert.equal(refresh.status, 0, refresh.stderr);
  assert.deepEqual(bytes(directory), before);
  const invalid = spawnSync(process.execPath, [script, '1e3'], { encoding: 'utf8' });
  assert.equal(invalid.status, 1);
  assert.match(invalid.stderr, /Usage/);
  assert.deepEqual(bytes(directory), before);
});
