/*
 * Plain language:
 * Describe what a saved Clio world contains and check that loaded data has
 * the expected shape before the webpage or advancement command uses it.
 *
 * Technical role:
 * Define Cell and World, and narrow unknown JSON to World with validateWorld.
 * Validate geography, forest coordinates, RNG, counters, dates and activation.
 * An explicit version-1 Day Zero migration adds empty life and a fixed seed;
 * it refuses an already advanced legacy world instead of inventing its history.
 */
import { isRandomState } from './random.ts';

// A cell is deliberately just water (0) or land (1).
export type Cell = 0 | 1;
export type Coordinate = [row: number, column: number];
export type WorldEvent = { kind: 'planting' | 'growth'; turn: number; at: Coordinate };
export const FIRST_FOREST_TILE: Readonly<Coordinate> = [3, 3];
export const FOUNDING_SEED = 20261217;

export interface World {
  version: 2;
  createdAt: string;
  turn: number;
  scheduledTurns: number;
  lastAdvancedAt: string | null;
  calendar: { dayZero: string; timeZone: string };
  grid: Cell[][];
  forest: Coordinate[];
  rng: { seed: number; state: number };
  automationStartedAt: string | null;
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
  if (world.version !== 2) throw new Error('Expected world version 2. Use the explicit Day Zero migration for version 1.');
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
    : world.forest.length === 0 || world.forest[0].join(',') !== FIRST_FOREST_TILE.join(',') || world.forest.length > (world.turn as number)) {
    throw new Error('Turn 0 must be lifeless; later turns must retain the First Planting at (3, 3).');
  }
  const rng = world.rng as Record<string, unknown> | undefined;
  if (!rng || !isRandomState(rng.seed) || !isRandomState(rng.state)) throw new Error('Invalid saved random seed/state.');
  if (world.turn === 0 && rng.seed !== rng.state) throw new Error('Turn 0 cannot have consumed randomness.');
  if (world.automationStartedAt !== null && (!isTimestamp(world.automationStartedAt) || world.automationStartedAt < world.createdAt)) {
    throw new Error('automationStartedAt must be null or a UTC timestamp at or after creation.');
  }
  if (world.automationStartedAt === null && world.scheduledTurns !== 0) throw new Error('Automatic turns require an activation anchor.');
}

// This migration changes the representation, never the turn, map or founding date.
/**
 * Return a valid current-format world, upgrading an untouched old Day Zero if
 * needed. Refuse an advanced old world rather than inventing its missing history.
 */
export function migrateDayZero(value: unknown): World {
  if (typeof value !== 'object' || value === null) throw new Error('Invalid migration input.');
  const old = value as Record<string, unknown>;
  if (old.version === 2) { validateWorld(value); return structuredClone(value); }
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
