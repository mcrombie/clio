/*
 * Plain language:
 * Describe what a saved Clio world contains and check that loaded data has
 * the expected shape before the webpage or advancement command uses it.
 *
 * Technical role:
 * Define Cell and World, and narrow unknown JSON to World with validateWorld.
 * Check the format version, grid, counters, timestamps and calendar settings.
 * Island counting and matching the Chronicle to the saved turn happen elsewhere.
 */

// A cell is deliberately just water (0) or land (1).
export type Cell = 0 | 1;

export interface World {
  version: 1;
  createdAt: string;
  turn: number;
  scheduledTurns: number;
  lastAdvancedAt: string | null;
  calendar: { dayZero: string; timeZone: string };
  grid: Cell[][];
}

export function isTimestamp(value: unknown): value is string {
  if (typeof value !== 'string') return false;
  const date = new Date(value);
  return Number.isFinite(date.getTime()) && date.toISOString() === value;
}

// JSON is untyped input. Validate it at the file/browser boundary before use.
export function validateWorld(value: unknown): asserts value is World {
  if (typeof value !== 'object' || value === null) {
    throw new Error('World state must be an object.');
  }
  const world = value as Record<string, unknown>;
  if (world.version !== 1) throw new Error('Unsupported world version.');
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
}
