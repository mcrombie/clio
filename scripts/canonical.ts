/*
 * Plain language:
 * Catch accidental rewinds, erased history and rerolled randomness before a
 * canonical save or publication. Git is an audit reference, not a reset menu.
 *
 * Technical role:
 * Compare saved pairs to committed Git state and verify forward transitions by
 * deterministic replay. Preserve existing event records and authored paragraphs.
 * Canonical writers require the last world save to be committed first. These
 * checks cannot prevent someone deliberately changing Git history or this code.
 */
import { execFileSync } from 'node:child_process';
import { isDeepStrictEqual } from 'node:util';
import { migrateDayZero } from '../src/world.ts';
import type { World } from '../src/world.ts';
import { readChronicle } from '../src/technical-chronicle.ts';
import { advanceWorld } from '../src/simulation.ts';
import { activateTectonics } from '../src/tectonics.ts';
import { expandWorld } from '../src/world-expansion.ts';
import { enableElevation } from '../src/elevation.ts';
import { enablePlateCycle } from '../src/plate-cycle.ts';
import { enableGlobe } from '../src/globe.ts';

/**
 * Check that a proposed saved world follows the earlier one under the same
 * rules, preserving recorded outcomes and completed daily text. A one-time
 * activation or expansion must retain the entire preceding world.
 */
export function assertHistoryContinues(before: World, beforeText: string, after: World, afterText: string): void {
  /** Stop all failed continuity checks with the same recovery instruction. */
  const fail = () => { throw new Error('Iron Man check failed: canonical history changed or rewound. Stop for explicit review; never reset or reroll.'); };
  if (after.turn < before.turn || after.scheduledTurns < before.scheduledTurns ||
      after.scheduledTurns - before.scheduledTurns > after.turn - before.turn ||
      before.createdAt !== after.createdAt || !isDeepStrictEqual(before.calendar, after.calendar) ||
      before.rng.seed !== after.rng.seed || after.version < before.version ||
      (before.automationStartedAt !== null && before.automationStartedAt !== after.automationStartedAt) ||
      (before.lastAdvancedAt !== null && (after.lastAdvancedAt === null || after.lastAdvancedAt < before.lastAdvancedAt)) ||
      (before.turn === after.turn && before.lastAdvancedAt !== after.lastAdvancedAt)) fail();
  const oldHistory = readChronicle(before, beforeText);
  const newHistory = readChronicle(after, afterText);
  if (!newHistory.introduction.trimEnd().startsWith(oldHistory.introduction.trimEnd())) fail();
  const activating = before.version === 2 && after.version === 3;
  const expanding = before.version === 3 && after.version === 4;
  const elevating = before.version === 4 && after.version === 5;
  const cycling = before.version === 5 && after.version === 6;
  const wrapping = before.version === 6 && after.version === 7;
  if ((activating || expanding || elevating || cycling || wrapping) && (before.turn !== after.turn || before.scheduledTurns !== after.scheduledTurns ||
      before.automationStartedAt !== after.automationStartedAt)) fail();
  const replay: ReturnType<typeof advanceWorld> = activating
    ? { world: activateTectonics(before, after.tectonics!.activatedAt), events: [], plateEvents: [] }
    : expanding ? { world: expandWorld(before, after.expansion!.at), events: [], plateEvents: [] }
    : elevating ? { world: enableElevation(before, after.elevation!.activatedAt), events: [], plateEvents: [], elevationEvents: [] }
    : cycling ? { world: enablePlateCycle(before, after.cycle!.activatedAt), events: [], plateEvents: [], elevationEvents: [], cycleEvents: [] }
    : wrapping ? { world: enableGlobe(before, after.globe!.activatedAt), events: [], plateEvents: [], elevationEvents: [], cycleEvents: [], globeEvents: [] }
    : advanceWorld(before, after.turn - before.turn);
  if (replay.world.version !== after.version || !isDeepStrictEqual(replay.world.expansion, after.expansion) ||
      !isDeepStrictEqual(replay.world.elevation, after.elevation) ||
      !isDeepStrictEqual(replay.world.cycle, after.cycle) ||
      !isDeepStrictEqual(replay.world.globe, after.globe) ||
      !isDeepStrictEqual(replay.world.forest, after.forest) || !isDeepStrictEqual(replay.world.rng, after.rng) ||
      !isDeepStrictEqual(replay.world.grid, after.grid) || !isDeepStrictEqual(replay.world.tectonics, after.tectonics) ||
      !isDeepStrictEqual([...oldHistory.events, ...replay.events], newHistory.events) ||
      !isDeepStrictEqual([...oldHistory.plateEvents, ...(replay.plateEvents ?? [])], newHistory.plateEvents) ||
      !isDeepStrictEqual([...oldHistory.elevationEvents, ...(replay.elevationEvents ?? [])], newHistory.elevationEvents) ||
      !isDeepStrictEqual([...oldHistory.cycleEvents, ...(replay.cycleEvents ?? [])], newHistory.cycleEvents) ||
      !isDeepStrictEqual([...oldHistory.globeEvents, ...(replay.globeEvents ?? [])], newHistory.globeEvents)) fail();
  /** Separate authored paragraphs from the daily fields managed by the updater. */
  const story = (text: string) => text.split('\n').filter(line => !/^(?:Status:|Turns:|Summary:|Turn:|Event:)/.test(line)).join('\n').trimEnd();
  for (const oldDay of oldHistory.days) {
    const next = newHistory.days[oldDay.day];
    if (!next || next.start !== oldDay.start || next.end < oldDay.end || next.manual < oldDay.manual ||
        next.automatic < oldDay.automatic || !story(next.text).startsWith(story(oldDay.text))) fail();
    if (/^Status: Complete\.$/m.test(oldDay.text) && next.text.trimEnd() !== oldDay.text.trimEnd()) fail();
    // Keep the exact committed wording of events as well as their parsed facts.
    const oldEvents = oldDay.text.split('\n').filter(line => line.startsWith('Event:'));
    const nextEvents = next.text.split('\n').filter(line => line.startsWith('Event:'));
    if (!isDeepStrictEqual(oldEvents, nextEvents.slice(0, oldEvents.length))) fail();
  }
}

