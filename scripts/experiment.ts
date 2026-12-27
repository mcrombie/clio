/*
 * Plain language:
 * Try future turns on a copy of the world and print what happened. An experiment
 * can use its own seed and never becomes part of the canonical universe.
 *
 * Technical role:
 * Read the saved pair, clone its World, optionally replace only the copy's RNG,
 * and call the same pure advanceWorld used by canonical runs. Print JSON with
 * coverage and actual events; this CLI has no save, commit or deployment path.
 */
import { dirname, resolve } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import type { World } from '../src/world.ts';
import { isRandomState } from '../src/random.ts';
import { advanceWorld } from '../src/simulation.ts';
import { readWorldFiles } from './advance.ts';

/**
 * Simulate turns on a copy, optionally giving that copy its own random seed.
 * Return the result and coverage summary without saving or changing the input.
 */
export function runExperiment(world: World, turns: number, seed?: number) {
  const copy = structuredClone(world);
  if (seed !== undefined) {
    if (!isRandomState(seed)) throw new Error('Experimental seed must be an integer from 1 to 4294967295.');
    copy.rng = { seed, state: seed };
    // This is a synthetic fork, never a canonical migration or historical source.
    // Keep the copy's origin seed consistent with its experimental seed too.
    /** Keep only this disposable fork's preserved predecessor seeds consistent. */
    const reseedSnapshot = (snapshot: World): void => {
      snapshot.rng.seed = seed;
      if (snapshot.turn === 0) snapshot.rng.state = seed;
      if (snapshot.tectonics) reseedSnapshot(snapshot.tectonics.origin);
      if (snapshot.expansion) reseedSnapshot(snapshot.expansion.before);
      if (snapshot.elevation) reseedSnapshot(snapshot.elevation.before);
      if (snapshot.cycle) reseedSnapshot(snapshot.cycle.before);
      if (snapshot.globe) reseedSnapshot(snapshot.globe.before);
    };
    reseedSnapshot(copy);
  }
  const result = advanceWorld(copy, turns);
  const landTiles = copy.grid.reduce((sum, row) => sum + row.filter(cell => cell === 1).length, 0);
  return {
    ...result,
    summary: {
      experiment: true, startingTurn: world.turn, resultingTurn: result.world.turn,
      seed: copy.rng.seed, forestTiles: result.world.forest.length, landTiles,
      landCoveragePercent: Number((100 * result.world.forest.length / landTiles).toFixed(2)),
      events: result.events,
      ...(result.plateEvents ? { plateEvents: result.plateEvents } : {}),
      ...(result.elevationEvents ? { elevationEvents: result.elevationEvents } : {}),
      ...(result.cycleEvents ? { cycleEvents: result.cycleEvents } : {}),
      ...(result.globeEvents ? { globeEvents: result.globeEvents } : {}),
    },
  };
}

/** Parse the experiment arguments, read the saved world and print the copy's results. */
function main(): void {
  const args = process.argv.slice(2);
  if ((args.length !== 1 && !(args.length === 3 && args[1] === '--seed' && /^[1-9]\d*$/.test(args[2]))) || !/^(0|[1-9]\d*)$/.test(args[0])) {
    throw new Error('Usage: npm run experiment -- <turns> [--seed <1..4294967295>]');
  }
  const directory = dirname(dirname(fileURLToPath(import.meta.url)));
  const { world } = readWorldFiles(directory);
  console.log(JSON.stringify(runExperiment(world, Number(args[0]), args[2] === undefined ? undefined : Number(args[2])).summary, null, 2));
}

if (process.argv[1] && import.meta.url === pathToFileURL(resolve(process.argv[1])).href) {
  try { main(); }
  catch (error) { console.error('Clio experiment failed:', error); process.exitCode = 1; }
}
