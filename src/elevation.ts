/*
 * Plain language:
 * Let a recorded collision raise touching land into hills and then mountains.
 * This law begins only when explicitly enabled; earlier terrain stays unchanged.
 *
 * Technical role:
 * Preserve the exact version-4 predecessor, initialize ordinal heights, and
 * raise each eligible boundary cell once per blocked plate step, capped at 3.
 * No land, forest, turns or random draws are created here.
 */
import type { Coordinate, World } from './world.ts';
import type { PlateEvent } from './tectonics.ts';
import { surfaceNeighbors } from './surface.ts';

export type Height = 0 | 1 | 2 | 3;
export const ELEVATION_MODEL = 'boundary-uplift-v1';
export interface ElevationEvent {
  turn: number;
  cells: { at: Coordinate; from: 1 | 2; to: 2 | 3 }[];
}
export interface Elevation {
  model: typeof ELEVATION_MODEL;
  activatedAt: string;
  before: World;
  heights: Height[][];
}

/** Enable heights without changing the map, forest, movement clock or turn. */
export function enableElevation(world: World, activatedAt: string): World {
  if (world.version !== 4 || world.elevation) throw new Error('Elevation requires a version-4 world and can be enabled only once.');
  if (!Number.isFinite(Date.parse(activatedAt)) || new Date(activatedAt).toISOString() !== activatedAt ||
      activatedAt < (world.lastAdvancedAt ?? world.createdAt) || activatedAt < world.expansion!.at) {
    throw new Error('Invalid elevation activation timestamp.');
  }
  const next = structuredClone(world);
  next.version = 5;
  next.elevation = { model: ELEVATION_MODEL, activatedAt, before: structuredClone(world),
    heights: world.grid.map(row => row.map(cell => cell)) };
  return next;
}

/** Raise touching land on colliding plates once this turn; edges alone do not uplift. */
export function raiseCollisionBoundary(world: World, events: PlateEvent[]): ElevationEvent[] {
  const elevation = world.elevation;
  const state = world.tectonics;
  if (!elevation || !state) return [];
  const blocked = new Set(events.filter(event => event.turn === world.turn && event.outcome === 'blocked-collision').map(event => event.plate));
  const cells: ElevationEvent['cells'] = [];
  for (let r = 0; r < world.grid.length; r++) for (let c = 0; c < world.grid[0].length; c++) {
    const from = elevation.heights[r][c];
    const owner = state.owners[r][c];
    if (from === 0 || from === 3 || !blocked.has(owner)) continue;
    const touches = surfaceNeighbors(world, [r, c]).some(([nr, nc]) =>
      world.grid[nr][nc] === 1 && state.owners[nr][nc] !== owner && blocked.has(state.owners[nr][nc]));
    if (touches) cells.push({ at: [r, c], from, to: (from + 1) as 2 | 3 });
  }
  for (const { at: [r, c], to } of cells) elevation.heights[r][c] = to;
  return cells.length ? [{ turn: world.turn, cells }] : [];
}
