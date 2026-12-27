/*
 * Plain language:
 * Find the bare land touching the First Forest and try one small expansion.
 * Water separates islands; a diagonal contact does not let forest cross it.
 *
 * Technical role:
 * forestFrontier uses coordinate keys in a Set to deduplicate cardinal neighbors.
 * growForest updates only the caller's copied world, consuming its saved RNG.
 * Shared neighbors join active globe seams and poles without changing old maps.
 * Discovery order is stable: forest insertion order, then up/down/left/right.
 * Both frontier construction time and extra space are O(forest tiles).
 */
import type { Coordinate, World, WorldEvent } from './world.ts';
import { nextRandom } from './random.ts';
import { surfaceNeighbors } from './surface.ts';
import type { SurfaceMap } from './surface.ts';

export const GROWTH_PROBABILITY = 0.1;

/**
 * List the bare land directly touching the forest, with each candidate listed
 * once. Keep a stable order so saved random choices remain reproducible.
 */
export function forestFrontier(world: Pick<World, 'forest'> & SurfaceMap): Coordinate[] {
  const seen = new Set(world.forest.map(at => at.join(',')));
  const frontier: Coordinate[] = [];
  for (const [row, column] of world.forest) {
    for (const at of surfaceNeighbors(world, [row, column])) {
      const key = at.join(',');
      if (world.grid[at[0]]?.[at[1]] === 1 && !seen.has(key)) {
        seen.add(key);
        frontier.push(at);
      }
    }
  }
  return frontier;
}

/**
 * Try a 10% growth check when adjacent bare land exists, updating the caller's
 * world copy and random state. Return a growth event if a tile is added, or nothing.
 */
export function growForest(world: World): WorldEvent | undefined {
  const frontier = forestFrontier(world);
  if (frontier.length === 0) return; // A full island consumes no random draws.
  const chance = nextRandom(world.rng.state);
  world.rng.state = chance.state;
  if (chance.value >= GROWTH_PROBABILITY) return;
  const choice = nextRandom(world.rng.state);
  world.rng.state = choice.state;
  const at = frontier[Math.floor(choice.value * frontier.length)];
  world.forest.push(at);
  return { kind: 'growth', turn: world.turn, at: [...at] };
}
