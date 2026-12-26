/*
 * Plain language:
 * Check the history pictures and the new elevation law without touching Clio.
 * Preserve old stories, then test contact, uplift, forest and the next daily run.
 *
 * Technical role:
 * Replay a fixed version-4 Git fixture, test isolated boundary geometries and
 * exercise canonical persistence in a temporary repository. No API calls.
 */
import assert from 'node:assert/strict';
import test from 'node:test';
import { execFileSync } from 'node:child_process';
import { mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';
import { enableElevation, raiseCollisionBoundary } from '../src/elevation.ts';
import { validateWorld } from '../src/world.ts';
import type { World } from '../src/world.ts';
import { movePlates } from '../src/tectonics.ts';
import { advanceWorld } from '../src/simulation.ts';
import { countIslands } from '../src/worldcraft.ts';
import { readChronicle, updateChronicle } from '../src/technical-chronicle.ts';
import { factPackets, validatedLiterary, validateNarration } from '../src/literary-chronicle.ts';
import { assertHistoryContinues } from '../scripts/canonical.ts';
import { advanceFiles, readWorldFiles } from '../scripts/advance.ts';
import { runExperiment } from '../scripts/experiment.ts';
import { narratorConfig, requestCostCeiling } from '../scripts/openai-narrator.ts';

const directory = resolve(import.meta.dirname, '..');
const source = '478ca4be7ecad3f1a83307ee27530de0e0346198';
/** Load a fixed historical fixture without changing the current checkout. */
function historical(path: string): string {
  return execFileSync('git', ['show', `${source}:${path}`], { cwd: directory, encoding: 'utf8' });
}
const before: World = JSON.parse(historical('data/world.json'));
const oldText = historical('CHRONICLE.md');
const at = new Date('2026-12-26T22:00:00.000Z');

/** Advance a disposable pair and check exactly the same continuity as a canonical save. */
function advance(pair: { world: World; text: string }, turns: number, date = at) {
  const result = advanceWorld(pair.world, turns);
  result.world.lastAdvancedAt = date.toISOString();
  const text = updateChronicle(pair.world, pair.text, date, { mode: 'manual', turns }, result.events, result);
  validateWorld(result.world); assertHistoryContinues(pair.world, pair.text, result.world, text);
  return { world: result.world, text };
}

/** Enable elevation on a disposable snapshot at the first contact turn. */
function elevated() {
  const contact = advance({ world: before, text: oldText }, 193);
  assert.equal(contact.world.turn, 503); assert.equal(countIslands(contact.world), 1);
  const world = enableElevation(contact.world, at.toISOString());
  const text = updateChronicle(contact.world, contact.text, at, undefined, [], { elevated: world });
  validateWorld(world); assertHistoryContinues(contact.world, contact.text, world, text);
  return { world, text, contact };
}

test('history includes actual turns and separate interventions, without changing the input or inventing old elevation', () => {
  const untouched = structuredClone(before);
  const { frames } = readChronicle(before, oldText, true);
  assert.equal(frames.length, before.turn + 3);
  assert.equal(frames[0].map.turn, 0); assert.equal(frames[0].map.forest.length, 0);
  assert.equal(frames[0].map.grid[0].length, 24); assert.equal(frames[0].map.tectonics, undefined);
  const plates = frames.findIndex(frame => frame.kind === 'tectonics');
  assert.equal(frames[plates - 1].map.turn, 103);
  assert.equal(frames[plates - 1].map.tectonics, undefined);
  assert.equal(frames[plates].map.tectonics!.plates.length, 3);
  const expansion = frames.findIndex(frame => frame.kind === 'expansion');
  assert.equal(frames[expansion - 1].map.turn, 309);
  assert.deepEqual(frames[expansion - 1].map.grid, before.expansion!.before.grid);
  assert.equal(frames[expansion].map.grid.length, 28);
  assert.equal(frames[expansion].map.tectonics!.plates.length, 2);
  assert.deepEqual(frames.at(-1)!.map.grid, before.grid);
  assert.deepEqual(frames.at(-1)!.map.forest, before.forest);
  assert.ok(frames.every(frame => frame.map.heights === undefined && !('rng' in frame.map)));
  frames.at(-1)!.map.grid[0][0] = 1;
  frames.at(-1)!.map.forest.length = 0;
  assert.deepEqual(before, untouched);
  assert.throws(() => readChronicle(before, oldText.replace('moved one cell east', 'moved one cell west'), true));
});

test('elevation preserves its exact predecessor and adds no turn, growth or random draw', () => {
  const { world, text, contact } = elevated();
  const { elevation, version, ...rest } = world;
  const { version: oldVersion, ...oldRest } = contact.world;
  assert.equal(oldVersion, 4); assert.equal(version, 5); assert.deepEqual(rest, oldRest);
  assert.deepEqual(elevation!.before, contact.world); assert.deepEqual(elevation!.heights, world.grid);
  const { frames } = readChronicle(world, text, true);
  assert.equal(frames.at(-1)!.kind, 'elevation'); assert.equal(frames.at(-2)!.map.heights, undefined);
  assert.equal(frames.at(-2)!.map.turn, frames.at(-1)!.map.turn);
  assert.throws(() => enableElevation(world, at.toISOString()), /once/);
  assert.throws(() => enableElevation(contact.world, before.createdAt), /timestamp/);
  assert.doesNotThrow(() => runExperiment(world, 20, 12345));
  assert.deepEqual(world.elevation!.before, contact.world);
});

test('contact precedes hills; uplift is deterministic, capped, and carries the forest without creating land', () => {
  const start = elevated();
  const quiet = advanceWorld(start.world, 19);
  assert.deepEqual(quiet.world.elevation!.heights, start.world.elevation!.heights);
  assert.deepEqual(quiet.elevationEvents, []);
  const hills = advance(start, 20);
  const history = readChronicle(hills.world, hills.text, true);
  assert.ok(hills.world.elevation!.heights.flat().some(height => height === 2));
  assert.ok(hills.world.elevation!.heights.flat().every(height => height < 3));
  assert.equal(history.elevationEvents.length, 1); assert.equal(history.elevationEvents[0].turn, 523);
  const mountains = advance(hills, 20);
  assert.ok(mountains.world.elevation!.heights.flat().some(height => height === 3));
  const capped = advance(mountains, 40);
  assert.deepEqual(capped.world.elevation!.heights, mountains.world.elevation!.heights);
  assert.equal(readChronicle(capped.world, capped.text).elevationEvents.length, 2);
  assert.equal(capped.world.grid.flat().filter(cell => cell === 1).length, 38);
  let individual = structuredClone(start.world);
  for (let i = 0; i < 80; i++) individual = advanceWorld(individual, 1).world;
  assert.deepEqual(individual, advanceWorld(start.world, 80).world);
  // Elevation is independent of the biological outcome and never consumes its RNG.
  const flat = advanceWorld(start.contact.world, 80).world;
  assert.ok(individual.forest.some(([r, c]) => individual.tectonics!.owners[r][c] === 1));
  assert.deepEqual(individual.forest, flat.forest); assert.deepEqual(individual.rng, flat.rng);
});

test('heights travel with land; only cardinal contact between collision-blocked plates uplifts once per cell', () => {
  const world = enableElevation(before, at.toISOString());
  world.grid = Array.from({ length: 5 }, () => Array(7).fill(0));
  world.tectonics!.owners = world.grid.map(row => row.map(() => 0));
  world.elevation!.heights = structuredClone(world.grid);
  world.grid[1][1] = 1; world.grid[3][5] = 1;
  world.elevation!.heights[1][1] = 3; world.elevation!.heights[3][5] = 2;
  world.tectonics!.owners[3][5] = 1;
  world.forest = [[1, 1]]; world.tectonics!.progress = 19; world.turn++;
  const events = movePlates(world);
  assert.ok(events.every(event => event.outcome === 'moved'));
  assert.equal(world.elevation!.heights[1][2], 3); assert.equal(world.elevation!.heights[3][4], 2);
  assert.equal(world.elevation!.heights[1][1], 0); assert.deepEqual(world.forest, [[1, 2]]);
  assert.deepEqual(raiseCollisionBoundary(world, events), []);
  world.grid = [[1, 1], [1, 0]]; world.elevation!.heights = [[1, 1], [1, 0]];
  world.tectonics!.owners = [[0, 1], [1, 0]];
  const blocked = [0, 1].map(plate => ({ turn: world.turn, plate, outcome: 'blocked-collision' as const }));
  const raised = raiseCollisionBoundary(world, blocked);
  assert.equal(raised[0].cells.length, 3); assert.equal(world.elevation!.heights[0][0], 2);
  assert.deepEqual(raiseCollisionBoundary(world, blocked.map(event => ({ ...event, outcome: 'blocked-edge' as const }))), []);
  assert.deepEqual(raiseCollisionBoundary(world, blocked.map(event => ({ ...event, turn: world.turn - 1 }))), []);
  world.grid = [[1, 0], [0, 1]]; world.elevation!.heights = [[1, 0], [0, 1]];
  world.tectonics!.owners = [[0, 0], [1, 1]];
  assert.deepEqual(raiseCollisionBoundary(world, blocked), []);
});

test('elevation preserves published packets; the collision day fits narration bounds and only permits supported terrain', async () => {
  const start = elevated();
  const hills = advance(start, 20);
  const tomorrow = new Date('2026-12-27T05:07:00.000Z');
  const closedText = updateChronicle(hills.world, hills.text, tomorrow);
  const packets = await factPackets(hills.world, closedText);
  const original = await factPackets(before, oldText);
  for (const packet of original.filter(packet => packet.complete)) assert.deepEqual(packets[packet.day], packet);
  const literary = historical('LITERARY_CHRONICLE.md');
  assert.deepEqual(await validatedLiterary(literary, packets), await validatedLiterary(literary, original));
  const day = packets.at(-2)!;
  assert.equal(day.version, 4); assert.equal(day.complete, true); assert.equal(day.geography.islands, 1);
  assert.equal(day.geography.islands_before, 2);
  assert.deepEqual(day.geography.forest_by_plate_before, [
    { plate: 1, name: 'Western Plate', forest_cells: 19 }, { plate: 2, name: 'Eastern Plate', forest_cells: 0 },
  ]);
  assert.ok(day.geography.hill_cells! > 0); assert.equal(day.geography.mountain_cells, 0);
  const skill = readFileSync(join(directory, 'skills/clio-chronicler/SKILL.md'), 'utf8');
  assert.ok(requestCostCeiling(day, skill, narratorConfig({})) <= 1);
  const prose = { day_id: day.day_id, title: 'The First Hills', prose: 'Hills rose where the two lands pressed together. The First Forest remained within its former bounds.', cited_event_ids: day.events.map(event => event.id) };
  assert.doesNotThrow(() => validateNarration(prose, day));
  assert.throws(() => validateNarration({ ...prose, prose: 'Mountains rose where the lands pressed together.' }, day), /absent/);
  assert.throws(() => validateNarration({ ...prose, prose: 'Volcanoes rose where the lands pressed together.' }, day), /geological/);
  const changed = structuredClone(hills.world); changed.elevation!.heights[0][0] = 1;
  assert.throws(() => validateWorld(changed), /Elevation/);
  assert.throws(() => readChronicle(hills.world, hills.text.replace(/^Elevation:.*\n/m, '')), /Elevation/);
  const forged = structuredClone(start.world); const [r, c] = forged.forest[0]; forged.elevation!.heights[r][c] = 2;
  assert.throws(() => assertHistoryContinues(start.contact.world, start.contact.text, forged, start.text));
  const crossing = advance(hills, 16);
  const crossingPacket = (await factPackets(crossing.world, updateChronicle(crossing.world, crossing.text, tomorrow))).at(-2)!;
  assert.equal(crossingPacket.end_turn, 539);
  assert.deepEqual(crossingPacket.geography.forest_by_plate_after, [
    { plate: 1, name: 'Western Plate', forest_cells: 19 }, { plate: 2, name: 'Eastern Plate', forest_cells: 1 },
  ]);
  assert.ok(requestCostCeiling(crossingPacket, skill, narratorConfig({})) <= 1);
});

test('canonical elevation saves once, requires a commit, and tomorrow adds exactly one automatic turn', t => {
  const temporary = mkdtempSync(join(tmpdir(), 'clio-elevation-'));
  t.after(() => { assert.ok(resolve(temporary).startsWith(join(resolve(tmpdir()), 'clio-elevation-'))); rmSync(temporary, { recursive: true, force: true }); });
  const { contact } = elevated();
  mkdirSync(join(temporary, 'data'));
  writeFileSync(join(temporary, 'data/world.json'), JSON.stringify(contact.world));
  writeFileSync(join(temporary, 'CHRONICLE.md'), contact.text);
  const git = (...args: string[]) => execFileSync('git', ['-c', 'user.name=Clio tests', '-c', 'user.email=clio-tests@example.invalid', ...args], { cwd: temporary, stdio: 'pipe' });
  const commit = () => { git('add', '.'); git('commit', '-m', 'Save isolated result'); };
  git('init'); commit();
  assert.throws(() => advanceFiles(temporary, { mode: 'elevation', expectedTurn: 502 }, at, { canonical: true }), /Expected turn/);
  assert.equal(advanceFiles(temporary, { mode: 'elevation', expectedTurn: 503 }, at, { canonical: true }), 0);
  assert.throws(() => advanceFiles(temporary, { mode: 'manual', turns: 20, expectedTurn: 503 }, at, { canonical: true }), /Commit the already saved/);
  commit();
  advanceFiles(temporary, { mode: 'manual', turns: 20, expectedTurn: 503 }, at, { canonical: true }); commit();
  const tomorrow = new Date('2026-12-27T05:07:00.000Z');
  assert.equal(advanceFiles(temporary, { mode: 'automatic' }, tomorrow, { canonical: true }), 1); commit();
  const result = readWorldFiles(temporary);
  assert.equal(result.world.turn, 524); assert.equal(result.world.scheduledTurns, 10);
  assert.equal(advanceFiles(temporary, { mode: 'automatic' }, tomorrow, { canonical: true }), 0);
  assert.deepEqual(readWorldFiles(temporary), result);
  assert.equal(readChronicle(result.world, result.chronicle).days.at(-2)!.end, 523);
});
