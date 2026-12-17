/*
 * Plain language:
 * Advance the shared world from a local command or GitHub Actions, then save
 * its counters and a factual Chronicle entry. A check-only command reads both.
 *
 * Technical role:
 * This Node CLI accepts a turn count, --scheduled or --check and calls the pure
 * simulation functions. Validate the JSON, island count and Chronicle turn;
 * use a local writer lock and temporary files when replacing the saved pair.
 * The two replacements are not one filesystem transaction. The workflow handles
 * Git commits and deployment; this module exports file operations for tests.
 */
import { closeSync, openSync, readFileSync, renameSync, unlinkSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { advanceWorld, pendingScheduledTurns } from '../src/simulation.ts';
import { validateWorld } from '../src/world.ts';
import { countIslands } from '../src/worldcraft.ts';

type Advancement = { mode: 'manual'; turns: number } | { mode: 'automatic' };

export function readWorldFiles(directory: string) {
  const worldText = readFileSync(join(directory, 'data/world.json'), 'utf8');
  const chronicle = readFileSync(join(directory, 'CHRONICLE.md'), 'utf8');
  const world: unknown = JSON.parse(worldText);
  validateWorld(world);
  if (countIslands(world) !== 3) throw new Error('Day Zero must contain exactly three islands.');
  const recordedTurns = [...chronicle.matchAll(/^Turn: (\d+)\.\r?$/gm)];
  if (Number(recordedTurns.at(-1)?.[1] ?? -1) !== world.turn) {
    throw new Error('World and Chronicle disagree. Restore both from the same successful Git commit before advancing.');
  }
  return { world, worldText, chronicle };
}

// Local commands use one lock. GitHub additionally serializes all main-branch
// writers and publishes these two files in one Git commit.
export function advanceFiles(directory: string, request: Advancement, now = new Date()): number {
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
  try {
    const { world, worldText, chronicle } = readWorldFiles(directory);
    const turns = request.mode === 'automatic' ? pendingScheduledTurns(world, now) : request.turns;
    const next = advanceWorld(world, turns);
    if (turns === 0) return 0; // A duplicate scheduled check writes nothing.
    const timestamp = now.toISOString();
    if (timestamp < world.createdAt || (world.lastAdvancedAt !== null && timestamp < world.lastAdvancedAt)) {
      throw new Error('Advancement time cannot precede creation or the last successful advancement.');
    }
    next.lastAdvancedAt = timestamp;
    if (request.mode === 'automatic') next.scheduledTurns += turns;
    validateWorld(next);

    const label = request.mode === 'automatic' ? 'Automatic advancement' : 'Manual advancement';
    const entry = `\n## ${timestamp} — ${label}\n\n` +
      `${turns.toLocaleString('en-US')} ${turns === 1 ? 'turn passed' : 'turns passed'} (${world.turn.toLocaleString('en-US')} → ${next.turn.toLocaleString('en-US')}). The land and ocean are unchanged.\n\n` +
      `Turn: ${next.turn}.\n`;
    // Prepare both files before replacing either. A normal write error rolls
    // back; a killed process is detected by the lock/Chronicle check next time.
    writeFileSync(worldTemp, JSON.stringify(next, null, 2) + '\n', { flag: 'wx' });
    worldTempOwned = true;
    writeFileSync(chronicleTemp, chronicle.trimEnd() + '\n' + entry, { flag: 'wx' });
    chronicleTempOwned = true;
    let worldReplaced = false;
    try {
      renameSync(worldTemp, worldPath);
      worldTempOwned = false;
      worldReplaced = true;
      renameSync(chronicleTemp, chroniclePath);
      chronicleTempOwned = false;
    } catch (error) {
      if (worldReplaced) writeFileSync(worldPath, worldText);
      throw error;
    }
    return turns;
  } finally {
    try {
      if (worldTempOwned) unlinkSync(worldTemp);
      if (chronicleTempOwned) unlinkSync(chronicleTemp);
    } finally {
      closeSync(lock);
      unlinkSync(lockPath);
    }
  }
}

function main(): void {
  const directory = dirname(dirname(fileURLToPath(import.meta.url)));
  const args = process.argv.slice(2);
  if (args.length === 1 && args[0] === '--check') {
    const { world } = readWorldFiles(directory);
    console.log(`Clio is valid: turn ${world.turn}, ${countIslands(world)} islands.`);
    return;
  }
  let request: Advancement;
  if (args.length === 1 && args[0] === '--scheduled') request = { mode: 'automatic' };
  else if (args.length === 1 && /^[1-9]\d*$/.test(args[0])) request = { mode: 'manual', turns: Number(args[0]) };
  else throw new Error('Usage: npm run advance -- <positive turns> | --scheduled | --check');
  const turns = advanceFiles(directory, request);
  console.log(turns === 0 ? 'No scheduled turns are due; saved files are unchanged.' : `Clio advanced ${turns} turns (${request.mode}). World and Chronicle saved.`);
}

if (process.argv[1] && import.meta.url === pathToFileURL(resolve(process.argv[1])).href) {
  try { main(); }
  catch (error) {
    console.error('Clio advancement failed:', error);
    process.exitCode = 1;
  }
}
