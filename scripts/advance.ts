/*
 * Plain language:
 * Advance the shared world from a local command or GitHub Actions, then save
 * its counters and the day's factual Chronicle entry. Refreshing the Chronicle
 * alone records real calendar days without adding simulation turns.
 *
 * Technical role:
 * Accept an expected turn for manual batches, explicit migration/activation, or
 * history-only checks. Validate committed continuity, forest events and RNG;
 * use a local writer lock and temporary files when replacing the saved pair.
 * The two replacements are not one filesystem transaction. The workflow handles
 * Git commits and deployment; this module exports file operations for tests.
 */
import { closeSync, existsSync, openSync, readFileSync, renameSync, unlinkSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { advanceWorld, pendingScheduledTurns } from '../src/simulation.ts';
import { migrateDayZero, validateWorld } from '../src/world.ts';
import { countIslands } from '../src/worldcraft.ts';
import { readChronicle, updateChronicle } from '../src/technical-chronicle.ts';
import { assertHistoryContinues, checkCommittedHistory } from './canonical.ts';
import { activateTectonics } from '../src/tectonics.ts';
import { expandWorld } from '../src/world-expansion.ts';
import { enableElevation } from '../src/elevation.ts';
import { enablePlateCycle } from '../src/plate-cycle.ts';
import { enableGlobe } from '../src/globe.ts';

type Advancement = { mode: 'manual'; turns: number; expectedTurn: number }
  | { mode: 'automatic' } | { mode: 'chronicle' } | { mode: 'migrate' }
  | { mode: 'activate' | 'tectonics' | 'expand' | 'elevation' | 'cycle' | 'globe'; expectedTurn: number };

/**
 * Load the saved world and technical Chronicle as a validated pair. Stop when
 * an unfinished save or disagreement between the files needs investigation.
 */
export function readWorldFiles(directory: string, options: { migrate?: boolean; ownsLock?: boolean } = {}) {
  if ((!options.ownsLock && existsSync(join(directory, '.clio-advance.lock'))) ||
      existsSync(join(directory, 'data/world.json.tmp')) || existsSync(join(directory, 'CHRONICLE.md.tmp'))) {
    throw new Error('A pending or interrupted save needs review before reading or publishing canonical state. Preserve the lock and temporary files.');
  }
  const worldText = readFileSync(join(directory, 'data/world.json'), 'utf8');
  const chronicle = readFileSync(join(directory, 'CHRONICLE.md'), 'utf8');
  const parsed: unknown = JSON.parse(worldText);
  const world = options.migrate ? migrateDayZero(parsed) : parsed;
  validateWorld(world);
  if (world.turn > 0 && world.lastAdvancedAt === null) throw new Error('An advanced saved world needs its last successful advancement timestamp.');
  if (countIslands(world.tectonics?.origin ?? world) !== 3) throw new Error('Day Zero must contain exactly three islands.');
  readChronicle(world, chronicle);
  return { world, worldText, chronicle };
}

/**
 * Carry out a requested advancement or history refresh, then save the checked
 * world/Chronicle pair. Return the number of turns added. A local lock prevents
 * overlapping writes; GitHub also serializes jobs and commits the pair together.
 */
export function advanceFiles(directory: string, request: Advancement, now = new Date(), options: { canonical?: boolean } = {}): number {
  const lockPath = join(directory, '.clio-advance.lock');
  let lock: number;
  try { lock = openSync(lockPath, 'wx'); }
  catch (error) {
    throw new Error('Cannot acquire .clio-advance.lock. Another advancement may be running; inspect before removing a stale lock.', { cause: error });
  }
  const worldPath = join(directory, 'data/world.json');
  const chroniclePath = join(directory, 'CHRONICLE.md');
  const worldTemp = `${worldPath}.tmp`;
  const chronicleTemp = `${chroniclePath}.tmp`;
  let worldTempOwned = false;
  let chronicleTempOwned = false;
  let preserveLock = false;
  try {
    const { world, worldText, chronicle } = readWorldFiles(directory, { migrate: request.mode === 'migrate', ownsLock: true });
    if (options.canonical) checkCommittedHistory(directory, world, chronicle, true);
    if ('expectedTurn' in request && request.expectedTurn !== world.turn) {
      throw new Error(`Expected turn ${request.expectedTurn}, found ${world.turn}. Review the saved result before retrying.`);
    }
    const turns = request.mode === 'automatic' ? pendingScheduledTurns(world, now)
      : request.mode === 'manual' ? request.turns : 0;
    const result = advanceWorld(world, turns);
    const { events, plateEvents, elevationEvents, cycleEvents, globeEvents } = result;
    const next = request.mode === 'tectonics' ? activateTectonics(world, now.toISOString())
      : request.mode === 'expand' ? expandWorld(world, now.toISOString())
      : request.mode === 'elevation' ? enableElevation(world, now.toISOString())
      : request.mode === 'cycle' ? enablePlateCycle(world, now.toISOString())
      : request.mode === 'globe' ? enableGlobe(world, now.toISOString()) : result.world;
    if (request.mode === 'activate') {
      if (world.automationStartedAt !== null) throw new Error('Automation already has an activation anchor; it cannot be reset.');
      const timestamp = now.toISOString();
      if (timestamp < world.createdAt || (world.lastAdvancedAt !== null && timestamp < world.lastAdvancedAt)) {
        throw new Error('Activation time cannot precede creation or the last advancement.');
      }
      next.automationStartedAt = timestamp;
    }
    const nextChronicle = request.mode === 'migrate' ? chronicle : updateChronicle(world, chronicle, now,
      request.mode === 'manual' || request.mode === 'automatic' ? { mode: request.mode, turns } : undefined, events,
      { plateEvents, elevationEvents, cycleEvents, globeEvents, activated: request.mode === 'tectonics' ? next : undefined,
        expanded: request.mode === 'expand' ? next : undefined, elevated: request.mode === 'elevation' ? next : undefined,
        cycled: request.mode === 'cycle' ? next : undefined, globed: request.mode === 'globe' ? next : undefined });
    const saveWorld = turns > 0 || request.mode === 'activate' || request.mode === 'tectonics' || request.mode === 'expand' || request.mode === 'elevation' || request.mode === 'cycle' || request.mode === 'globe' ||
      (request.mode === 'migrate' && JSON.parse(worldText).version === 1);
    if (!saveWorld && nextChronicle === chronicle) return 0;
    if (turns > 0) {
      const timestamp = now.toISOString();
      if (timestamp < world.createdAt || (world.lastAdvancedAt !== null && timestamp < world.lastAdvancedAt)) {
        throw new Error('Advancement time cannot precede creation or the last successful advancement.');
      }
      if (world.tectonics && timestamp < world.tectonics.activatedAt) throw new Error('Advancement cannot precede plate activation.');
      if (world.expansion && timestamp < world.expansion.at) throw new Error('Advancement cannot precede world expansion.');
      if (world.elevation && timestamp < world.elevation.activatedAt) throw new Error('Advancement cannot precede elevation activation.');
      if (world.cycle && timestamp < world.cycle.activatedAt) throw new Error('Advancement cannot precede plate-cycle activation.');
      if (world.globe && timestamp < world.globe.activatedAt) throw new Error('Advancement cannot precede globe activation.');
      next.lastAdvancedAt = timestamp;
      if (request.mode === 'automatic') next.scheduledTurns += turns;
    }
    validateWorld(next);
    readChronicle(next, nextChronicle);
    assertHistoryContinues(world, chronicle, next, nextChronicle);

    // Prepare both files before replacing either. A normal write error rolls
    // back; a killed process is detected by the lock/Chronicle check next time.
    if (saveWorld) {
      writeFileSync(worldTemp, JSON.stringify(next, null, 2) + '\n', { flag: 'wx' });
      worldTempOwned = true;
    }
    writeFileSync(chronicleTemp, nextChronicle, { flag: 'wx' });
    chronicleTempOwned = true;
    let worldReplaced = false;
    try {
      if (saveWorld) {
        renameSync(worldTemp, worldPath);
        worldTempOwned = false;
        worldReplaced = true;
      }
      renameSync(chronicleTemp, chroniclePath);
      chronicleTempOwned = false;
    } catch (error) {
      if (worldReplaced) {
        try { writeFileSync(worldPath, worldText); }
        catch (recoveryError) {
          preserveLock = true;
          throw new AggregateError([error, recoveryError], 'Save and technical rollback failed. Lock retained: stop for explicit recovery review.');
        }
      }
      throw error;
    }
    return turns;
  } finally {
    try {
      if (worldTempOwned) unlinkSync(worldTemp);
      if (chronicleTempOwned) unlinkSync(chronicleTemp);
    } finally {
      closeSync(lock);
      if (!preserveLock) unlinkSync(lockPath);
    }
  }
}

/** Read the command-line request, run its canonical checks or writes, and report the result. */
function main(): void {
  const directory = dirname(dirname(fileURLToPath(import.meta.url)));
  const args = process.argv.slice(2);
  if (args.length === 1 && args[0] === '--check') {
    const { world, chronicle } = readWorldFiles(directory);
    checkCommittedHistory(directory, world, chronicle);
    console.log(`Clio is valid: turn ${world.turn}, ${countIslands(world)} islands, ${world.forest.length} forest tiles.`);
    return;
  }
  let request: Advancement;
  if (args.length === 1 && args[0] === '--chronicle') request = { mode: 'chronicle' };
  else if (args.length === 1 && args[0] === '--scheduled') request = { mode: 'automatic' };
  else if (args.length === 1 && args[0] === '--migrate') request = { mode: 'migrate' };
  else if (args.length === 3 && args[1] === '--expect-turn' && /^(0|[1-9]\d*)$/.test(args[2])) {
    const expectedTurn = Number(args[2]);
    if (args[0] === '--activate-schedule') request = { mode: 'activate', expectedTurn };
    else if (args[0] === '--activate-tectonics') request = { mode: 'tectonics', expectedTurn };
    else if (args[0] === '--expand-world') request = { mode: 'expand', expectedTurn };
    else if (args[0] === '--activate-elevation') request = { mode: 'elevation', expectedTurn };
    else if (args[0] === '--activate-plate-cycle') request = { mode: 'cycle', expectedTurn };
    else if (args[0] === '--activate-globe') request = { mode: 'globe', expectedTurn };
    else if (/^[1-9]\d*$/.test(args[0])) request = { mode: 'manual', turns: Number(args[0]), expectedTurn };
    else throw new Error('Usage: provide positive turns, --activate-schedule, --activate-tectonics, --expand-world, --activate-elevation, --activate-plate-cycle or --activate-globe before --expect-turn.');
  } else throw new Error('Usage: npm run advance -- <positive turns> --expect-turn <current turn> | --activate-schedule --expect-turn <current turn> | --activate-tectonics --expect-turn <current turn> | --expand-world --expect-turn <current turn> | --activate-elevation --expect-turn <current turn> | --activate-plate-cycle --expect-turn <current turn> | --activate-globe --expect-turn <current turn> | --migrate | --chronicle | --scheduled | --check');
  const turns = advanceFiles(directory, request, new Date(), { canonical: true });
  if (request.mode === 'migrate') console.log('World format migrated; no simulation turns were added.');
  else if (request.mode === 'globe') console.log('Globe wrapping enabled; headings preserved, edge and ten-step reversals retired. No turns added.');
  else if (request.mode === 'cycle') console.log('Plate collision cycle enabled with zero counted encounters. No turns or movement added.');
  else if (request.mode === 'elevation') console.log('Elevation enabled prospectively. All existing land starts as lowland; no turns added.');
  else if (request.mode === 'expand') console.log('World enlarged to 48 by 28 with two plates and a new barren eastern island. No turns added.');
  else if (request.mode === 'tectonics') console.log('Simple tectonics activated. No turns added; the next turn begins accumulating plate movement.');
  else if (request.mode === 'activate') console.log('Automation anchor saved. No turns added; enable the workflow only after approval.');
  else console.log(turns === 0 ? 'Daily Chronicle refreshed; no simulation turns were added.' : `Clio advanced ${turns} turns (${request.mode}). World and daily Chronicle saved; commit this result before another advancement.`);
}

if (process.argv[1] && import.meta.url === pathToFileURL(resolve(process.argv[1])).href) {
  try { main(); }
  catch (error) {
    console.error('Clio advancement failed:', error);
    process.exitCode = 1;
  }
}
