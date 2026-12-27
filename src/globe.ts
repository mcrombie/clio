/*
 * Plain language:
 * Join the world's east and west sides and give it two separate poles.
 * Plates keep traveling until three collision-blocked steps make them reverse.
 *
 * Technical role:
 * Preserve the exact version-6 world at activation. Keep the old cycle frozen
 * as history, and count future collision steps under the new globe law.
 * Reversals change the next step's headings; no turns, movement or RNG here.
 */
import type { Coordinate, World } from './world.ts';
import type { PlateEvent } from './tectonics.ts';
import { COLLISION_STEPS } from './plate-cycle.ts';
import { GLOBE_MODEL } from './surface.ts';

export interface GlobeReversal {
  turn: number;
  reason: 'three-collisions';
  changes: { plate: number; from: Coordinate; to: Coordinate }[];
}
export interface Globe {
  model: typeof GLOBE_MODEL;
  activatedAt: string;
  before: World;
  collisionSteps: number;
  lastChange: GlobeReversal | null;
}
export type GlobeStatus = Pick<Globe, 'model' | 'collisionSteps' | 'lastChange'>;

/** Enable the new surface without moving land or reinterpreting an earlier turn. */
export function enableGlobe(world: World, activatedAt: string): World {
  if (world.version !== 6 || world.globe || !world.cycle || !world.tectonics ||
      world.grid[0].length % 2 !== 0 || world.tectonics.plates.length !== 2 ||
      world.tectonics.plates.some(plate => plate.direction[0] !== 0 || Math.abs(plate.direction[1]) !== 1)) {
    throw new Error('Globe activation requires the version-6 east/west pair and an even-width grid, once only.');
  }
  if (!Number.isFinite(Date.parse(activatedAt)) || new Date(activatedAt).toISOString() !== activatedAt ||
      activatedAt < (world.lastAdvancedAt ?? world.createdAt) || activatedAt < world.cycle.activatedAt) {
    throw new Error('Invalid globe activation timestamp.');
  }
  const next = structuredClone(world);
  next.version = 7;
  next.globe = { model: GLOBE_MODEL, activatedAt, before: structuredClone(world), collisionSteps: 0, lastChange: null };
  return next;
}

/** Copy the small public state without exposing the preserved predecessor. */
export function globeStatus(world: World): GlobeStatus | undefined {
  return world.globe ? { model: world.globe.model, collisionSteps: world.globe.collisionSteps,
    lastChange: structuredClone(world.globe.lastChange) } : undefined;
}

/** Reverse both headings after three consecutive actual collision-blocked pair steps. */
export function updateGlobe(world: World, events: PlateEvent[]): GlobeReversal[] {
  const globe = world.globe, state = world.tectonics;
  if (!globe || !state || !events.length) return [];
  if (events.length !== 2 || !state.plates.every(plate => events.filter(event => event.turn === world.turn && event.plate === plate.id).length === 1)) {
    throw new Error('A globe update requires the completed step of both plates.');
  }
  // Shared-target conflicts are collisions even when neither landmass can take
  // a whole-cell step into the last water square. Counting only current touch
  // would strand the pair forever on that discrete one-square gap.
  globe.collisionSteps = events.every(event => event.outcome === 'blocked-collision') ? globe.collisionSteps + 1 : 0;
  if (globe.collisionSteps !== COLLISION_STEPS) return [];
  const event: GlobeReversal = { turn: world.turn, reason: 'three-collisions', changes: state.plates.map(plate =>
    ({ plate: plate.id, from: [...plate.direction], to: [0, -plate.direction[1]] })) };
  for (const change of event.changes) state.plates.find(plate => plate.id === change.plate)!.direction = [...change.to];
  globe.collisionSteps = 0;
  globe.lastChange = structuredClone(event);
  return [event];
}
