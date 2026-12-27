/*
 * Plain language:
 * Check that moving plates preserve land, carry forests and keep the world's
 * earlier history readable. All simulated futures here are disposable copies.
 *
 * Technical role:
 * Exercise simultaneous collisions, movement timing, deterministic replay,
 * canonical activation, daily retries and stable literary provenance. Temporary
 * Git fixtures test the real save path without changing Clio's canonical files.
 */
import assert from 'node:assert/strict';
import test from 'node:test';
import { readFileSync, writeFileSync, mkdirSync, mkdtempSync, rmSync } from 'node:fs';
import { execFileSync } from 'node:child_process';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';
import { activateTectonics, initialPlates, movePlates, PLATE_PERIOD } from '../src/tectonics.ts';
import { validateWorld } from '../src/world.ts';
import type { Coordinate, World, WorldEvent } from '../src/world.ts';
import type { PlateEvent } from '../src/tectonics.ts';
import { advanceWorld } from '../src/simulation.ts';
import { forestFrontier } from '../src/forest.ts';
import { countIslands } from '../src/worldcraft.ts';
import { readChronicle, updateChronicle } from '../src/technical-chronicle.ts';
import { dayId, factPackets, validatedLiterary, validateNarration } from '../src/literary-chronicle.ts';
import { assertHistoryContinues } from '../scripts/canonical.ts';
import { advanceFiles, readWorldFiles } from '../scripts/advance.ts';
import { runExperiment } from '../scripts/experiment.ts';

const saved: World = JSON.parse(readFileSync(new URL('../data/world.json', import.meta.url), 'utf8'));
const legacy = structuredClone(saved.tectonics?.origin ?? saved);
const now = new Date('2026-12-22T20:00:00.000Z');

/** Make a saturated legacy island so tests can distinguish transport from growth. */
function fullIsland(): World {
  const initial: World = { ...structuredClone(legacy), turn: 0, scheduledTurns: 0, lastAdvancedAt: null,
    automationStartedAt: null, forest: [], rng: { seed: legacy.rng.seed, state: legacy.rng.seed } };
  return advanceWorld(initial, 1000).world;
}

/** Count land independently of connectivity, which can change when islands meet. */
function landCount(world: World): number { return world.grid.flat().filter(cell => cell === 1).length; }

/** Continue a disposable snapshot on its latest recorded date, even after quiet days. */
function snapshotTime(world: World, chronicle: string): Date {
  const day = readChronicle(world, chronicle).days.at(-1)!.day;
  const date = dayId(world, day).slice(0, 10);
  // 17:00 UTC falls on this New York calendar date in both seasons.
  return new Date(Math.max(Date.parse(`${date}T17:00:00.000Z`),
    Date.parse(world.lastAdvancedAt ?? world.createdAt), Date.parse(world.tectonics?.activatedAt ?? world.createdAt),
    Date.parse(world.expansion?.at ?? world.createdAt), Date.parse(world.elevation?.activatedAt ?? world.createdAt), Date.parse(world.cycle?.activatedAt ?? world.createdAt), Date.parse(world.globe?.activatedAt ?? world.createdAt)));
}

test('activation preserves the exact prior snapshot, all counters and RNG, and cannot repeat', () => {
  const before = structuredClone(legacy);
  const active = activateTectonics(legacy, now.toISOString());
  const { tectonics, version, ...rest } = active;
  const { version: oldVersion, ...oldRest } = before;
  assert.equal(oldVersion, 2); assert.equal(version, 3);
  assert.deepEqual(rest, oldRest);
  assert.deepEqual(tectonics!.origin, before);
  assert.deepEqual(legacy, before);
  validateWorld(active);
  assert.throws(() => activateTectonics(active, now.toISOString()), /once/);
  assert.throws(() => activateTectonics(legacy, '2020-01-01T00:00:00.000Z'), /timestamp/);
});

