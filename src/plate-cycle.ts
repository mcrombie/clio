/*
 * Plain language:
 * Give the two plates a repeatable cycle: press together, turn apart, travel
 * outward, then turn inward again. A turn of direction does not move land.
 *
 * Technical role:
 * Activate prospectively from version 5. After each real plate step, count
 * three consecutive touching collisions or ten successful outward pair steps.
 * Reverse both directions after the step, retaining a dated change event.
 * Reaching an outward map edge ends separation early. Globe activation freezes
 * this old state and replaces its rules. No RNG draws or writes.
 */
import type { Coordinate, World } from './world.ts';
import type { PlateEvent } from './tectonics.ts';

export const CYCLE_MODEL = 'collision-cycle-v1';
export const COLLISION_STEPS = 3;
export const OUTWARD_STEPS = 10;
export type CyclePhase = 'converging' | 'separating';
export interface DirectionChangeEvent {
  turn: number;
  reason: 'three-collisions' | 'ten-outward-steps' | 'map-edge';
  phase: CyclePhase;
  changes: { plate: number; from: Coordinate; to: Coordinate }[];
}
export interface PlateCycle {
  model: typeof CYCLE_MODEL;
  activatedAt: string;
  before: World;
  phase: CyclePhase;
  collisionSteps: number;
  outwardSteps: number;
  lastChange: DirectionChangeEvent | null;
}
export type CycleStatus = Pick<PlateCycle, 'phase' | 'collisionSteps' | 'outwardSteps' | 'lastChange'>;

/** Give the established western/eastern pair its directions for this cycle phase. */
export function cycleDirections(phase: CyclePhase): Coordinate[] {
  return phase === 'converging' ? [[0, 1], [0, -1]] : [[0, -1], [0, 1]];
}

/** Start counting future encounters while preserving every existing world field. */
export function enablePlateCycle(world: World, activatedAt: string): World {
  if (world.version !== 5 || world.cycle || !world.tectonics || world.tectonics.plates.length !== 2 ||
      JSON.stringify(world.tectonics.plates.map(plate => plate.direction)) !== JSON.stringify(cycleDirections('converging'))) {
    throw new Error('The plate cycle requires the version-5 western/eastern pair and can be enabled only once.');
  }
  if (!Number.isFinite(Date.parse(activatedAt)) || new Date(activatedAt).toISOString() !== activatedAt ||
      activatedAt < (world.lastAdvancedAt ?? world.createdAt) || activatedAt < world.elevation!.activatedAt) {
    throw new Error('Invalid plate-cycle activation timestamp.');
  }
  const next = structuredClone(world);
  next.version = 6;
  next.cycle = { model: CYCLE_MODEL, activatedAt, before: structuredClone(world), phase: 'converging',
    collisionSteps: 0, outwardSteps: 0, lastChange: null };
  return next;
}

/** Copy the small public cycle status without carrying its predecessor world. */
export function cycleStatus(world: World): CycleStatus | undefined {
  const state = world.cycle;
  return state ? { phase: state.phase, collisionSteps: state.collisionSteps, outwardSteps: state.outwardSteps,
    lastChange: structuredClone(state.lastChange) } : undefined;
}

/** Check cardinal land contact across the pair's boundary; an ocean gap does not count. */
function platesTouch(world: World): boolean {
  const owners = world.tectonics!.owners;
  return world.grid.some((row, r) => row.some((cell, c) => cell === 1 &&
    [[1, 0], [0, 1]].some(([dr, dc]) => world.grid[r + dr]?.[c + dc] === 1 && owners[r][c] !== owners[r + dr][c + dc])));
}

/** Detect land arriving at the edge toward which its plate is traveling. */
function reachedOutwardEdge(world: World): boolean {
  const state = world.tectonics!;
  return world.grid.some((row, r) => row.some((cell, c) => {
    if (!cell) return false;
    const [, dc] = state.plates.find(plate => plate.id === state.owners[r][c])!.direction;
    return dc < 0 ? c === 0 : c === row.length - 1;
  }));
}

/** Count the completed plate step and record any reversal for the next step. */
export function updatePlateCycle(world: World, events: PlateEvent[]): DirectionChangeEvent[] {
  const state = world.cycle;
  const plates = world.tectonics?.plates;
  if (world.globe || !state || !plates || events.length === 0) return [];
  if (events.length !== 2 || !plates.every(plate => events.filter(event => event.turn === world.turn && event.plate === plate.id).length === 1)) {
    throw new Error('A cycle update requires the completed step of both plates.');
  }
  let reason: DirectionChangeEvent['reason'] | undefined;
  if (state.phase === 'converging') {
    state.collisionSteps = events.every(event => event.outcome === 'blocked-collision') && platesTouch(world)
      ? state.collisionSteps + 1 : 0;
    if (state.collisionSteps === COLLISION_STEPS) reason = 'three-collisions';
  } else {
    if (events.every(event => event.outcome === 'moved')) state.outwardSteps++;
    if (events.some(event => event.outcome === 'blocked-edge') || reachedOutwardEdge(world)) reason = 'map-edge';
    else if (state.outwardSteps === OUTWARD_STEPS) reason = 'ten-outward-steps';
  }
  if (!reason) return [];
  const phase: CyclePhase = state.phase === 'converging' ? 'separating' : 'converging';
  const directions = cycleDirections(phase);
  const event: DirectionChangeEvent = { turn: world.turn, reason, phase,
    changes: plates.map(plate => ({ plate: plate.id, from: [...plate.direction], to: [...directions[plate.id]] })) };
  for (const plate of plates) plate.direction = [...directions[plate.id]];
  state.phase = phase;
  state.collisionSteps = 0;
  state.outwardSteps = 0;
  state.lastChange = structuredClone(event);
  return [event];
}
