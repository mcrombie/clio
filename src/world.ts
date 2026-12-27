/*
 * Plain language:
 * Describe what a saved Clio world contains and check that loaded data has
 * the expected shape before the webpage or advancement command uses it.
 *
 * Technical role:
 * Define Cell and World, and narrow unknown JSON to World with validateWorld.
 * Validate geography, forest coordinates, RNG, counters, dates and activation.
 * Versions 3 through 7 preserve preceding worlds before each new geological law.
 * An explicit version-1 Day Zero migration adds empty life and a fixed seed;
 * it refuses an already advanced legacy world instead of inventing its history.
 */
import { isRandomState } from './random.ts';
import { initialPlates, PLATE_MODEL, PLATE_PERIOD } from './tectonics.ts';
import type { Tectonics } from './tectonics.ts';
import { expansionLayout } from './world-expansion.ts';
import { countIslands } from './worldcraft.ts';
import { ELEVATION_MODEL } from './elevation.ts';
import type { Elevation } from './elevation.ts';
import { CYCLE_MODEL, COLLISION_STEPS, OUTWARD_STEPS, cycleDirections } from './plate-cycle.ts';
import type { PlateCycle } from './plate-cycle.ts';
import type { Globe } from './globe.ts';
import { GLOBE_MODEL } from './surface.ts';

// A cell is deliberately just water (0) or land (1).
export type Cell = 0 | 1;
export type Coordinate = [row: number, column: number];
export type WorldEvent = { kind: 'planting' | 'growth'; turn: number; at: Coordinate };
export const FIRST_FOREST_TILE: Readonly<Coordinate> = [3, 3];
export const FOUNDING_SEED = 20261217;

export interface World {
  version: 2 | 3 | 4 | 5 | 6 | 7;
  createdAt: string;
  turn: number;
  scheduledTurns: number;
  lastAdvancedAt: string | null;
  calendar: { dayZero: string; timeZone: string };
  grid: Cell[][];
  forest: Coordinate[];
  rng: { seed: number; state: number };
  automationStartedAt: string | null;
  tectonics?: Tectonics;
  /** The creator's enlargement retains the exact world before the intervention. */
  expansion?: { at: string; before: World };
  /** Heights begin at their own recorded intervention, never in past worlds. */
  elevation?: Elevation;
  /** Direction changes begin here, with an untouched version-5 predecessor. */
  cycle?: PlateCycle;
  /** Joined longitude and polar neighbors begin after this exact version-6 snapshot. */
  globe?: Globe;
}

/** Check that a value is a real date written in the exact UTC format Clio saves. */
export function isTimestamp(value: unknown): value is string {
  if (typeof value !== 'string') return false;
  const date = new Date(value);
  return Number.isFinite(date.getTime()) && date.toISOString() === value;
}

/**
 * Check loaded JSON before treating it as a world. Stop on invalid geography,
 * forest positions, counters or dates instead of letting bad data reach a turn.
 */
