/*
 * Plain language:
 * Travel around disposable globes, meet across map seams, and keep the real
 * world's past intact. Pole tests ensure north never teleports to south.
 *
 * Technical role:
 * Pin the version-6 Turn 603 fixture; test prospective activation, graph
 * neighbors, transport, collisions, historical replay, narration and retries.
 * Synthetic maps isolate geometry. No real world writes or narration calls.
 */
import test from 'node:test';
import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';
import type { Cell, Coordinate, World } from '../src/world.ts';
import { validateWorld } from '../src/world.ts';
import { GLOBE_MODEL, surfaceCoordinate, surfaceNeighbors, surfaceDistance } from '../src/surface.ts';
import { enableGlobe, updateGlobe } from '../src/globe.ts';
import { updatePlateCycle } from '../src/plate-cycle.ts';
import { movePlates } from '../src/tectonics.ts';
import { raiseCollisionBoundary } from '../src/elevation.ts';
import { forestFrontier } from '../src/forest.ts';
import { countIslands } from '../src/worldcraft.ts';
import { advanceWorld } from '../src/simulation.ts';
import { readChronicle, updateChronicle } from '../src/technical-chronicle.ts';
import { factPackets, validatedLiterary } from '../src/literary-chronicle.ts';
import { assertHistoryContinues } from '../scripts/canonical.ts';
import { readWorldFiles, advanceFiles } from '../scripts/advance.ts';
import { runExperiment } from '../scripts/experiment.ts';
import { narratorConfig, requestCostCeiling } from '../scripts/openai-narrator.ts';

const directory = resolve(import.meta.dirname, '..');
const source = '4aa4a05766527807cf66a0ce4c953b944db50d6b';
const at = new Date('2026-12-27T23:00:00.000Z');
/** Read the fixed saved predecessor without checking out or replacing files. */
function historical(path: string): string {
  return execFileSync('git', ['show', `${source}:${path}`], { cwd: directory, encoding: 'utf8' });
}
const before: World = JSON.parse(historical('data/world.json'));
const oldText = historical('CHRONICLE.md');

/** Prepare a new law at the same turn on an isolated copy. */
function activated() {
  const world = enableGlobe(before, at.toISOString());
  const text = updateChronicle(before, oldText, at, undefined, [], { globed: world });
  validateWorld(world); assertHistoryContinues(before, oldText, world, text);
  return { world, text };
}

/** Advance a disposable pair and verify its complete recorded continuity. */
function advance(pair: { world: World; text: string }, turns: number, day: number) {
  const now = new Date(at.getTime() + day * 86_400_000);
  const result = advanceWorld(pair.world, turns);
  if (turns) result.world.lastAdvancedAt = now.toISOString();
  const text = updateChronicle(pair.world, pair.text, now, { mode: 'manual', turns }, result.events, result);
  validateWorld(result.world); assertHistoryContinues(pair.world, pair.text, result.world, text);
  return { world: result.world, text };
}

/** Make a small geometry fixture; use movement helpers directly, not canonical validation. */
function small(width: number, lands: Coordinate[], directions: Coordinate[] = [[0, -1], [0, 1]]) {
  const world = enableGlobe(before, at.toISOString());
  world.grid = Array.from({ length: 4 }, () => Array<Cell>(width).fill(0));
  world.tectonics!.owners = world.grid.map(row => row.map((_, c) => c < width / 2 ? 0 : 1));
  world.elevation!.heights = world.grid.map(row => row.map(() => 0));
  lands.forEach(([r, c], id) => { world.grid[r][c] = 1; world.tectonics!.owners[r][c] = id; world.elevation!.heights[r][c] = 2; });
  world.forest = structuredClone(lands);
  world.tectonics!.plates.forEach((plate, id) => { plate.direction = [...directions[id]]; });
  return world;
}

/** Run a real movement step in a small helper fixture without adding a biological draw. */
function step(world: World) {
  world.turn += 20; world.tectonics!.progress = 19;
  const events = movePlates(world);
  const raised = raiseCollisionBoundary(world, events);
  const changed = updateGlobe(world, events);
  return { events, raised, changed };
}

