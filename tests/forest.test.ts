/*
 * Plain language:
 * Check planting, frontier growth, reproducible randomness and isolated trials
 * without moving the canonical universe forward.
 *
 * Technical role:
 * Node tests use copied worlds, fixed seeds and small adjacency examples. Compare
 * batched and single-turn results, validate migration and inspect experiment CLI
 * output. Canonical files are read before and after, never written by these tests.
 */
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import test from 'node:test';
import { FIRST_FOREST_TILE, FOUNDING_SEED, migrateDayZero, validateWorld } from '../src/world.ts';
import type { Coordinate, World, WorldEvent } from '../src/world.ts';
import { forestFrontier } from '../src/forest.ts';
import { nextRandom } from '../src/random.ts';
import { advanceWorld } from '../src/simulation.ts';
import { runExperiment } from '../scripts/experiment.ts';

const saved = JSON.parse(readFileSync(new URL('../data/world.json', import.meta.url), 'utf8'));
const initial: World = { ...(saved.tectonics?.origin ?? saved), turn: 0, scheduledTurns: 0, lastAdvancedAt: null, automationStartedAt: null,
  forest: [], rng: { seed: FOUNDING_SEED, state: FOUNDING_SEED } };

test('Turn 0 is lifeless; Turn 1 plants exactly once on deliberate land without growth or random draws', () => {
  assert.deepEqual(advanceWorld(initial, 0).world.forest, []);
  const before = structuredClone(initial);
  const planted = advanceWorld(initial, 1);
  assert.deepEqual(planted.world.forest, [FIRST_FOREST_TILE]);
  assert.equal(planted.world.grid[3][3], 1);
  assert.deepEqual(planted.world.rng, initial.rng);
  assert.deepEqual(planted.events, [{ kind: 'planting', turn: 1, at: [3, 3] }]);
  assert.deepEqual(initial, before);
  const later = advanceWorld(planted.world, 1000);
  assert.ok(later.events.every(event => event.kind === 'growth' && event.turn > 1));
});

test('frontier excludes water, occupied cells and diagonal-only contact; candidates are unique', () => {
  const frontier = forestFrontier({ grid: [[1, 0, 1], [1, 1, 1], [1, 1, 1]], forest: [[1, 1]] });
  assert.deepEqual(frontier, [[2, 1], [1, 0], [1, 2]]);
  const shared = forestFrontier({ grid: [[1, 1], [1, 1]], forest: [[0, 1], [1, 0]] });
  assert.deepEqual(shared, [[1, 1], [0, 0]]);
  assert.equal(new Set(shared.map(at => at.join(','))).size, shared.length);
  assert.deepEqual(forestFrontier({ grid: [[1, 0], [0, 1]], forest: [[0, 0]] }), []);
});

test('every recorded expansion adds at most one new cardinal land neighbor per turn and occupancy never decreases', () => {
  let world = advanceWorld(initial, 1).world;
  for (let turn = 2; turn <= 200; turn++) {
    const before = structuredClone(world);
    const frontier = forestFrontier(before);
    const next = advanceWorld(world, 1);
    assert.ok(next.events.length <= 1);
    assert.equal(next.world.forest.length - before.forest.length, next.events.length);
    assert.deepEqual(next.world.forest.slice(0, before.forest.length), before.forest);
    for (const event of next.events) {
      assert.ok(frontier.some(at => at.join(',') === event.at.join(',')));
      assert.equal(next.world.grid[event.at[0]][event.at[1]], 1);
    }
    assert.equal(new Set(next.world.forest.map(at => at.join(','))).size, next.world.forest.length);
    world = next.world;
  }
});

test('the completed northwestern island stops at eight forest tiles and consumes no more random draws', () => {
  const full = advanceWorld(initial, 1000);
  assert.equal(full.world.forest.length, 8);
  assert.deepEqual(forestFrontier(full.world), []);
  const later = advanceWorld(full.world, 1000);
  assert.deepEqual(later.events, []);
  assert.deepEqual(later.world.forest, full.world.forest);
  assert.deepEqual(later.world.rng, full.world.rng);
});

