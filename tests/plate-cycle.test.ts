/*
 * Plain language:
 * Watch disposable worlds collide, separate and meet again while keeping their
 * land, forests, mountains and earlier stories. The real world never advances.
 *
 * Technical role:
 * Use a fixed version-5 Git fixture for prospective activation, replay, direction
 * provenance, narration bounds and isolated canonical saves. Small synthetic
 * maps cover edge handling and non-contact encounters. No narration API calls.
 */
import assert from 'node:assert/strict';
import test from 'node:test';
import { execFileSync } from 'node:child_process';
import { mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';
import { enablePlateCycle, updatePlateCycle, cycleDirections } from '../src/plate-cycle.ts';
import { movePlates } from '../src/tectonics.ts';
import { validateWorld } from '../src/world.ts';
import type { World } from '../src/world.ts';
import { advanceWorld } from '../src/simulation.ts';
import { countIslands } from '../src/worldcraft.ts';
import { readChronicle, updateChronicle } from '../src/technical-chronicle.ts';
import { factPackets, validatedLiterary, validateNarration } from '../src/literary-chronicle.ts';
import { assertHistoryContinues } from '../scripts/canonical.ts';
import { advanceFiles, readWorldFiles } from '../scripts/advance.ts';
import { runExperiment } from '../scripts/experiment.ts';
import { narratorConfig, requestCostCeiling } from '../scripts/openai-narrator.ts';

const directory = resolve(import.meta.dirname, '..');
const source = '0c504582dadc25b48a333de4dcab8a20f044c7d4';
/** Read a fixed historical input without checking out or replacing any saved world. */
function historical(path: string): string {
  return execFileSync('git', ['show', `${source}:${path}`], { cwd: directory, encoding: 'utf8' });
}
const before: World = JSON.parse(historical('data/world.json'));
const oldText = historical('CHRONICLE.md');
const at = new Date('2026-12-27T15:00:00.000Z');

/** Prepare a prospective cycle and its same-turn activation record on a copy. */
function activated() {
  const world = enablePlateCycle(before, at.toISOString());
  const text = updateChronicle(before, oldText, at, undefined, [], { cycled: world });
  validateWorld(world); assertHistoryContinues(before, oldText, world, text);
  return { world, text };
}

/** Advance a disposable pair to a target turn and verify its complete saved history. */
function advance(pair: { world: World; text: string }, target: number, day = 0) {
  const date = new Date(at.getTime() + day * 86_400_000);
  const result = advanceWorld(pair.world, target - pair.world.turn);
  result.world.lastAdvancedAt = date.toISOString();
  const text = updateChronicle(pair.world, pair.text, date, { mode: 'manual', turns: target - pair.world.turn }, result.events, result);
  validateWorld(result.world); assertHistoryContinues(pair.world, pair.text, result.world, text);
  return { world: result.world, text };
}

test('cycle activation preserves its exact predecessor and does not count old collisions or add a turn', () => {
  const untouched = structuredClone(before);
  const { world, text } = activated();
  const { version, cycle, ...rest } = world;
  const { version: oldVersion, ...oldRest } = before;
  assert.equal(oldVersion, 5); assert.equal(version, 6); assert.deepEqual(rest, oldRest);
  assert.deepEqual(cycle!.before, before); assert.equal(cycle!.collisionSteps, 0); assert.equal(cycle!.outwardSteps, 0);
  assert.equal(cycle!.lastChange, null); assert.deepEqual(before, untouched);
  const frames = readChronicle(world, text, true).frames;
  assert.equal(frames.at(-1)!.kind, 'cycle'); assert.equal(frames.at(-1)!.map.turn, 540);
  assert.equal(frames.at(-2)!.map.cycle, undefined);
  assert.equal(advanceWorld(world, 2).world.cycle!.collisionSteps, 0);
  assert.equal(advanceWorld(world, 3).world.cycle!.collisionSteps, 1);
  assert.throws(() => enablePlateCycle(world, at.toISOString()), /once/);
  assert.throws(() => enablePlateCycle(before, before.createdAt), /timestamp/);
  assert.doesNotThrow(() => runExperiment(world, 100, 12345));
  assert.deepEqual(world.cycle!.before, before);
});

test('three touching blocked steps reverse directions after the step, with no extra motion or random draws', () => {
  const active = activated();
  const two = advance(active, 563);
  assert.equal(two.world.cycle!.collisionSteps, 2); assert.equal(two.world.cycle!.phase, 'converging');
  const reversed = advance(two, 583);
  assert.equal(reversed.world.cycle!.phase, 'separating'); assert.equal(reversed.world.cycle!.collisionSteps, 0);
  assert.deepEqual(reversed.world.tectonics!.plates.map(plate => plate.direction), cycleDirections('separating'));
  assert.deepEqual(reversed.world.grid, before.grid);
  assert.equal(countIslands(reversed.world), 1);
  assert.equal(reversed.world.cycle!.lastChange!.turn, 583);
  assert.deepEqual(reversed.world.tectonics!.lastStep.map(event => event.direction), cycleDirections('converging'));
  const oldRules = advanceWorld(before, 43).world;
  assert.deepEqual(reversed.world.forest, oldRules.forest); assert.deepEqual(reversed.world.rng, oldRules.rng);
  assert.deepEqual(reversed.world.elevation, oldRules.elevation);
  const waiting = advance(reversed, 602);
  assert.deepEqual(waiting.world.grid, reversed.world.grid); assert.equal(waiting.world.cycle!.outwardSteps, 0);
  const separated = advance(waiting, 603);
  assert.equal(countIslands(separated.world), 2); assert.equal(separated.world.cycle!.outwardSteps, 1);
  assert.deepEqual(separated.world.tectonics!.lastStep.map(event => event.direction), cycleDirections('separating'));
  for (const [r, row] of waiting.world.grid.entries()) for (const [c, cell] of row.entries()) if (cell) {
    const owner = waiting.world.tectonics!.owners[r][c];
    assert.equal(separated.world.elevation!.heights[r][c + (owner === 0 ? -1 : 1)], waiting.world.elevation!.heights[r][c]);
  }
  assert.deepEqual(separated.world.forest.slice(0, waiting.world.forest.length), waiting.world.forest.map(([r, c]) =>
    [r, c + (waiting.world.tectonics!.owners[r][c] === 0 ? -1 : 1)]));
});

test('ten outward steps turn inward, the land rejoins, and subsequent cycles preserve all terrain', () => {
  const active = activated();
  const outward = advance(active, 763);
  assert.equal(outward.world.cycle!.outwardSteps, 9); assert.equal(outward.world.cycle!.phase, 'separating');
  const inward = advance(outward, 783);
  assert.equal(inward.world.cycle!.phase, 'converging'); assert.equal(inward.world.cycle!.outwardSteps, 0);
  assert.equal(inward.world.cycle!.lastChange!.reason, 'ten-outward-steps');
  assert.deepEqual(inward.world.tectonics!.lastStep.map(event => event.direction), cycleDirections('separating'));
  assert.equal(countIslands(inward.world), 2);
  assert.deepEqual(advanceWorld(inward.world, 19).world.grid, inward.world.grid);
  const joined = advance(inward, 983);
  assert.equal(countIslands(joined.world), 1); assert.deepEqual(joined.world.grid, before.grid);
  const repeated = advance(joined, 1043);
  assert.equal(repeated.world.cycle!.phase, 'separating');
  assert.deepEqual(readChronicle(repeated.world, repeated.text).cycleEvents.map(event => [event.turn, event.phase]),
    [[583, 'separating'], [783, 'converging'], [1043, 'separating']]);
  assert.equal(repeated.world.grid.flat().filter(cell => cell === 1).length, 38);
  assert.equal(repeated.world.elevation!.heights.flat().filter(height => height === 3).length, 3);
  assert.deepEqual(repeated.world.cycle!.before, before);
  let individual = structuredClone(active.world);
  for (let turn = 0; turn < 64; turn++) individual = advanceWorld(individual, 1).world;
  assert.deepEqual(individual, advanceWorld(active.world, 64).world);
  assert.deepEqual(advanceWorld(active.world, 503).world.grid, repeated.world.grid);
});

test('reaching either outward edge turns both plates inward before an extra outward step', () => {
  const world = enablePlateCycle(before, at.toISOString());
  world.grid = Array.from({ length: 5 }, () => Array(9).fill(0));
  world.tectonics!.owners = world.grid.map(row => row.map((_, c) => c < 4 ? 0 : 1));
  world.grid[2][1] = 1; world.grid[2][6] = 1;
  world.elevation!.heights = structuredClone(world.grid);
  world.elevation!.heights[2][1] = 3; world.forest = [[2, 1], [2, 6]];
  world.cycle!.phase = 'separating'; world.cycle!.outwardSteps = 2;
  world.tectonics!.plates.forEach((plate, id) => { plate.direction = cycleDirections('separating')[id]; });
  world.tectonics!.progress = 19; world.turn = 603;
  const events = movePlates(world);
  assert.ok(events.every(event => event.outcome === 'moved'));
  const changes = updatePlateCycle(world, events);
  assert.equal(changes[0].reason, 'map-edge'); assert.equal(world.cycle!.phase, 'converging');
  assert.deepEqual(world.forest, [[2, 0], [2, 7]]);
  assert.equal(world.elevation!.heights[2][0], 3);
  assert.deepEqual(world.tectonics!.plates.map(plate => plate.direction), cycleDirections('converging'));
  // A later inward step can leave the edge normally; the world does not stick there.
  world.turn += 20; world.tectonics!.progress = 19;
  assert.ok(movePlates(world).every(event => event.outcome === 'moved'));
  assert.deepEqual(world.forest, [[2, 1], [2, 6]]);
});

test('only consecutive actual touching collisions count; quiet turns retain the counter and other attempts reset it', () => {
  const world = enablePlateCycle(before, at.toISOString());
  world.cycle!.collisionSteps = 2;
  assert.deepEqual(updatePlateCycle(world, []), []); assert.equal(world.cycle!.collisionSteps, 2);
  const events = [0, 1].map(plate => ({ turn: world.turn, plate, outcome: 'blocked-edge' as const }));
  assert.deepEqual(updatePlateCycle(world, events), []); assert.equal(world.cycle!.collisionSteps, 0);
  world.cycle!.collisionSteps = 2;
  world.grid = [[1, 0, 1]]; world.tectonics!.owners = [[0, 0, 1]];
  assert.deepEqual(updatePlateCycle(world, events.map(event => ({ ...event, outcome: 'blocked-collision' as const }))), []);
  assert.equal(world.cycle!.collisionSteps, 0);
  assert.throws(() => updatePlateCycle(world, events.map(event => ({ ...event, turn: world.turn - 1 }))), /completed step/);
});

test('reversals retain old literary sources and the actual direction of every earlier movement', async () => {
  const active = activated();
  const original = await factPackets(before, oldText);
  const reversed = advance(active, 583, 1);
  const separated = advance(reversed, 603, 2);
  const packets = await factPackets(separated.world, separated.text);
  for (const packet of original.filter(packet => packet.complete)) assert.deepEqual(packets[packet.day], packet);
  const literary = historical('LITERARY_CHRONICLE.md');
  assert.deepEqual(await validatedLiterary(literary, packets), await validatedLiterary(literary, original));
  const closed = packets.at(-2)!;
  assert.equal(closed.version, 5); assert.equal(closed.complete, true);
  assert.equal(closed.geography.cycle_phase_after, 'separating'); assert.equal(closed.geography.islands, 1);
  assert.ok(closed.events.filter(event => event.kind === 'plate-motion' && event.plate === 1).every(event => event.direction === 'east'));
  const prose = { day_id: closed.day_id, title: 'The Outward Turn', prose: 'The plates reversed their directions. The land remained joined.', cited_event_ids: closed.events.map(event => event.id) };
  validateNarration(prose, closed);
  assert.throws(() => validateNarration({ ...prose, prose: 'The plates separated into distant islands.' }, closed), /physical separation/);
  const skill = readFileSync(join(directory, 'skills/clio-chronicler/SKILL.md'), 'utf8');
  assert.ok(requestCostCeiling(closed, skill, narratorConfig({})) <= 1);
  const activation = packets[10];
  assert.ok(requestCostCeiling(activation, skill, narratorConfig({})) <= 1);
  assert.throws(() => validateNarration({ day_id: activation.day_id, title: 'A Reversal', prose: 'The plates reversed their directions.',
    cited_event_ids: activation.events.map(event => event.id) }, activation), /without a recorded reversal/);
  const inward = advance(separated, 783, 3);
  const after = await factPackets(inward.world, inward.text);
  for (const packet of packets.filter(packet => packet.complete)) assert.deepEqual(after[packet.day], packet);
  assert.ok(after[12].events.filter(event => event.kind === 'plate-motion' && event.plate === 1).every(event => event.direction === 'west'));
  const frames = readChronicle(inward.world, inward.text, true).frames;
  assert.equal(frames.find(frame => frame.kind === 'turn' && frame.map.turn === 582)!.map.tectonics!.plates[0].direction[1], 1);
  assert.equal(frames.find(frame => frame.kind === 'turn' && frame.map.turn === 583)!.map.tectonics!.plates[0].direction[1], -1);
  assert.equal(frames.at(-1)!.map.tectonics!.plates[0].direction[1], 1);
});

test('altered cycle counters, directions, predecessor or reversal history fail validation', () => {
  const active = activated();
  const changes: ((world: World) => void)[] = [
    world => { delete world.cycle; }, world => { world.cycle!.collisionSteps = 3; },
    world => { world.cycle!.collisionSteps = 2; }, world => { world.cycle!.outwardSteps = 10; },
    world => { world.cycle!.before.rng.state++; }, world => { world.tectonics!.plates[0].direction = [0, -1]; },
  ];
  for (const change of changes) {
    const world = structuredClone(active.world); change(world);
    assert.throws(() => { validateWorld(world); assertHistoryContinues(before, oldText, world, active.text); });
  }
  const reversed = advance(active, 583);
  assert.throws(() => readChronicle(reversed.world, reversed.text.replace(/^Plate directions:.*\n/m, '')), /Plate-cycle/);
  const forged = structuredClone(reversed.world); forged.tectonics!.lastStep[0].direction = [0, -1];
  assert.throws(() => validateWorld(forged), /attempted direction/);
  assert.throws(() => readChronicle(active.world, active.text.replace(/^Plate cycle activated:.*\n/m, '')), /Plate-cycle/);
});

test('canonical activation saves once at the same turn and daily retries do not count extra encounters', t => {
  const temporary = mkdtempSync(join(tmpdir(), 'clio-cycle-'));
  t.after(() => { assert.ok(resolve(temporary).startsWith(join(resolve(tmpdir()), 'clio-cycle-'))); rmSync(temporary, { recursive: true, force: true }); });
  mkdirSync(join(temporary, 'data'));
  writeFileSync(join(temporary, 'data/world.json'), JSON.stringify(before)); writeFileSync(join(temporary, 'CHRONICLE.md'), oldText);
  const git = (...args: string[]) => execFileSync('git', ['-c', 'user.name=Clio tests', '-c', 'user.email=clio-tests@example.invalid', ...args], { cwd: temporary, stdio: 'pipe' });
  const commit = () => { git('add', '.'); git('commit', '-m', 'Save isolated cycle result'); };
  git('init'); commit();
  assert.throws(() => advanceFiles(temporary, { mode: 'cycle', expectedTurn: 539 }, at, { canonical: true }), /Expected turn/);
  assert.equal(advanceFiles(temporary, { mode: 'cycle', expectedTurn: 540 }, at, { canonical: true }), 0);
  assert.throws(() => advanceFiles(temporary, { mode: 'automatic' }, at, { canonical: true }), /Commit the already saved/);
  commit();
  assert.throws(() => advanceFiles(temporary, { mode: 'cycle', expectedTurn: 540 }, at, { canonical: true }), /once/);
  const tomorrow = new Date('2026-12-28T05:07:00.000Z');
  assert.equal(advanceFiles(temporary, { mode: 'automatic' }, tomorrow, { canonical: true }), 1); commit();
  const result = readWorldFiles(temporary);
  assert.equal(result.world.turn, 541); assert.equal(result.world.scheduledTurns, 11); assert.equal(result.world.cycle!.collisionSteps, 0);
  assert.equal(advanceFiles(temporary, { mode: 'automatic' }, tomorrow, { canonical: true }), 0);
  assert.deepEqual(readWorldFiles(temporary), result);
});
