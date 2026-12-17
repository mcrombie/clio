/*
 * Plain language:
 * Let time pass in the still world and work out how many daily automatic turns
 * are outstanding. A simulation turn has no fixed duration in fictional time.
 *
 * Technical role:
 * advanceWorld returns a new World with only its turn counter changed, sharing
 * the unchanged grid. pendingScheduledTurns compares complete real days since
 * createdAt with scheduledTurns, independently of manually added turns.
 * File writes, advancement timestamps and Chronicle entries belong to the CLI.
 */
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