export function validateWorld(value: unknown): asserts value is World {
  if (typeof value !== 'object' || value === null) {
    throw new Error('World state must be an object.');
  }
  const world = value as Record<string, unknown>;
  if (![2, 3, 4, 5, 6, 7].includes(world.version as number)) throw new Error('Expected world version 2 through 7. Use the explicit Day Zero migration for version 1.');
  if (world.version === 2 && 'tectonics' in world) throw new Error('Version 2 cannot contain tectonic state.');
  if ((world.version as number) < 4 && 'expansion' in world) throw new Error('World expansion requires version 4 or later.');
  if ((world.version as number) < 5 && 'elevation' in world) throw new Error('Elevation requires version 5 or later.');
  if ((world.version as number) < 6 && 'cycle' in world) throw new Error('A plate cycle requires version 6 or later.');
  if (world.version !== 7 && 'globe' in world) throw new Error('Only version 7 can contain globe state.');
  if (!isTimestamp(world.createdAt)) throw new Error('createdAt must be a UTC ISO timestamp.');
  const calendar = world.calendar as Record<string, unknown> | undefined;
  if (!calendar || typeof calendar !== 'object' || typeof calendar.dayZero !== 'string' ||
      !/^\d{4}-\d{2}-\d{2}$/.test(calendar.dayZero) ||
      !isTimestamp(`${calendar.dayZero}T00:00:00.000Z`)) {
    throw new Error('calendar.dayZero must be a valid YYYY-MM-DD date.');
  }
  if (typeof calendar.timeZone !== 'string' || calendar.timeZone.length === 0) {
    throw new Error('calendar.timeZone must be an IANA time zone.');
  }
  try { new Intl.DateTimeFormat('en-US', { timeZone: calendar.timeZone }); }
  catch { throw new Error('calendar.timeZone must be an IANA time zone.'); }
  for (const field of ['turn', 'scheduledTurns'] as const) {
    if (!Number.isSafeInteger(world[field]) || (world[field] as number) < 0) {
      throw new Error(`${field} must be a nonnegative safe integer.`);
    }
  }
  if ((world.scheduledTurns as number) > (world.turn as number)) {
    throw new Error('Scheduled turns cannot exceed total turns.');
  }
  if (world.lastAdvancedAt !== null && (!isTimestamp(world.lastAdvancedAt) || world.lastAdvancedAt < world.createdAt)) {
    throw new Error('lastAdvancedAt must be null or a UTC timestamp at or after creation.');
  }
  if (!Array.isArray(world.grid) || world.grid.length === 0 || !Array.isArray(world.grid[0]) || world.grid[0].length === 0) {
    throw new Error('The world needs a nonempty grid.');
  }
  const width = world.grid[0].length;
  if (!world.grid.every(row => Array.isArray(row) && row.length === width && row.every(cell => cell === 0 || cell === 1))) {
    throw new Error('The grid must be rectangular and contain only 0 (water) and 1 (land).');
  }
  const grid = world.grid as Cell[][];
  const seen = new Set<string>();
  if (!Array.isArray(world.forest) || !world.forest.every(at => {
    if (!Array.isArray(at) || at.length !== 2 || !at.every(Number.isSafeInteger) || grid[at[0]]?.[at[1]] !== 1) return false;
    const key = at.join(',');
    if (seen.has(key)) return false;
    seen.add(key);
    return true;
  })) throw new Error('Forest coordinates must be unique land cells.');
  if (world.turn === 0 ? world.forest.length !== 0
    : world.forest.length === 0 || (world.version === 2 && world.forest[0].join(',') !== FIRST_FOREST_TILE.join(',')) || world.forest.length > (world.turn as number)) {
    throw new Error('Turn 0 must be lifeless; later turns must retain the First Planting at (3, 3).');
  }
  const rng = world.rng as Record<string, unknown> | undefined;
  if (!rng || !isRandomState(rng.seed) || !isRandomState(rng.state)) throw new Error('Invalid saved random seed/state.');
  if (world.turn === 0 && rng.seed !== rng.state) throw new Error('Turn 0 cannot have consumed randomness.');
  if (world.automationStartedAt !== null && (!isTimestamp(world.automationStartedAt) || world.automationStartedAt < world.createdAt)) {
    throw new Error('automationStartedAt must be null or a UTC timestamp at or after creation.');
  }
  if (world.automationStartedAt === null && world.scheduledTurns !== 0) throw new Error('Automatic turns require an activation anchor.');
  if ((world.version as number) >= 3) validateTectonics(world as unknown as World);
  if ((world.version as number) >= 5) validateElevation(world as unknown as World);
  if (world.version === 6) validateCycle(world as unknown as World);
  if (world.version === 7) validateGlobe(world as unknown as World);
}