test('1,000 turns in one batch equal 1,000 individual turns, including event order and RNG state', () => {
  const batch = advanceWorld(initial, 1000);
  let world = structuredClone(initial);
  const events: WorldEvent[] = [];
  for (let turn = 0; turn < 1000; turn++) {
    const result = advanceWorld(world, 1);
    world = result.world;
    events.push(...result.events);
  }
  assert.deepEqual({ world, events }, batch);
  assert.equal(events.filter(event => event.kind === 'planting').length, 1);
});

test('the xorshift32 sequence is stable and rejects the absorbing zero seed', () => {
  let state = 1;
  for (const expected of [270369, 67634689, 2647435461]) {
    const draw = nextRandom(state);
    assert.equal(draw.state, expected);
    assert.ok(draw.value >= 0 && draw.value < 1);
    state = draw.state;
  }
  for (const invalid of [0, -1, 0.5, 0x1_0000_0000, NaN]) assert.throws(() => nextRandom(invalid));
});

test('experiments repeat exactly for the same seed and can differ for other seeds without mutating their input', () => {
  const before = structuredClone(initial);
  const first = runExperiment(initial, 50, 1);
  assert.deepEqual(runExperiment(initial, 50, 1), first);
  assert.notDeepEqual(runExperiment(initial, 50, 12345).events, first.events);
  assert.deepEqual(initial, before);
  assert.equal(first.summary.resultingTurn, 50);
  assert.equal(first.summary.forestTiles, first.world.forest.length);
});

test('the real experiment CLI never changes either canonical file', () => {
  const paths = ['../data/world.json', '../CHRONICLE.md'].map(path => new URL(path, import.meta.url));
  const before = paths.map(path => readFileSync(path));
  const script = new URL('../scripts/experiment.ts', import.meta.url);
  const result = spawnSync(process.execPath, [fileURLToPath(script), '1000', '--seed', '42'], { encoding: 'utf8' });
  assert.equal(result.status, 0, result.stderr);
  const summary = JSON.parse(result.stdout);
  assert.equal(summary.experiment, true);
  assert.equal(summary.resultingTurn, saved.turn + 1000);
  assert.ok(summary.forestTiles > 0);
  assert.deepEqual(paths.map(path => readFileSync(path)), before);
});

test('world validation rejects impossible forest occupancy and broken random state', () => {
  const planted = advanceWorld(initial, 1).world;
  for (const forest of [[[0, 0]], [[3, 3], [3, 3]], [], [[3, 3], [-1, 3]]] as Coordinate[][]) {
    assert.throws(() => validateWorld({ ...planted, forest }));
  }
  assert.throws(() => validateWorld({ ...initial, forest: [[3, 3]] }));
  assert.throws(() => validateWorld({ ...initial, rng: { seed: 0, state: 1 } }));
  assert.throws(() => validateWorld({ ...initial, rng: { seed: 1, state: 2 } }));
});

test('explicit Day Zero migration preserves founding/map/counters and never resets an advanced world', () => {
  const legacy = JSON.parse(JSON.stringify(initial));
  legacy.version = 1;
  delete legacy.forest; delete legacy.rng; delete legacy.automationStartedAt;
  const before = structuredClone(legacy);
  const migrated = migrateDayZero(legacy);
  assert.equal(migrated.version, 2);
  assert.equal(migrated.turn, 0);
  assert.equal(migrated.createdAt, legacy.createdAt);
  assert.deepEqual(migrated.grid, legacy.grid);
  assert.deepEqual(migrated.forest, []);
  assert.deepEqual(migrated.rng, { seed: FOUNDING_SEED, state: FOUNDING_SEED });
  assert.deepEqual(legacy, before);
  assert.deepEqual(migrateDayZero(migrated), migrated);
  assert.throws(() => migrateDayZero({ ...legacy, turn: 10 }), /Review existing history/);
});
