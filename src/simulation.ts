/*
 * Plain language:
 * Plant the First Forest at Turn 1 and let later turns try natural growth.
 * Return a copied world and actual events, leaving the input untouched.
 *
 * Technical role:
 * Process each turn in order using the persisted RNG: O(grid cells + turns *
 * maximum forest tiles) time. Scheduling counts New York date changes after
 * explicit activation, independently of manual turns. Never saves files.
 */
import { FIRST_FOREST_TILE, validateWorld } from './world.ts';
import type { World, WorldEvent } from './world.ts';
import { growForest } from './forest.ts';
import { calendarDay } from './technical-chronicle.ts';

/**
 * Calculate the requested turns on a copy: plant at Turn 1, then try natural
 * growth on later turns. Return the new world and events without saving files.
 */
export function advanceWorld(world: World, turns: number): { world: World; events: WorldEvent[] } {
  if (!Number.isSafeInteger(turns) || turns < 0 || !Number.isSafeInteger(world.turn + turns)) {
    throw new Error('Turns must be a nonnegative safe integer without overflowing the total.');
  }
  validateWorld(world);
  const next = structuredClone(world);
  const events: WorldEvent[] = [];
  for (let step = 0; step < turns; step++) {
    next.turn++;
    if (next.turn === 1) {
      const at = [...FIRST_FOREST_TILE] as [number, number];
      if (next.grid[at[0]]?.[at[1]] !== 1) throw new Error('The First Planting needs land at (3, 3).');
      next.forest.push(at);
      events.push({ kind: 'planting', turn: 1, at: [...at] });
    } else {
      const event = growForest(next);
      if (event) events.push(event);
    }
  }
  return { world: next, events };
}

/**
 * Count calendar dates since activation and subtract automatic turns already
 * recorded. This schedules real-world runs; it assigns no fictional length to a turn.
 */
export function pendingScheduledTurns(world: World, now: Date): number {
  if (!Number.isFinite(now.getTime())) throw new Error('Cannot calculate the schedule with an invalid timestamp.');
  if (world.automationStartedAt === null) return 0;
  const due = Math.max(0, calendarDay(world, now) - calendarDay(world, new Date(world.automationStartedAt)));
  return Math.max(0, due - world.scheduledTurns);
}