/** Preserve the old cycle and require bounded new counters and opposite recorded headings. */
function validateGlobe(world: World): void {
  const state = world.globe;
  if (!state || state.model !== GLOBE_MODEL || state.before?.version !== 6 || !isTimestamp(state.activatedAt) ||
      world.grid[0].length % 2 !== 0) throw new Error('A globe needs its model, timestamp, version-6 predecessor and even longitude count.');
  const before = state.before;
  validateWorld(before);
  if (state.activatedAt < (before.lastAdvancedAt ?? before.createdAt) || state.activatedAt < before.cycle!.activatedAt ||
      before.turn > world.turn || before.scheduledTurns > world.scheduledTurns || before.forest.length > world.forest.length ||
      before.createdAt !== world.createdAt || JSON.stringify(before.calendar) !== JSON.stringify(world.calendar) ||
      before.rng.seed !== world.rng.seed || before.automationStartedAt !== world.automationStartedAt ||
      JSON.stringify(before.cycle) !== JSON.stringify(world.cycle) || JSON.stringify(before.expansion) !== JSON.stringify(world.expansion) ||
      JSON.stringify(before.elevation!.before) !== JSON.stringify(world.elevation!.before) ||
      before.elevation!.activatedAt !== world.elevation!.activatedAt ||
      JSON.stringify(before.tectonics!.origin) !== JSON.stringify(world.tectonics!.origin) ||
      before.tectonics!.activatedAt !== world.tectonics!.activatedAt) throw new Error('The globe must preserve its preceding world and retired cycle.');
  if (!Number.isInteger(state.collisionSteps) || state.collisionSteps < 0 || state.collisionSteps >= COLLISION_STEPS) {
    throw new Error('Invalid globe collision counter.');
  }
  const change = state.lastChange;
  if (change === null) {
    if (JSON.stringify(world.tectonics!.plates) !== JSON.stringify(before.tectonics!.plates)) throw new Error('Globe headings need a recorded reversal.');
  } else if (!change || !Number.isSafeInteger(change.turn) || change.turn <= before.turn || change.turn > world.turn ||
      (change.turn - world.tectonics!.origin.turn) % PLATE_PERIOD !== 0 || change.reason !== 'three-collisions' ||
      !Array.isArray(change.changes) || change.changes.length !== 2 || change.changes.some((item, id) =>
        item.plate !== id || !Array.isArray(item.from) || !Array.isArray(item.to) || item.from.length !== 2 || item.to.length !== 2 ||
        item.from[0] !== 0 || item.to[0] !== 0 || Math.abs(item.from[1]) !== 1 || item.to[1] !== -item.from[1]) ||
      change.changes[0].to[1] !== -change.changes[1].to[1]) throw new Error('Invalid saved globe reversal.');
}

/** Check the cycle's preserved start, bounded counters and last recorded reversal. */
function validateCycle(world: World): void {
  const state = world.cycle;
  if (!state || state.model !== CYCLE_MODEL || state.before?.version !== 5 || !isTimestamp(state.activatedAt)) {
    throw new Error('The plate cycle needs its model, timestamp and exact version-5 predecessor.');
  }
  validateWorld(state.before);
  const before = state.before;
  if (state.activatedAt < (before.lastAdvancedAt ?? before.createdAt) || state.activatedAt < before.elevation!.activatedAt ||
      before.turn > world.turn || before.scheduledTurns > world.scheduledTurns || before.forest.length > world.forest.length ||
      before.createdAt !== world.createdAt || JSON.stringify(before.calendar) !== JSON.stringify(world.calendar) ||
      before.rng.seed !== world.rng.seed || before.automationStartedAt !== world.automationStartedAt ||
      JSON.stringify(before.expansion) !== JSON.stringify(world.expansion) ||
      JSON.stringify(before.elevation!.before) !== JSON.stringify(world.elevation!.before) ||
      before.elevation!.activatedAt !== world.elevation!.activatedAt ||
      JSON.stringify(before.tectonics!.origin) !== JSON.stringify(world.tectonics!.origin) ||
      before.tectonics!.activatedAt !== world.tectonics!.activatedAt) throw new Error('The plate cycle must preserve its preceding world and timeline.');
  if (!['converging', 'separating'].includes(state.phase) ||
      !Number.isInteger(state.collisionSteps) || state.collisionSteps < 0 || state.collisionSteps >= COLLISION_STEPS ||
      !Number.isInteger(state.outwardSteps) || state.outwardSteps < 0 || state.outwardSteps >= OUTWARD_STEPS ||
      (state.phase === 'converging' ? state.outwardSteps !== 0 : state.collisionSteps !== 0)) throw new Error('Invalid plate-cycle phase or counters.');
  const change = state.lastChange;
  if (change === null) {
    if (state.phase !== 'converging' || JSON.stringify(world.tectonics!.plates) !== JSON.stringify(before.tectonics!.plates)) {
      throw new Error('Plate directions need a recorded reversal.');
    }
    return;
  }
  if (!change || !Number.isSafeInteger(change.turn) || change.turn <= before.turn || change.turn > world.turn ||
      (change.turn - world.tectonics!.origin.turn) % PLATE_PERIOD !== 0 || change.phase !== state.phase ||
      !(change.phase === 'separating' ? change.reason === 'three-collisions' : ['ten-outward-steps', 'map-edge'].includes(change.reason)) ||
      !Array.isArray(change.changes) || change.changes.length !== 2 || change.changes.some((item, id) =>
        item.plate !== id || JSON.stringify(item.to) !== JSON.stringify(cycleDirections(change.phase)[id]) ||
        JSON.stringify(item.from) !== JSON.stringify(cycleDirections(change.phase === 'converging' ? 'separating' : 'converging')[id]))) {
    throw new Error('Invalid saved plate-direction change.');
  }
}