test('all land and seafloor have owners; each founding island belongs to one plate', () => {
  const initial = initialPlates(legacy.grid);
  assert.equal(initial.plates.length, 3);
  assert.equal(initial.owners.flat().length, 336);
  assert.ok(initial.owners.flat().every(id => [0, 1, 2].includes(id)));
  for (const plate of initial.plates) {
    const grid = legacy.grid.map((row, r) => row.map((cell, c) => cell && initial.owners[r][c] === plate.id ? 1 as const : 0 as const));
    assert.equal(countIslands({ grid }), 1);
  }
});

test('twentieths persist: no visible movement before 20 turns, then forest moves without growth or RNG draws', () => {
  const active = activateTectonics(fullIsland(), now.toISOString());
  const before = structuredClone(active);
  const almost = advanceWorld(active, PLATE_PERIOD - 1);
  assert.deepEqual(almost.world.grid, active.grid);
  assert.deepEqual(almost.world.forest, active.forest);
  assert.equal(almost.world.tectonics!.progress, 19);
  assert.deepEqual(almost.plateEvents, []);
  const moved = advanceWorld(JSON.parse(JSON.stringify(almost.world)), 1);
  assert.equal(moved.world.tectonics!.progress, 0);
  assert.equal(moved.plateEvents!.filter(event => event.outcome === 'moved').length, 3);
  assert.deepEqual(moved.world.forest, active.forest.map(([r, c]) => [r, c + 1]));
  assert.deepEqual(moved.events, []);
  assert.deepEqual(moved.world.rng, active.rng);
  assert.equal(landCount(moved.world), landCount(active));
  assert.deepEqual(active, before);
  validateWorld(moved.world);
});

/** Build a tiny motion-only example; it deliberately omits canonical founding constraints. */
function motionFixture(land: { at: Coordinate; plate: number }[], directions: Coordinate[], width = 7): World {
  const world = activateTectonics(legacy, now.toISOString());
  world.grid = Array.from({ length: 5 }, () => Array.from({ length: width }, () => 0 as 0 | 1));
  world.tectonics!.owners = world.grid.map(row => row.map(() => 0));
  for (const cell of land) {
    world.grid[cell.at[0]][cell.at[1]] = 1;
    world.tectonics!.owners[cell.at[0]][cell.at[1]] = cell.plate;
  }
  world.forest = [[...land[0].at]];
  world.tectonics!.plates = directions.map((direction, id) => ({ id, name: `Plate ${id + 1}`, direction }));
  world.tectonics!.progress = 19;
  world.turn++;
  return world;
}

test('converging land blocks both plates and does not overwrite or erase either island', () => {
  const world = motionFixture([{ at: [2, 1], plate: 0 }, { at: [2, 3], plate: 1 }], [[0, 1], [0, -1]]);
  const grid = structuredClone(world.grid);
  const events = movePlates(world);
  assert.deepEqual(events.map(event => event.outcome), ['blocked-collision', 'blocked-collision']);
  assert.deepEqual(world.grid, grid);
  assert.deepEqual(world.forest, [[2, 1]]);
  assert.equal(world.tectonics!.progress, 0);
});

test('opposing adjacent land cannot pass through itself by swapping cells', () => {
  const world = motionFixture([{ at: [2, 1], plate: 0 }, { at: [2, 2], plate: 1 }], [[0, 1], [0, -1]]);
  const before = structuredClone(world.grid);
  assert.ok(movePlates(world).every(event => event.outcome === 'blocked-collision'));
  assert.deepEqual(world.grid, before);
});

test('edge blocking propagates through other proposals, independent of plate iteration order', () => {
  const world = motionFixture([{ at: [2, 0], plate: 0 }, { at: [2, 1], plate: 1 }, { at: [2, 2], plate: 2 }], [[0, -1], [0, -1], [0, -1]]);
  const reverse = structuredClone(world);
  reverse.tectonics!.plates.reverse();
  const events = movePlates(world);
  assert.deepEqual(movePlates(reverse), events);
  assert.deepEqual(reverse.grid, world.grid);
  assert.deepEqual(reverse.tectonics!.owners, world.tectonics!.owners);
  assert.deepEqual(events.map(event => event.outcome), ['blocked-edge', 'blocked-collision', 'blocked-collision']);
  assert.equal(landCount(world), 3);
});

