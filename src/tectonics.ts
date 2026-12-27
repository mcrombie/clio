/*
 * Plain language:
 * Carry islands, forests and seafloor on slowly moving plates. Land
 * keeps its shape: collisions stop whole plates. After globe activation, land
 * continues across the longitude seam instead of stopping at a map edge.
 *
 * Technical role:
 * Rigid-plates-v1 accumulates integer twentieths of a cell, resolves all land
 * proposals together, then remaps crust. Ocean overlaps favor the lower plate
 * ID; exposed gaps become water assigned to the nearest surviving crust cell.
 * Preserve bounded movement for old worlds and wrap the east/west pair on the
 * activated globe. Both models transport heights. The separate elevation
 * rule handles uplift; movement has no subduction or random draws.
 */
import type { Cell, Coordinate, World } from './world.ts';
import { surfaceCoordinate, surfaceDistance } from './surface.ts';

export const PLATE_PERIOD = 20;
export const PLATE_MODEL = 'rigid-plates-v1';
export interface Plate {
  id: number;
  name: string;
  direction: Coordinate;
}
export interface PlateEvent {
  turn: number;
  plate: number;
  outcome: 'moved' | 'blocked-edge' | 'blocked-collision';
  /** Cycle-era steps retain the attempted direction even if the plate then reverses. */
  direction?: Coordinate;
  /** Land crossing the longitude seam is transported, never duplicated. */
  wrappedLand?: number;
}
export interface Tectonics {
  model: typeof PLATE_MODEL;
  activatedAt: string;
  /** The untouched version-2 snapshot protects the old map and literary sources. */
  origin: World;
  plates: Plate[];
  owners: number[][];
  progress: number;
  lastStep: PlateEvent[];
}

/** Find each original island in row order; a whole island belongs to one plate. */
function islandCells(grid: Cell[][]): Coordinate[][] {
  const visited = new Set<string>();
  const islands: Coordinate[][] = [];
  for (let r = 0; r < grid.length; r++) for (let c = 0; c < grid[0].length; c++) {
    if (!grid[r][c] || visited.has(`${r},${c}`)) continue;
    const island: Coordinate[] = [];
    const queue: Coordinate[] = [[r, c]];
    visited.add(`${r},${c}`);
    for (let i = 0; i < queue.length; i++) {
      const [row, column] = queue[i];
      island.push([row, column]);
      for (const [dr, dc] of [[-1, 0], [1, 0], [0, -1], [0, 1]]) {
        const at: Coordinate = [row + dr, column + dc];
        if (grid[at[0]]?.[at[1]] === 1 && !visited.has(at.join(','))) {
          visited.add(at.join(',')); queue.push(at);
        }
      }
    }
    islands.push(island);
  }
  return islands;
}

/** Assign ocean to its nearest island, breaking equal distances by plate ID. */
export function initialPlates(grid: Cell[][]): { plates: Plate[]; owners: number[][] } {
  const islands = islandCells(grid);
  if (islands.length !== 3) throw new Error('Plate activation requires the three founding islands.');
  const directions: Coordinate[] = [[0, 1], [0, -1], [-1, 0]];
  const plates = islands.map((_, id) => ({ id, name: `Plate ${id + 1}`, direction: directions[id] }));
  const owners = grid.map((row, r) => row.map((_, c) => {
    let best = Infinity;
    let owner = 0;
    islands.forEach((island, id) => {
      const distance = Math.min(...island.map(([ir, ic]) => Math.abs(ir - r) + Math.abs(ic - c)));
      if (distance < best) { best = distance; owner = id; }
    });
    return owner;
  }));
  return { plates, owners };
}

/** Enable new rules prospectively, retaining the complete earlier snapshot. */
export function activateTectonics(world: World, activatedAt: string): World {
  if (world.version !== 2 || world.tectonics || world.turn < 1) throw new Error('Tectonics can be activated once, after the First Planting.');
  if (!Number.isFinite(Date.parse(activatedAt)) || new Date(activatedAt).toISOString() !== activatedAt ||
      activatedAt < (world.lastAdvancedAt ?? world.createdAt)) throw new Error('Invalid tectonic activation timestamp.');
  const next = structuredClone(world);
  next.version = 3;
  next.tectonics = { model: PLATE_MODEL, activatedAt, origin: structuredClone(world),
    ...initialPlates(world.grid), progress: 0, lastStep: [] };
  return next;
}

/** Turn a cardinal direction into a readable label and arrow for the map. */
export function plateDirection([row, column]: Coordinate): string {
  return row < 0 ? 'north ↑' : row > 0 ? 'south ↓' : column < 0 ? 'west ←' : 'east →';
}

/** Look up fixed-direction history; cycle-era steps carry their own attempted direction. */
export function tectonicsAtTurn(world: World, turn: number): Tectonics | undefined {
  if (world.globe) {
    if (turn > world.globe.before.turn) throw new Error('Globe-era directions must come from the recorded plate step.');
    return tectonicsAtTurn(world.globe.before, turn);
  }
  if (world.cycle) {
    if (turn > world.cycle.before.turn) throw new Error('Cycle-era directions must come from the recorded plate step.');
    return tectonicsAtTurn(world.cycle.before, turn);
  }
  return world.expansion && turn <= world.expansion.before.turn ? world.expansion.before.tectonics : world.tectonics;
}