/** Check the preserved predecessor and require water at zero and land at heights 1–3. */
function validateElevation(world: World): void {
  const state = world.elevation;
  if (!state || state.model !== ELEVATION_MODEL || state.before?.version !== 4 || !isTimestamp(state.activatedAt)) {
    throw new Error('Elevation needs its version-4 predecessor, model and activation timestamp.');
  }
  validateWorld(state.before);
  const before = state.before;
  if (state.activatedAt < (before.lastAdvancedAt ?? before.createdAt) || state.activatedAt < before.expansion!.at ||
      before.turn > world.turn || before.scheduledTurns > world.scheduledTurns || before.forest.length > world.forest.length ||
      before.createdAt !== world.createdAt || JSON.stringify(before.calendar) !== JSON.stringify(world.calendar) ||
      before.rng.seed !== world.rng.seed || before.automationStartedAt !== world.automationStartedAt ||
      JSON.stringify(before.expansion) !== JSON.stringify(world.expansion) ||
      JSON.stringify(before.tectonics!.origin) !== JSON.stringify(world.tectonics!.origin) ||
      before.tectonics!.activatedAt !== world.tectonics!.activatedAt) throw new Error('Elevation must preserve its preceding world and timeline.');
  if (!Array.isArray(state.heights) || state.heights.length !== world.grid.length ||
      !state.heights.every((row, r) => Array.isArray(row) && row.length === world.grid[r].length &&
        row.every((height, c) => world.grid[r][c] === 0 ? height === 0 : [1, 2, 3].includes(height)))) {
    throw new Error('Elevation must match the map: water 0, lowland 1, hills 2, mountains 3.');
  }
}

