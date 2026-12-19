/*
 * Plain language:
 * Count the separate islands in a world's grid without changing its land or
 * water. The webpage displays this count and the CLI checks Day Zero's geography.
 *
 * Technical role:
 * countIslands uses a nested recursive depth-first search and a Set of coordinate
 * strings to visit each connected landmass. Only cardinal neighbors connect.
 * Time and worst-case space are O(rows * columns), including the recursion stack;
 * this recursive implementation is intended for the small Day Zero grid.
 */
import type { World } from './world.ts';

/**
 * Count separate landmasses without changing the grid. Land connects above,
 * below, left and right; touching only at a corner does not join two islands.
 */
export function countIslands(world: Pick<World, 'grid'>): number {
  const grid = world.grid;
  const visited = new Set<string>();
  let islands = 0;

  /** Mark all land reachable from this square so the outer scan counts it once. */
  function dfs(row: number, column: number): void {
    // Test boundaries before reading a cell, then stop at water or known land.
    if (row < 0 || row >= grid.length || column < 0 || column >= grid[row].length) return;
    const coordinate = `${row},${column}`;
    if (grid[row][column] === 0 || visited.has(coordinate)) return;

    // Mark before recursing so neighboring cells cannot send us around a cycle.
    visited.add(coordinate);
    dfs(row - 1, column);
    dfs(row + 1, column);
    dfs(row, column - 1);
    dfs(row, column + 1);
  }

  for (let row = 0; row < grid.length; row++) {
    for (let column = 0; column < grid[row].length; column++) {
      if (grid[row][column] === 1 && !visited.has(`${row},${column}`)) {
        islands++;
        dfs(row, column); // Visit this entire island before looking for another.
      }
    }
  }
  return islands;
}
