/*
 * Plain language:
 * Carry out the creator's one-time enlargement of Clio. Keep the forested
 * island where it is, join its plates, and place a new barren island to its east.
 *
 * Technical role:
 * Build the version-4 layout from an exact preserved version-3 snapshot. Double
 * both grid dimensions, assign two rigid plates, and retain the movement clock,
 * RNG and all turn counters. This pure operation never advances or saves a turn.
 */
import type { Cell, Coordinate, World } from './world.ts';
import type { Plate } from './tectonics.ts';
import { countIslands } from './worldcraft.ts';

// Nineteen connected cells, deliberately different from the existing island.
const easternShape = ['  #  ', ' ### ', '#### ', ' ####', '  ###', ' ### ', '  #  '];

/** Make the approved enlarged map and give each ocean cell its nearest island's plate. */
export function expansionLayout(before: World): { grid: Cell[][]; plates: Plate[]; owners: number[][] } {
  const grid: Cell[][] = Array.from({ length: before.grid.length * 2 }, (_, r) =>
    Array.from({ length: before.grid[0].length * 2 }, (_, c) => before.grid[r]?.[c] ?? 0));
  const west: Coordinate[] = [];
  before.grid.forEach((row, r) => row.forEach((cell, c) => { if (cell) west.push([r, c]); }));
  const east: Coordinate[] = [];
  easternShape.forEach((row, r) => [...row].forEach((cell, c) => {
    if (cell === '#') { grid[r + 2][c + 33] = 1; east.push([r + 2, c + 33]); }
  }));
  const plates: Plate[] = [
    { id: 0, name: 'Western Plate', direction: [0, 1] },
    { id: 1, name: 'Eastern Plate', direction: [0, -1] },
  ];
  const owners = grid.map((row, r) => row.map((_, c) => {
    const distance = (land: Coordinate[]) => Math.min(...land.map(([lr, lc]) => Math.abs(lr - r) + Math.abs(lc - c)));
    return distance(west) <= distance(east) ? 0 : 1;
  }));
  return { grid, plates, owners };
}

/** Apply the authorized expansion once, preserving the complete world that preceded it. */
export function expandWorld(before: World, at: string): World {
  if (before.version !== 3 || !before.tectonics || before.expansion) {
    throw new Error('World expansion is allowed once, from the three-plate version-3 world.');
  }
  if (before.grid.length !== 14 || before.grid[0].length !== 24 || countIslands(before) !== 1 ||
      before.grid.flat().filter(cell => cell === 1).length !== 19 || before.forest.length !== 19) {
    throw new Error('Expansion requires the existing 24 by 14 world with one fully forested, 19-cell island.');
  }
  if (!Number.isFinite(Date.parse(at)) || new Date(at).toISOString() !== at ||
      at < (before.lastAdvancedAt ?? before.createdAt) || at < before.tectonics.activatedAt) {
    throw new Error('Expansion time cannot precede the saved world.');
  }
  const next = structuredClone(before);
  const layout = expansionLayout(before);
  next.version = 4;
  next.expansion = { at, before: structuredClone(before) };
  next.grid = layout.grid;
  next.tectonics = { ...next.tectonics!, plates: layout.plates, owners: layout.owners, lastStep: [] };
  return next;
}