/** Check the preserved old world, plate ownership and exact saved motion clock. */
function validateTectonics(world: World): void {
  const state = world.tectonics;
  if (!state || state.model !== PLATE_MODEL || !state.origin || state.origin.version !== 2 ||
      'tectonics' in state.origin) throw new Error('Tectonic worlds need a supported plate model and their version-2 origin.');
  validateWorld(state.origin);
  const origin = state.origin;
  let baseline = origin;
  let initial = { grid: origin.grid, ...initialPlates(origin.grid) };
  if (world.version >= 4) {
    const expansion = world.expansion;
    if (!expansion || !expansion.before || expansion.before.version !== 3 || !isTimestamp(expansion.at)) {
      throw new Error('Version 4 needs its exact version-3 predecessor and expansion timestamp.');
    }
    validateWorld(expansion.before);
    baseline = expansion.before;
    if (baseline.grid.length !== 14 || baseline.grid[0].length !== 24 ||
        baseline.grid.flat().filter(cell => cell === 1).length !== 19 || baseline.forest.length !== 19 || countIslands(baseline) !== 1 ||
        expansion.at < (baseline.lastAdvancedAt ?? baseline.createdAt) || expansion.at < state.activatedAt ||
        JSON.stringify(state.origin) !== JSON.stringify(baseline.tectonics!.origin) ||
        state.activatedAt !== baseline.tectonics!.activatedAt) throw new Error('Expansion must preserve its original plate history.');
    initial = expansionLayout(baseline);
  }
  if (origin.turn < 1 || origin.turn > world.turn || !isTimestamp(state.activatedAt) ||
      state.activatedAt < (origin.lastAdvancedAt ?? origin.createdAt) ||
      origin.createdAt !== world.createdAt || JSON.stringify(origin.calendar) !== JSON.stringify(world.calendar) ||
      origin.rng.seed !== world.rng.seed || origin.automationStartedAt !== world.automationStartedAt ||
      baseline.turn > world.turn || baseline.scheduledTurns > world.scheduledTurns || baseline.forest.length > world.forest.length ||
      world.grid.length !== initial.grid.length || world.grid[0].length !== initial.grid[0].length) {
    throw new Error('Tectonic activation must preserve the preceding world and its timeline.');
  }
  const expectedPlates = world.version === 7 && world.globe?.before?.tectonics
    ? initial.plates.map(plate => ({ ...plate, direction: world.globe!.lastChange?.changes?.find(change => change.plate === plate.id)?.to
      ?? world.globe!.before.tectonics!.plates.find(value => value.id === plate.id)?.direction }))
    : world.version === 6 && world.cycle
      ? initial.plates.map(plate => ({ ...plate, direction: cycleDirections(world.cycle!.phase)[plate.id] })) : initial.plates;
  if (!Array.isArray(state.plates) || JSON.stringify(state.plates) !== JSON.stringify(expectedPlates) ||
      !Number.isSafeInteger(state.progress) || state.progress !== (world.turn - origin.turn) % PLATE_PERIOD ||
      !Array.isArray(state.owners) || state.owners.length !== world.grid.length ||
      !state.owners.every(row => Array.isArray(row) && row.length === world.grid[0].length &&
        row.every(id => Number.isInteger(id) && id >= 0 && id < initial.plates.length))) throw new Error('Invalid plate definitions, ownership or movement progress.');
  for (const plate of state.plates) {
    const count = (grid: Cell[][], owners: number[][]) => grid.reduce((total, row, r) =>
      total + row.filter((cell, c) => cell === 1 && owners[r][c] === plate.id).length, 0);
    if (count(world.grid, state.owners) !== count(initial.grid, initial.owners)) throw new Error('A rigid plate cannot lose or gain land.');
  }
  const carriedProgress = baseline.tectonics?.progress ?? 0;
  const steps = Math.floor((world.turn - baseline.turn + carriedProgress) / PLATE_PERIOD);
  if (!Array.isArray(state.lastStep) || state.lastStep.length !== (steps ? initial.plates.length : 0) ||
      state.lastStep.some((event, id) => event.plate !== id || event.turn !== baseline.turn - carriedProgress + steps * PLATE_PERIOD ||
        !['moved', 'blocked-edge', 'blocked-collision'].includes(event.outcome))) throw new Error('Invalid last plate step.');
  if (world.cycle && state.lastStep.some(event => {
    if (event.turn <= world.cycle!.before.turn) return false;
    const change = world.globe && event.turn > world.globe.before.turn ? world.globe.lastChange : world.cycle!.lastChange;
    return JSON.stringify(event.direction) !== JSON.stringify(change?.turn === event.turn
      ? change.changes.find(value => value.plate === event.plate)?.from : state.plates.find(plate => plate.id === event.plate)?.direction);
  })) throw new Error('Last plate step must retain its attempted direction.');
  if (state.lastStep.some(event => event.wrappedLand !== undefined && (!world.globe || event.turn <= world.globe.before.turn ||
      event.outcome !== 'moved' || !Number.isInteger(event.wrappedLand) || event.wrappedLand < 1 || event.wrappedLand > 19)) ||
      world.globe && state.lastStep.some(event => event.turn > world.globe!.before.turn && event.outcome === 'blocked-edge')) {
    throw new Error('Invalid globe seam crossing or edge block.');
  }
}

// This migration changes the representation, never the turn, map or founding date.
/**
 * Return a valid current-format world, upgrading an untouched old Day Zero if
 * needed. Refuse an advanced old world rather than inventing its missing history.
 */
export function migrateDayZero(value: unknown): World {
  if (typeof value !== 'object' || value === null) throw new Error('Invalid migration input.');
  const old = value as Record<string, unknown>;
  if ([2, 3, 4, 5, 6, 7].includes(old.version as number)) { validateWorld(value); return structuredClone(value); }
  if (old.version !== 1 || old.turn !== 0 || old.scheduledTurns !== 0 || old.lastAdvancedAt !== null) {
    throw new Error('Only an untouched version-1 Day Zero can migrate. Review existing history explicitly.');
  }
  if ('forest' in old || 'rng' in old || 'automationStartedAt' in old) {
    throw new Error('Legacy state contains unexpected life or random data. Review before migration.');
  }
  const migrated = { ...structuredClone(old), version: 2, forest: [], rng: { seed: FOUNDING_SEED, state: FOUNDING_SEED }, automationStartedAt: null };
  validateWorld(migrated);
  return migrated;
}
