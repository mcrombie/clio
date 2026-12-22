/*
 * Plain language:
 * Plant the First Forest at Turn 1 and let later turns try natural growth.
 * After explicit plate activation, move crust before checking forest growth.
 * Return a copied world and actual events, leaving the input untouched.
 *
 * Technical role:
 * Process each turn in order using the persisted biological RNG and, in
 * version 3, deterministic rigid-plates-v1 movement. Scheduling counts New York date changes after
 * explicit activation, independently of manual turns. Never saves files.
 */
import { FIRST_FOREST_TILE, validateWorld } from './world.ts';
import type { World, WorldEvent } from './world.ts';
import { growForest } from './forest.ts';
import { calendarDay } from './technical-chronicle.ts';
import { movePlates } from './tectonics.ts';
import type { PlateEvent } from './tectonics.ts';

/**
 * Calculate the requested turns on a copy: plant at Turn 1, then try natural
 * growth on later turns, after any due plate step. Return both event streams
 * for version 3 without saving files; version 2 retains its original behavior.
 */
export function advanceWorld(world: World, turns: number): { world: World; events: WorldEvent[]; plateEvents?: PlateEvent[] } {
  if (!Number.isSafeInteger(turns) || turns < 0 || !Number.isSafeInteger(world.turn + turns)) {
    throw new Error('Turns must be a nonnegative safe integer without overflowing the total.');
  }
  validateWorld(world);
  const next = structuredClone(world);
  const events: WorldEvent[] = [];
  const plateEvents: PlateEvent[] = [];
  for (let step = 0; step < turns; step++) {
    next.turn++;
    if (next.tectonics) plateEvents.push(...movePlates(next));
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
  return next.tectonics ? { world: next, events, plateEvents } : { world: next, events };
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