/**
 * Read a world and Chronicle from a Git revision for comparison with today's
 * files. Allow a missing earlier world only when the caller marks it optional.
 */
function committedPair(directory: string, revision: string, optional = false) {
  /** Read one file from the chosen commit without changing the working checkout. */
  const git = (path: string) => execFileSync('git', ['show', `${revision}:${path}`], {
    cwd: directory, encoding: 'utf8', stdio: ['ignore', 'pipe', 'pipe'],
  });
  let worldText: string;
  try { worldText = git('data/world.json'); }
  catch (error) {
    if (optional) return null; // Root commit or the pre-reboot C# tree.
    throw new Error('Canonical commands require committed world files in this Git checkout.', { cause: error });
  }
  const value = JSON.parse(worldText);
  let chronicle = git('CHRONICLE.md').replace(/\r\n/g, '\n');
  const legacy = value.version === 1;
  const world = migrateDayZero(value);
  // The user explicitly authorized this founding-lore correction, not a new event.
  if (legacy) chronicle = chronicle.replace('The god Cromb created', 'The First God created');
  return { world, chronicle, legacy };
}

/**
 * Compare the working pair with Git's saved history and available parent.
 * Before another write, require the previous world result to be committed.
 */
export function checkCommittedHistory(directory: string, world: World, chronicle: string, writing = false): void {
  const head = committedPair(directory, 'HEAD')!;
  // A version-2 commit must also continue its parent; the version-1 migration is
  // checked against the actual Day Zero HEAD instead of reinterpreting older lore.
  if (!head.legacy) {
    const parent = committedPair(directory, 'HEAD^', true);
    if (parent && !parent.legacy) assertHistoryContinues(parent.world, parent.chronicle, head.world, head.chronicle);
  }
  assertHistoryContinues(head.world, head.chronicle, world, chronicle);
  if (writing && !isDeepStrictEqual(head.world, world)) {
    throw new Error('Commit the already saved canonical world and Chronicle before another advancement. Do not discard or reroll that saved result.');
  }
}
