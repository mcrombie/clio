/*
 * Plain language:
 * Tell every part of Clio which squares meet, including across the map seam
 * and over either pole. Earlier maps keep their original closed boundaries.
 *
 * Technical role:
 * Share cell-centered longitude wrapping, half-turn polar folding, cardinal
 * neighbors and graph distances. This is a coarse globe grid, not an ellipsoid
 * metric or a new plate rotation model. These helpers never change the world.
 */
import type { Cell, Coordinate } from './world.ts';

export const GLOBE_MODEL = 'globe-wrap-v1';
export interface SurfaceMap { grid: Cell[][]; globe?: { model: typeof GLOBE_MODEL } }

/** Keep an integer position inside one repeated interval, including negative values. */
function modulo(value: number, length: number): number { return ((value % length) + length) % length; }

/** Cross longitude freely; over a pole, return on its opposite meridian at that pole. */
export function surfaceCoordinate(world: SurfaceMap, [row, column]: Coordinate): Coordinate | null {
  const height = world.grid.length, width = world.grid[0]?.length ?? 0;
  if (!height || !width) return null;
  if (!world.globe) return row < 0 || row >= height || column < 0 || column >= width ? null : [row, column];
  if (width % 2 !== 0) throw new Error('A globe grid needs an even number of longitude columns.');
  const folded = modulo(row, height * 2);
  return folded < height ? [folded, modulo(column, width)]
    : [height * 2 - 1 - folded, modulo(column + width / 2, width)];
}

/** Return unique neighbors in the existing up, down, left, right discovery order. */
export function surfaceNeighbors(world: SurfaceMap, [row, column]: Coordinate): Coordinate[] {
  const seen = new Set<string>();
  const result: Coordinate[] = [];
  for (const [dr, dc] of [[-1, 0], [1, 0], [0, -1], [0, 1]]) {
    const at = surfaceCoordinate(world, [row + dr, column + dc]);
    if (at && !seen.has(at.join(','))) { seen.add(at.join(',')); result.push(at); }
  }
  return result;
}

/** Count shortest cardinal steps, allowing the seam or either separate polar crossing. */
export function surfaceDistance(world: SurfaceMap, [r, c]: Coordinate, [sr, sc]: Coordinate): number {
  if (!world.globe) return Math.abs(r - sr) + Math.abs(c - sc);
  const height = world.grid.length, width = world.grid[0].length;
  const difference = Math.abs(c - sc);
  const across = Math.min(difference, width - difference);
  const polarAcross = width / 2 - across;
  return Math.min(Math.abs(r - sr) + across, r + sr + 1 + polarAcross,
    (height - 1 - r) + (height - 1 - sr) + 1 + polarAcross);
}
