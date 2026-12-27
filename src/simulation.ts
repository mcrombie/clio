/*
 * Plain language:
 * Plant the First Forest at Turn 1 and let later turns try natural growth.
 * After explicit plate activation, move crust before checking forest growth.
 * Return a copied world and actual events, leaving the input untouched.
 *
 * Technical role:
 * Process each turn in order using the persisted biological RNG and, in
 * versions 3 through 7, deterministic plate movement. Later laws add uplift and
 * direction cycles, evaluated after each plate step and before biological growth.
 * Count New York dates after
 * explicit activation, independently of manual turns. Never saves files.
 */
import { FIRST_FOREST_TILE, validateWorld } from './world.ts';
import type { World, WorldEvent } from './world.ts';
import { growForest } from './forest.ts';
import { calendarDay } from './technical-chronicle.ts';
import { movePlates } from './tectonics.ts';
import type { PlateEvent } from './tectonics.ts';
import { raiseCollisionBoundary } from './elevation.ts';
import type { ElevationEvent } from './elevation.ts';
import { updatePlateCycle } from './plate-cycle.ts';
import type { DirectionChangeEvent } from './plate-cycle.ts';
import { updateGlobe } from './globe.ts';
import type { GlobeReversal } from './globe.ts';

/**
 * Calculate the requested turns on a copy: plant at Turn 1, then try natural
 * growth on later turns, after any due plate step. Return both event streams
 * for tectonic worlds without saving files; version 2 retains its original behavior.
 */
export function advanceWorld(world: World, turns: number): { world: World; events: WorldEvent[]; plateEvents?: PlateEvent[]; elevationEvents?: ElevationEvent[]; cycleEvents?: DirectionChangeEvent[]; globeEvents?: GlobeReversal[] } {
  if (!Number.isSafeInteger(turns) || turns < 0 || !Number.isSafeInteger(world.turn + turns)) {
    throw new Error('Turns must be a nonnegative safe integer without overflowing the total.');
  }
  validateWorld(world);
  const next = structuredClone(world);
  const events: WorldEvent[] = [];
  const plateEvents: PlateEvent[] = [];
  const elevationEvents: ElevationEvent[] = [];
  const cycleEvents: DirectionChangeEvent[] = [];
  const globeEvents: GlobeReversal[] = [];
  for (let step = 0; step < turns; step++) {
    next.turn++;
    if (next.tectonics) {
      const moved = movePlates(next);
      plateEvents.push(...moved);
      elevationEvents.push(...raiseCollisionBoundary(next, moved));
      cycleEvents.push(...updatePlateCycle(next, moved));
      globeEvents.push(...updateGlobe(next, moved));
    }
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
  return next.tectonics ? { world: next, events, plateEvents, ...(next.elevation ? { elevationEvents } : {}),
    ...(next.cycle ? { cycleEvents } : {}), ...(next.globe ? { globeEvents } : {}) } : { world: next, events };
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