test('longitude and pole neighbors are reciprocal, preserve old boundaries, and have correct shortest distances', () => {
  const grid = Array.from({ length: 4 }, () => Array<Cell>(8).fill(0));
  const globe: import('../src/surface.ts').SurfaceMap = { grid, globe: { model: GLOBE_MODEL } };
  assert.equal(surfaceCoordinate({ grid }, [0, -1]), null);
  assert.deepEqual(surfaceNeighbors(globe, [0, 0]), [[0, 4], [1, 0], [0, 7], [0, 1]]);
  assert.deepEqual(surfaceCoordinate(globe, [4, 1]), [3, 5]);
  assert.deepEqual(surfaceCoordinate(globe, [-1, 1]), [0, 5]);
  assert.deepEqual(surfaceCoordinate(globe, [8, 1]), [0, 1]);
  for (let r = 0; r < 4; r++) for (let c = 0; c < 8; c++) {
    const start: Coordinate = [r, c];
    const queue: Coordinate[] = [start], distances = new Map([[start.join(','), 0]]);
    for (let i = 0; i < queue.length; i++) for (const next of surfaceNeighbors(globe, queue[i])) {
      assert.ok(surfaceNeighbors(globe, next).some(at => at.join(',') === queue[i].join(',')));
      if (!distances.has(next.join(','))) { distances.set(next.join(','), distances.get(queue[i].join(','))! + 1); queue.push(next); }
    }
    for (const finish of queue) assert.equal(surfaceDistance(globe, start, finish), distances.get(finish.join(',')));
  }
});

test('island counting and forest frontiers join longitude and each pole, never north directly to south', () => {
  const world = small(8, [[1, 0], [1, 7]]);
  world.forest = [[1, 0]];
  assert.equal(countIslands(world), 1); assert.equal(countIslands({ grid: world.grid }), 2);
  assert.deepEqual(forestFrontier(world), [[1, 7]]);
  const north = small(8, [[0, 0], [0, 4]]); north.forest = [[0, 0]];
  assert.equal(countIslands(north), 1); assert.deepEqual(forestFrontier(north), [[0, 4]]);
  const poles = small(8, [[0, 0], [3, 0]]); poles.forest = [[0, 0]];
  assert.equal(countIslands(poles), 2); assert.deepEqual(forestFrontier(poles), []);
  const polarCollision = small(4, [[0, 0], [0, 2]]);
  assert.equal(step(polarCollision).raised[0].cells.length, 2);
});

test('activation preserves exact prior state and headings, freezes the old cycle, and does not add turns or RNG', () => {
  const active = activated();
  const { version, globe, ...current } = active.world;
  const { version: oldVersion, ...previous } = before;
  assert.equal(oldVersion, 6); assert.equal(version, 7); assert.deepEqual(current, previous);
  assert.deepEqual(globe!.before, before); assert.equal(globe!.collisionSteps, 0); assert.equal(globe!.lastChange, null);
  assert.throws(() => enableGlobe(active.world, at.toISOString()), /once/);
  assert.throws(() => enableGlobe(before, before.createdAt), /timestamp/);
  const frame = readChronicle(active.world, active.text, true).frames;
  assert.equal(frame.at(-1)!.kind, 'globe'); assert.equal(frame.at(-1)!.map.turn, 603); assert.equal(frame.at(-2)!.map.globe, undefined);
  const outward = advanceWorld(active.world, 180);
  assert.equal(outward.world.turn, 783); assert.deepEqual(outward.globeEvents, []); assert.deepEqual(outward.cycleEvents, []);
  assert.deepEqual(outward.world.tectonics!.plates, before.tectonics!.plates);
  assert.deepEqual(outward.world.cycle, before.cycle);
  assert.doesNotThrow(() => runExperiment(active.world, 80, 12345));
});