test('separating plates fill exposed gaps with owned water and preserve each land parcel', () => {
  const world = motionFixture([{ at: [2, 2], plate: 0 }, { at: [2, 4], plate: 1 }], [[0, -1], [0, 1]]);
  assert.ok(movePlates(world).every(event => event.outcome === 'moved'));
  assert.equal(world.grid[2][1], 1); assert.equal(world.grid[2][5], 1);
  assert.equal(world.grid[2][2], 0); assert.equal(world.grid[2][4], 0);
  assert.ok(world.tectonics!.owners.flat().every(owner => owner >= 0));
  assert.equal(landCount(world), 2);
});

test('contact opens a genuine forest frontier without inventing a growth event', () => {
  const world = motionFixture([{ at: [2, 1], plate: 0 }, { at: [2, 4], plate: 1 }], [[0, 1], [0, -1]]);
  assert.deepEqual(forestFrontier(world), []);
  movePlates(world);
  assert.deepEqual(world.forest, [[2, 2]]);
  assert.deepEqual(forestFrontier(world), [[2, 3]]);
});

test('a long batch equals individual saved/reloaded turns, including collisions, growth and both event streams', () => {
  const initial = activateTectonics(fullIsland(), now.toISOString());
  const batch = advanceWorld(initial, 350);
  let world = structuredClone(initial);
  const events: WorldEvent[] = [], plateEvents: PlateEvent[] = [];
  for (let i = 0; i < 350; i++) {
    const result = advanceWorld(JSON.parse(JSON.stringify(world)), 1);
    world = result.world; events.push(...result.events); plateEvents.push(...result.plateEvents!);
    validateWorld(world);
    assert.equal(landCount(world), 19);
  }
  assert.deepEqual({ world, events, plateEvents }, batch);
  assert.ok(plateEvents.some(event => event.outcome === 'blocked-collision'));
  assert.ok(events.some(event => event.kind === 'growth'));
});

test('an independently seeded plate experiment leaves its canonical input and origin untouched', () => {
  const active = activateTectonics(legacy, now.toISOString());
  const before = structuredClone(active);
  const result = runExperiment(active, 40, 42);
  assert.equal(result.summary.seed, 42);
  assert.equal(result.summary.plateEvents!.length, 6);
  assert.deepEqual(active, before);
  assert.deepEqual(runExperiment(active, 40, 42), result);
});

test('saved tectonics reject missing origins, changed rules, invalid clocks, owners and lost land', () => {
  const initial = activateTectonics(legacy, now.toISOString());
  const changes: ((world: World) => void)[] = [
    world => { delete world.tectonics; },
    world => { world.tectonics!.origin.version = 3; },
    world => { world.tectonics!.progress = 20; },
    world => { world.tectonics!.plates[0].direction = [1, 0]; },
    world => { world.tectonics!.owners[0][0] = -1; },
    world => { world.grid[5][17] = 0; },
    world => { world.version = 2; },
  ];
  for (const change of changes) {
    const world = structuredClone(initial); change(world);
    assert.throws(() => validateWorld(world));
  }
});