/** Advance a copied world's plates before biological growth; never use its RNG. */
export function movePlates(world: World): PlateEvent[] {
  const state = world.tectonics;
  if (!state) return [];
  if (world.globe && state.plates.some(plate => plate.direction[0] !== 0 || Math.abs(plate.direction[1]) !== 1)) {
    throw new Error('This globe law moves the existing pair east/west; meridional plate rotations need a separate law.');
  }
  state.progress++;
  if (state.progress < PLATE_PERIOD) return [];
  state.progress = 0;
  const height = world.grid.length, width = world.grid[0].length;
  const land: { at: Coordinate; owner: number }[] = [];
  world.grid.forEach((row, r) => row.forEach((cell, c) => {
    if (cell) land.push({ at: [r, c], owner: state.owners[r][c] });
  }));
  const blocked = new Map<number, PlateEvent['outcome']>();
  const directions = new Map(state.plates.map(plate => [plate.id, plate.direction]));
  /** A blocked plate stays put, including when another blocked plate obstructs it. */
  const destination = (at: Coordinate, owner: number): Coordinate => {
    const [dr, dc] = blocked.has(owner) ? [0, 0] : directions.get(owner)!;
    const next: Coordinate = [at[0] + dr, at[1] + dc];
    return world.globe ? surfaceCoordinate(world, next)! : next;
  };
  /** Record a reason once so simultaneous conflict resolution is order independent. */
  const block = (id: number, reason: PlateEvent['outcome']) => {
    if (!blocked.has(id)) blocked.set(id, reason);
  };
  for (const cell of land) {
    const [r, c] = destination(cell.at, cell.owner);
    if (r < 0 || r >= height || c < 0 || c >= width) block(cell.owner, 'blocked-edge');
  }
  // Recompute after blocking: a cancelled move can obstruct another plate.
  let previousSize = -1;
  while (previousSize !== blocked.size) {
    previousSize = blocked.size;
    const targets = land.map(cell => destination(cell.at, cell.owner));
    const collisions = new Set<number>();
    for (let a = 0; a < land.length; a++) for (let b = a + 1; b < land.length; b++) {
      if (land[a].owner === land[b].owner) continue;
      const equal = (x: Coordinate, y: Coordinate) => x[0] === y[0] && x[1] === y[1];
      if (equal(targets[a], targets[b]) ||
          (equal(targets[a], land[b].at) && equal(targets[b], land[a].at))) {
        collisions.add(land[a].owner); collisions.add(land[b].owner);
      }
    }
    for (const id of collisions) block(id, 'blocked-collision');
  }
  const grid: Cell[][] = world.grid.map(row => row.map(() => 0));
  const heights = world.elevation?.heights.map(row => row.map(() => 0 as import('./elevation.ts').Height));
  const owners = world.grid.map(row => row.map(() => -1));
  for (let r = 0; r < height; r++) for (let c = 0; c < width; c++) {
    const owner = state.owners[r][c];
    const [nr, nc] = destination([r, c], owner);
    if (nr < 0 || nr >= height || nc < 0 || nc >= width) continue; // Only ocean can leave the map.
    const cell = world.grid[r][c];
    if (owners[nr][nc] === -1 || cell > grid[nr][nc] ||
        (cell === grid[nr][nc] && owner < owners[nr][nc])) {
      grid[nr][nc] = cell; owners[nr][nc] = owner;
      if (heights) heights[nr][nc] = world.elevation!.heights[r][c];
    }
  }
  const crust: { r: number; c: number; owner: number }[] = [];
  owners.forEach((row, r) => row.forEach((owner, c) => { if (owner >= 0) crust.push({ r, c, owner }); }));
  // Fill all gaps from the same snapshot, never from other newly filled gaps.
  for (let r = 0; r < height; r++) for (let c = 0; c < width; c++) if (owners[r][c] === -1) {
    let best = Infinity, owner = Infinity;
    for (const source of crust) {
      const distance = surfaceDistance(world, [r, c], [source.r, source.c]);
      if (distance < best || (distance === best && source.owner < owner)) {
        best = distance; owner = source.owner;
      }
    }
    owners[r][c] = owner;
  }
  world.forest = world.forest.map(at => destination(at, state.owners[at[0]][at[1]]));
  world.grid = grid;
  if (heights) world.elevation!.heights = heights;
  state.owners = owners;
  state.lastStep = [...state.plates].sort((a, b) => a.id - b.id).map(plate => {
    const wrappedLand = world.globe && !blocked.has(plate.id) ? land.filter(cell => cell.owner === plate.id &&
      (cell.at[1] + plate.direction[1] < 0 || cell.at[1] + plate.direction[1] >= width)).length : 0;
    return { turn: world.turn, plate: plate.id, outcome: blocked.get(plate.id) ?? 'moved',
      ...(world.cycle ? { direction: [...plate.direction] as Coordinate } : {}), ...(wrappedLand ? { wrappedLand } : {}) };
  });
  return structuredClone(state.lastStep);
}