test('a complete circuit carries land, forest and heights through both seams without loss, duplication or random draws', () => {
  const world = small(8, [[1, 0], [2, 4]]);
  world.elevation!.heights[1][0] = 3;
  const rng = structuredClone(world.rng), original = structuredClone(world);
  const first = step(world);
  assert.deepEqual(first.events[0], { turn: 623, plate: 0, outcome: 'moved', direction: [0, -1], wrappedLand: 1 });
  assert.deepEqual(world.forest, [[1, 7], [2, 5]]); assert.equal(world.elevation!.heights[1][7], 3);
  let crossings = first.events.reduce((sum, event) => sum + (event.wrappedLand ?? 0), 0);
  for (let i = 1; i < 8; i++) {
    const result = step(world); assert.ok(result.events.every(event => event.outcome === 'moved')); assert.deepEqual(result.changed, []);
    crossings += result.events.reduce((sum, event) => sum + (event.wrappedLand ?? 0), 0);
  }
  assert.equal(crossings, 2); assert.deepEqual(world.grid, original.grid); assert.deepEqual(world.forest, original.forest);
  assert.deepEqual(world.elevation!.heights, original.elevation!.heights); assert.deepEqual(world.rng, rng);
  for (const [r, c] of world.forest) assert.equal(world.tectonics!.owners[r][c], original.tectonics!.owners[r][c]);
  world.tectonics!.plates[0].direction = [-1, 0];
  assert.throws(() => movePlates(world), /meridional/);
});

test('seam collisions raise touching land and reverse after the third step, with no extra movement', () => {
  const world = small(8, [[1, 0], [1, 7]]);
  const first = step(world); assert.ok(first.events.every(event => event.outcome === 'blocked-collision'));
  assert.equal(first.raised[0].cells.length, 2); assert.equal(world.globe!.collisionSteps, 1);
  assert.deepEqual(updateGlobe(world, []), []); assert.equal(world.globe!.collisionSteps, 1);
  step(world); const third = step(world);
  assert.equal(third.changed.length, 1); assert.deepEqual(world.forest, [[1, 0], [1, 7]]);
  assert.deepEqual(third.events.map(event => event.direction), [[0, -1], [0, 1]]);
  assert.deepEqual(world.tectonics!.plates.map(plate => plate.direction), [[0, 1], [0, -1]]);
  assert.deepEqual(updatePlateCycle(world, third.events), []);
  assert.ok(step(world).events.every(event => event.outcome === 'moved'));
  assert.deepEqual(world.forest, [[1, 1], [1, 6]]);
});

test('shared-target collisions over the last water square reverse instead of trapping the plates', () => {
  const world = small(8, [[1, 1], [1, 3]], [[0, 1], [0, -1]]);
  for (let i = 0; i < 3; i++) {
    const result = step(world); assert.ok(result.events.every(event => event.outcome === 'blocked-collision'));
    assert.deepEqual(result.raised, []); assert.equal(result.changed.length, i === 2 ? 1 : 0);
  }
  assert.ok(step(world).events.every(event => event.outcome === 'moved'));
  assert.deepEqual(world.forest, [[1, 0], [1, 4]]);
  assert.throws(() => updateGlobe(world, [{ turn: world.turn - 1, plate: 0, outcome: 'moved' }]), /completed step/);
});

test('the real pair crosses the seam and repeatedly reverses at actual collisions, with reproducible batches', () => {
  const { world } = activated();
  const long = advanceWorld(world, 1600);
  assert.deepEqual(long.globeEvents!.map(event => event.turn), [1003, 1423, 1843]);
  assert.equal(long.plateEvents!.find(event => event.wrappedLand)!.turn, 923);
  assert.ok(long.plateEvents!.every(event => event.outcome !== 'blocked-edge'));
  assert.deepEqual(long.cycleEvents, []); assert.deepEqual(long.world.cycle, before.cycle);
  assert.equal(long.world.grid.flat().filter(Boolean).length, 38); assert.equal(long.world.forest.length, 38);
  assert.deepEqual(long.world.globe!.before, before); validateWorld(long.world);
  let repeated = world;
  for (let i = 0; i < 10; i++) repeated = JSON.parse(JSON.stringify(advanceWorld(repeated, 20).world));
  assert.deepEqual(repeated, advanceWorld(world, 200).world);
  const swapped = small(8, [[1, 0], [2, 4]]), ordered = structuredClone(swapped);
  swapped.tectonics!.plates.reverse(); step(swapped); step(ordered);
  assert.deepEqual(swapped.grid, ordered.grid); assert.deepEqual(swapped.tectonics!.owners, ordered.tectonics!.owners);
});

