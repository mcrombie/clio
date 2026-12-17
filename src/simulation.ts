import type { World } from './world.ts';

const REAL_DAY_MS = 24 * 60 * 60 * 1000;

// No per-turn processes exist yet, so a batch is just one addition: O(1).
// Future natural processes would belong here, not in the browser or scheduler.
export function advanceWorld(world: World, turns: number): World {
  if (!Number.isSafeInteger(turns) || turns < 0 || !Number.isSafeInteger(world.turn + turns)) {
    throw new Error('Turns must be a nonnegative safe integer without overflowing the total.');
  }
  return { ...world, turn: world.turn + turns };
}

// This is an operational cadence, not the fictional duration of a turn.
export function pendingScheduledTurns(world: World, now: Date): number {
  const elapsed = now.getTime() - Date.parse(world.createdAt);
  if (!Number.isFinite(elapsed)) throw new Error('Cannot calculate the schedule with an invalid timestamp.');
  const due = Math.max(0, Math.floor(elapsed / REAL_DAY_MS));
  return Math.max(0, due - world.scheduledTurns);
}
