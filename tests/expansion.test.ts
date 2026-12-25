/*
 * Plain language:
 * Check that enlarging Clio preserves its old island and history, and that the
 * new barren island moves on its own plate without adding an unrequested turn.
 *
 * Technical role:
 * Use the preserved pre-expansion Git snapshot and disposable file fixtures to
 * test geometry, replay, historical fingerprints, canonical saves and daily retries.
 * No test changes the real saved world or contacts a narration service.
 */
import assert from 'node:assert/strict';
import test from 'node:test';
import { execFileSync } from 'node:child_process';
import { mkdirSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';
import { expandWorld } from '../src/world-expansion.ts';
import { validateWorld } from '../src/world.ts';
import type { World } from '../src/world.ts';
import { countIslands } from '../src/worldcraft.ts';
import { advanceWorld, pendingScheduledTurns } from '../src/simulation.ts';
import { readChronicle, updateChronicle } from '../src/technical-chronicle.ts';
import { factPackets, validatedLiterary } from '../src/literary-chronicle.ts';
import { assertHistoryContinues } from '../scripts/canonical.ts';
import { advanceFiles, readWorldFiles } from '../scripts/advance.ts';
import { runExperiment } from '../scripts/experiment.ts';

// Freeze this real historical input so later canonical turns cannot move the test's goalposts.
const source = '12e3b1da420a7bd435863e6abc0d6012b0f4ccc6';
const directory = resolve(import.meta.dirname, '..');
/** Read a historical fixture without checking it out or changing the current world. */
function historical(path: string): string {
  return execFileSync('git', ['show', `${source}:${path}`], { cwd: directory, encoding: 'utf8' });
}
const before: World = JSON.parse(historical('data/world.json'));
const oldText = historical('CHRONICLE.md');
const at = new Date('2026-12-25T15:00:00.000Z');

/** Prepare a disposable expansion and its explicit, same-turn Chronicle record. */
function expanded() {
  const world = expandWorld(before, at.toISOString());
  const text = updateChronicle(before, oldText, at, undefined, [], { expanded: world });
  return { world, text };
}

test('expansion preserves the full old snapshot and makes a separate, differently shaped barren island', () => {
  const original = structuredClone(before);
  const { world, text } = expanded();
  validateWorld(world); readChronicle(world, text); assertHistoryContinues(before, oldText, world, text);
  assert.deepEqual(before, original);
  assert.deepEqual(world.expansion!.before, before);
  for (const key of ['turn', 'scheduledTurns', 'createdAt', 'lastAdvancedAt', 'calendar', 'automationStartedAt', 'rng', 'forest'] as const) {
    assert.deepEqual(world[key], before[key], key);
  }
  assert.equal(world.grid.length, 28); assert.equal(world.grid[0].length, 48);
  assert.deepEqual(world.grid.slice(0, 14).map(row => row.slice(0, 24)), before.grid);
  assert.equal(world.grid.flat().filter(cell => cell === 1).length, 38);
  assert.equal(countIslands(world), 2);
  const east = world.grid.flatMap((row, r) => row.flatMap((cell, c) => cell && c >= 24 ? [[r, c]] : []));
  assert.equal(east.length, 19);
  assert.equal(new Set(east.map(([r]) => r)).size, 7);
  assert.equal(new Set(before.forest.map(([r]) => r)).size, 6);
  assert.ok(world.forest.every(([, c]) => c < 24));
  assert.ok(world.grid.slice(14).flat().every(cell => cell === 0));
  assert.equal(world.tectonics!.plates.length, 2);
  assert.deepEqual(world.tectonics!.plates.map(plate => plate.direction), [[0, 1], [0, -1]]);
  assert.equal(world.tectonics!.progress, before.tectonics!.progress);
  assert.deepEqual(world.tectonics!.lastStep, []);
  for (const [r, c] of world.forest) assert.equal(world.tectonics!.owners[r][c], 0);
  for (const [r, c] of east) assert.equal(world.tectonics!.owners[r][c], 1);
  assert.equal(pendingScheduledTurns(world, new Date('2026-12-26T05:07:00.000Z')), 1);
});

test('new plates keep the earned movement progress and carry their land toward one another', () => {
  const { world } = expanded();
  const waiting = advanceWorld(world, 13);
  assert.deepEqual(waiting.world.grid, world.grid);
  assert.deepEqual(waiting.plateEvents, []);
  const moved = advanceWorld(waiting.world, 1);
  validateWorld(moved.world);
  assert.deepEqual(moved.plateEvents, [
    { turn: 323, plate: 0, outcome: 'moved' }, { turn: 323, plate: 1, outcome: 'moved' },
  ]);
  assert.deepEqual(moved.world.forest, world.forest.map(([r, c]) => [r, c + 1]));
  assert.deepEqual(moved.world.rng, world.rng);
  assert.deepEqual(moved.events, []);
  assert.equal(moved.world.grid[2][34], 1);
  assert.equal(moved.world.grid[2][35], 0);
  let individual = structuredClone(world);
  for (let turn = 0; turn < 400; turn++) individual = advanceWorld(individual, 1).world;
  const batch = advanceWorld(world, 400).world;
  assert.deepEqual(individual, batch);
  assert.equal(batch.grid.flat().filter(cell => cell === 1).length, 38);
  assert.ok(batch.tectonics!.lastStep.every(event => event.outcome === 'blocked-collision'));
  assert.deepEqual(batch.expansion, world.expansion);
  assert.doesNotThrow(() => runExperiment(world, 40, 12345));
  assert.deepEqual(world.expansion!.before, before);
});

test('expansion and later motion retain every old literary source, including the failed Day 7 packet', async () => {
  const { world, text } = expanded();
  const original = await factPackets(before, oldText);
  const packets = await factPackets(world, text);
  for (const packet of original.filter(packet => packet.complete)) assert.deepEqual(packets[packet.day], packet);
  const literary = historical('LITERARY_CHRONICLE.md');
  assert.deepEqual(await validatedLiterary(literary, packets), await validatedLiterary(literary, original));
  const attempts = JSON.parse(historical('data/narration-state.json')).attempts;
  const failed = attempts.find((attempt: { packet: { day: number } }) => attempt.packet.day === 7);
  assert.deepEqual(packets[7], failed.packet);
  const intervention = packets[8];
  assert.equal(intervention.version, 3);
  assert.equal(intervention.geography.plate_count, 2);
  assert.equal(intervention.geography.land_cells, 38);
  assert.equal(intervention.forest_before, 19); assert.equal(intervention.forest_after, 19);
  assert.equal(intervention.events.length, 1);
  assert.equal(intervention.events[0].kind, 'world-expansion');
  assert.equal(intervention.events[0].added_land_barren, true);
  const tomorrow = new Date(at.getTime() + 86_400_000);
  const moved = advanceWorld(world, 40);
  moved.world.lastAdvancedAt = tomorrow.toISOString();
  const movedText = updateChronicle(world, text, tomorrow, { mode: 'manual', turns: 40 }, moved.events, { plateEvents: moved.plateEvents });
  assertHistoryContinues(world, text, moved.world, movedText);
  const after = await factPackets(moved.world, movedText);
  for (const packet of original.filter(packet => packet.complete)) assert.deepEqual(after[packet.day], packet);
  const closedOnly = await factPackets(world, updateChronicle(world, text, tomorrow));
  assert.deepEqual(after[8], closedOnly[8]);
  assert.deepEqual(await validatedLiterary(literary, after), await validatedLiterary(literary, original));
});

test('expansion rejects repeat interventions, altered history, altered directions and added life', () => {
  const { world, text } = expanded();
  assert.throws(() => expandWorld(world, at.toISOString()), /once/);
  assert.throws(() => expandWorld(before, before.createdAt), /precede/);
  const changes: ((value: World) => void)[] = [
    value => { delete value.expansion; },
    value => { value.expansion!.before.turn--; },
    value => { value.expansion!.before.rng.state++; },
    value => { value.tectonics!.plates[0].direction = [0, -1]; },
    value => { value.tectonics!.progress = 0; },
    value => { value.grid[27][47] = 1; },
    value => { value.forest.push([2, 35]); },
  ];
  for (const change of changes) {
    const altered = structuredClone(world); change(altered);
    assert.throws(() => { validateWorld(altered); assertHistoryContinues(before, oldText, altered, text); });
  }
  assert.throws(() => readChronicle(world, text.replace(/^World expanded:.*\n/m, '')), /expansion/);
  const extraTurn = advanceWorld(world, 1).world;
  const extraText = updateChronicle(world, text, at, { mode: 'manual', turns: 1 });
  assert.throws(() => assertHistoryContinues(before, oldText, extraTurn, extraText), /Iron Man/);
});

test('the canonical expansion save is committed before further work and daily retries still add one turn', t => {
  const temporary = mkdtempSync(join(tmpdir(), 'clio-expansion-'));
  t.after(() => {
    assert.ok(resolve(temporary).startsWith(join(resolve(tmpdir()), 'clio-expansion-')));
    rmSync(temporary, { recursive: true, force: true });
  });
  mkdirSync(join(temporary, 'data'));
  writeFileSync(join(temporary, 'data/world.json'), JSON.stringify(before));
  writeFileSync(join(temporary, 'CHRONICLE.md'), oldText);
  const git = (...args: string[]) => execFileSync('git', ['-c', 'user.name=Clio tests', '-c', 'user.email=clio-tests@example.invalid', ...args], { cwd: temporary, stdio: 'pipe' });
  const commit = () => { git('add', '.'); git('commit', '-m', 'Save isolated expansion result'); };
  git('init'); commit();
  assert.throws(() => advanceFiles(temporary, { mode: 'expand', expectedTurn: 308 }, at, { canonical: true }), /Expected turn/);
  assert.equal(advanceFiles(temporary, { mode: 'expand', expectedTurn: 309 }, at, { canonical: true }), 0);
  assert.equal(readWorldFiles(temporary).world.turn, 309);
  assert.throws(() => advanceFiles(temporary, { mode: 'manual', turns: 1, expectedTurn: 309 }, at, { canonical: true }), /Commit the already saved/);
  commit();
  assert.throws(() => advanceFiles(temporary, { mode: 'expand', expectedTurn: 309 }, at, { canonical: true }), /once/);
  const tomorrow = new Date(at.getTime() + 86_400_000);
  assert.equal(advanceFiles(temporary, { mode: 'automatic' }, tomorrow, { canonical: true }), 1); commit();
  const result = readWorldFiles(temporary);
  assert.equal(result.world.turn, 310);
  assert.equal(result.world.forest.length, 19);
  assert.equal(advanceFiles(temporary, { mode: 'automatic' }, tomorrow, { canonical: true }), 0);
  assert.deepEqual(readWorldFiles(temporary), result);
});