test('activation and later movement retain every accepted literary passage and legacy fingerprint', async () => {
  const chronicle = readFileSync(new URL('../CHRONICLE.md', import.meta.url), 'utf8');
  const literary = readFileSync(new URL('../LITERARY_CHRONICLE.md', import.meta.url), 'utf8');
  const original = await factPackets(saved, chronicle);
  const activationTime = snapshotTime(saved, chronicle);
  const active = saved.tectonics ? saved : activateTectonics(saved, activationTime.toISOString());
  const activeText = saved.tectonics ? chronicle : updateChronicle(saved, chronicle, activationTime, undefined, [], { activated: active });
  assertHistoryContinues(saved, chronicle, active, activeText);
  const moved = advanceWorld(active, 60);
  const later = new Date(activationTime.getTime() + 86_400_000);
  moved.world.lastAdvancedAt = later.toISOString();
  const text = updateChronicle(active, activeText, later, { mode: 'manual', turns: 60 }, moved.events, { plateEvents: moved.plateEvents, elevationEvents: moved.elevationEvents, cycleEvents: moved.cycleEvents, globeEvents: moved.globeEvents });
  assertHistoryContinues(active, activeText, moved.world, text);
  const packets = await factPackets(moved.world, text);
  for (const packet of original.filter(packet => packet.complete)) assert.deepEqual(packets[packet.day], packet);
  assert.deepEqual(await validatedLiterary(literary, packets), await validatedLiterary(literary, original));
  const day = packets.at(-1)!;
  assert.equal(day.version, saved.globe ? 6 : saved.cycle ? 5 : saved.elevation ? 4 : saved.expansion ? 3 : 2); assert.equal(day.geography.fixed, false);
  assert.ok(day.events.some(event => event.kind === 'plate-motion'));
  assert.throws(() => readChronicle(moved.world, text.replace('moved one cell east', 'moved one cell west')), /Tectonic events/);
  const rewound = structuredClone(moved.world);
  rewound.tectonics!.progress = (rewound.tectonics!.progress + 1) % PLATE_PERIOD;
  assert.throws(() => assertHistoryContinues(active, activeText, rewound, text));
});

test('closed moving days keep their own maps and hashes after subsequent motion', async () => {
  let world = saved;
  let text = readFileSync(new URL('../CHRONICLE.md', import.meta.url), 'utf8');
  const activationTime = snapshotTime(world, text);
  if (!world.tectonics) {
    const next = activateTectonics(world, activationTime.toISOString());
    text = updateChronicle(world, text, activationTime, undefined, [], { activated: next }); world = next;
  }
  const move = (date: Date) => {
    const result = advanceWorld(world, 20);
    text = updateChronicle(world, text, date, { mode: 'manual', turns: 20 }, result.events, { plateEvents: result.plateEvents, elevationEvents: result.elevationEvents, cycleEvents: result.cycleEvents, globeEvents: result.globeEvents });
    world = result.world;
  };
  move(activationTime);
  const tomorrow = new Date(activationTime.getTime() + 86_400_000);
  text = updateChronicle(world, text, tomorrow);
  const closed = (await factPackets(world, text)).at(-2)!;
  assert.equal(closed.complete, true); assert.equal(closed.version, saved.globe ? 6 : saved.cycle ? 5 : saved.elevation ? 4 : saved.expansion ? 3 : 2);
  move(tomorrow);
  assert.deepEqual((await factPackets(world, text))[closed.day], closed);
  const hasMovement = closed.events.some(event => event.kind === 'plate-motion' && event.outcome === 'moved');
  const passage = { day_id: closed.day_id, title: 'The Plates',
    prose: hasMovement ? 'The islands moved while their forests traveled with the land.' : 'The plates remained in place.',
    cited_event_ids: closed.events.map(event => event.id) };
  validateNarration(passage, closed);
  assert.throws(() => validateNarration({ ...passage, prose: 'Volcanoes arose as the islands moved.' }, closed), /geological/);
});

test('historical checks survive future dates, every movement-counter value and changing plate behavior', async () => {
  let world = saved;
  let text = readFileSync(new URL('../CHRONICLE.md', import.meta.url), 'utf8');
  const anchor = snapshotTime(world, text);
  if (!world.tectonics) {
    const active = activateTectonics(world, anchor.toISOString());
    text = updateChronicle(world, text, anchor, undefined, [], { activated: active });
    world = active;
  }
  for (let day = 1; day <= PLATE_PERIOD; day++) {
    const previous = await factPackets(world, text);
    const date = new Date(anchor.getTime() + day * 86_400_000);
    const turns = day === 1 ? 401 : 1;
    const next = advanceWorld(world, turns);
    next.world.lastAdvancedAt = date.toISOString();
    const nextText = updateChronicle(world, text, date, { mode: 'manual', turns }, next.events, { plateEvents: next.plateEvents, elevationEvents: next.elevationEvents, cycleEvents: next.cycleEvents, globeEvents: next.globeEvents });
    assertHistoryContinues(world, text, next.world, nextText);
    const changed = structuredClone(next.world);
    changed.tectonics!.progress = (changed.tectonics!.progress + 1) % PLATE_PERIOD;
    assert.throws(() => assertHistoryContinues(world, text, changed, nextText));
    const packets = await factPackets(next.world, nextText);
    for (const prior of previous.filter(packet => packet.complete)) assert.deepEqual(packets[prior.day], prior);
    world = next.world; text = nextText;
  }
  if (world.globe) assert.ok(readChronicle(world, text).globeEvents.length >= 1);
  else if (!world.cycle) assert.ok(world.tectonics!.lastStep.every(event => event.outcome !== 'moved'));
  else assert.ok(readChronicle(world, text).cycleEvents.length >= 2);
});