test('replay and narration preserve all old sources, record wrapping, and reject altered history', async () => {
  const active = activated();
  const closed = advance(active, 0, 1);
  const packets = await factPackets(closed.world, closed.text);
  const original = await factPackets(before, oldText);
  for (const packet of original.filter(packet => packet.complete)) assert.deepEqual(packets[packet.day], packet);
  const literary = historical('LITERARY_CHRONICLE.md');
  assert.deepEqual(await validatedLiterary(literary, packets), await validatedLiterary(literary, original));
  const day = packets[10]; assert.equal(day.version, 6); assert.equal(day.complete, true);
  assert.equal(day.geography.longitude_wrap, true); assert.equal(day.geography.cycle_phase_after, undefined);
  const skill = readFileSync(join(directory, 'skills/clio-chronicler/SKILL.md'), 'utf8');
  assert.ok(requestCostCeiling(day, skill, narratorConfig({})) <= 1);
  const crossing = advance(closed, 320, 1);
  const later = advance(crossing, 80, 2);
  const future = await factPackets(later.world, later.text);
  assert.deepEqual(future[10], day);
  assert.ok(future[11].events.some(event => event.wrapped_land_cells === 1));
  assert.ok(future[12].events.some(event => event.kind === 'globe-reversal'));
  assert.equal(readChronicle(later.world, later.text, true).frames.at(-1)!.map.globe!.lastChange!.turn, 1003);
  const altered = structuredClone(active.world); altered.globe!.collisionSteps = 1;
  assert.throws(() => readChronicle(altered, active.text), /Geography/);
  const changedPast = structuredClone(active.world); changedPast.globe!.before.rng.state++;
  assert.throws(() => assertHistoryContinues(before, oldText, changedPast, active.text), /Iron Man/);
  assert.throws(() => readChronicle(active.world, active.text.replace(/^Globe activated:.*\n/m, '')), /Globe/);
  assert.throws(() => readChronicle(later.world, later.text.replace(/^Globe directions:.*\n/m, '')), /Globe/);
  assert.throws(() => readChronicle(later.world, later.text.replace('1 land cells crossed the longitude seam.', '2 land cells crossed the longitude seam.')), /Tectonic/);
  const badCycle = structuredClone(active.world); badCycle.cycle!.outwardSteps++;
  assert.throws(() => validateWorld(badCycle), /retired cycle/);
});

test('canonical globe activation is same-turn, must be committed, and keeps daily retries idempotent', t => {
  const temporary = mkdtempSync(join(tmpdir(), 'clio-globe-'));
  t.after(() => { assert.ok(resolve(temporary).startsWith(join(resolve(tmpdir()), 'clio-globe-'))); rmSync(temporary, { recursive: true, force: true }); });
  mkdirSync(join(temporary, 'data'));
  writeFileSync(join(temporary, 'data/world.json'), JSON.stringify(before)); writeFileSync(join(temporary, 'CHRONICLE.md'), oldText);
  const git = (...args: string[]) => execFileSync('git', ['-c', 'user.name=Clio tests', '-c', 'user.email=clio-tests@example.invalid', ...args], { cwd: temporary, stdio: 'pipe' });
  const commit = () => { git('add', '.'); git('commit', '-m', 'Save isolated globe result'); };
  git('init'); commit();
  assert.throws(() => advanceFiles(temporary, { mode: 'globe', expectedTurn: 602 }, at, { canonical: true }), /Expected turn/);
  assert.equal(advanceFiles(temporary, { mode: 'globe', expectedTurn: 603 }, at, { canonical: true }), 0);
  assert.throws(() => advanceFiles(temporary, { mode: 'automatic' }, at, { canonical: true }), /Commit the already saved/);
  commit();
  assert.throws(() => advanceFiles(temporary, { mode: 'globe', expectedTurn: 603 }, at, { canonical: true }), /once/);
  const tomorrow = new Date('2026-12-28T05:07:00.000Z');
  assert.equal(advanceFiles(temporary, { mode: 'automatic' }, tomorrow, { canonical: true }), 1); commit();
  const result = readWorldFiles(temporary); assert.equal(result.world.turn, 604); assert.equal(result.world.scheduledTurns, 11);
  assert.equal(advanceFiles(temporary, { mode: 'automatic' }, tomorrow, { canonical: true }), 0);
  assert.deepEqual(readWorldFiles(temporary), result);
});