test('canonical save activates once with no turn, rejects uncommitted history, and daily retries add no extra motion', t => {
  const directory = mkdtempSync(join(tmpdir(), 'clio-plates-'));
  t.after(() => {
    assert.ok(resolve(directory).startsWith(join(resolve(tmpdir()), 'clio-plates-')));
    rmSync(directory, { recursive: true, force: true });
  });
  mkdirSync(join(directory, 'data'));
  const original = fullIsland();
  original.turn = 0; original.forest = []; original.rng.state = original.rng.seed;
  const text = '# The Chronicle of Clio\n\n## Day Zero — December 17, 2026\n\nStatus: In progress.\nTurns: 0 → 0 (0 manual, 0 automatic).\nSummary: No turns recorded so far.\nTurn: 0.\n';
  writeFileSync(join(directory, 'data/world.json'), JSON.stringify(original));
  writeFileSync(join(directory, 'CHRONICLE.md'), text);
  const git = (...args: string[]) => execFileSync('git', ['-c', 'user.name=Clio tests', '-c', 'user.email=clio-tests@example.invalid', ...args], { cwd: directory, stdio: 'pipe' });
  const commit = () => { git('add', '.'); git('commit', '-m', 'Save isolated plate test'); };
  git('init'); commit();
  const creation = new Date('2026-12-17T20:00:00.000Z');
  advanceFiles(directory, { mode: 'manual', turns: 1, expectedTurn: 0 }, creation, { canonical: true }); commit();
  advanceFiles(directory, { mode: 'activate', expectedTurn: 1 }, creation, { canonical: true }); commit();
  advanceFiles(directory, { mode: 'tectonics', expectedTurn: 1 }, creation, { canonical: true });
  assert.equal(readWorldFiles(directory).world.turn, 1);
  assert.throws(() => advanceFiles(directory, { mode: 'automatic' }, now, { canonical: true }), /Commit the already saved/);
  commit();
  assert.throws(() => advanceFiles(directory, { mode: 'tectonics', expectedTurn: 1 }, creation, { canonical: true }), /once/);
  assert.equal(advanceFiles(directory, { mode: 'automatic' }, now, { canonical: true }), 5); commit();
  const first = readWorldFiles(directory);
  assert.equal(first.world.tectonics!.progress, 5);
  assert.equal(advanceFiles(directory, { mode: 'automatic' }, now, { canonical: true }), 0);
  assert.deepEqual(readWorldFiles(directory), first);
  assert.throws(() => advanceFiles(directory, { mode: 'manual', turns: 1, expectedTurn: 1 }, now, { canonical: true }), /Expected turn/);
  assert.equal(advanceFiles(directory, { mode: 'manual', turns: 20, expectedTurn: 6 }, now, { canonical: true }), 20);
  const moved = readWorldFiles(directory);
  assert.equal(readChronicle(moved.world, moved.chronicle).plateEvents.length, 3);
  commit();
  assert.equal(advanceFiles(directory, { mode: 'manual', turns: 1, expectedTurn: 26 }, now, { canonical: true }), 1);
  assert.equal(readWorldFiles(directory).world.tectonics!.progress, 6);
});
