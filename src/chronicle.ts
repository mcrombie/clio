/*
 * Plain language:
 * Keep one factual Chronicle entry for each real calendar day. Add together the
 * turns recorded that day, keep its story text, and fill quiet days after gaps.
 *
 * Technical role:
 * Convert an instant to the world's calendar date, independently of turn counts.
 * Read and validate the Markdown's headings and counter lines, then update its
 * owned Status, Turns, Summary and Turn lines. This module does not write files
 * or advance the simulation; the CLI saves its output alongside world.json.
 */
import type { World } from './world.ts';

const DAY_MS = 24 * 60 * 60 * 1000;
const turnLine = /^Turns: (\d+) → (\d+) \((\d+) manual, (\d+) automatic\)\.$/m;

export function calendarDay(world: World, now: Date): number {
  if (!Number.isFinite(now.getTime())) throw new Error('Invalid Chronicle timestamp.');
  const parts = new Intl.DateTimeFormat('en-US', {
    timeZone: world.calendar.timeZone, year: 'numeric', month: '2-digit', day: '2-digit',
  }).formatToParts(now);
  const part = (type: string) => parts.find(value => value.type === type)!.value;
  const date = `${part('year')}-${part('month')}-${part('day')}`;
  // Subtract calendar dates in UTC, so a daylight-saving day need not be 24 hours.
  return (Date.parse(`${date}T00:00:00Z`) - Date.parse(`${world.calendar.dayZero}T00:00:00Z`)) / DAY_MS;
}

export function dayHeading(world: World, day: number): string {
  const date = new Date(Date.parse(`${world.calendar.dayZero}T00:00:00Z`) + day * DAY_MS);
  const label = date.toLocaleDateString('en-US', { timeZone: 'UTC', year: 'numeric', month: 'long', day: 'numeric' });
  return `Day ${day === 0 ? 'Zero' : day} — ${label}`;
}

export function readChronicle(world: World, markdown: string) {
  const [introduction, ...sections] = markdown.replace(/\r\n/g, '\n').trimEnd().split(/^## /m);
  if (sections.length === 0) throw new Error('The Chronicle needs a Day Zero entry.');
  let previousTurn = 0;
  let automaticTotal = 0;
  const days = sections.map((text, day) => {
    if (text.split('\n')[0] !== dayHeading(world, day)) {
      throw new Error('Chronicle days must be consecutive, starting with Day Zero.');
    }
    const counters = text.match(turnLine);
    const ending = text.match(/^Turn: (\d+)\.$/m);
    if (!counters || !ending || (text.match(/^Turns:/gm) ?? []).length !== 1 ||
        (text.match(/^Turn:/gm) ?? []).length !== 1 ||
        (text.match(/^Status:/gm) ?? []).length !== 1 || !/^Status: (?:In progress|Complete)\.$/m.test(text) ||
        (text.match(/^Summary: .+$/gm) ?? []).length !== 1) {
      throw new Error('Each Chronicle day needs one Status, Turns, Summary and Turn line.');
    }
    const [start, end, manual, automatic] = counters.slice(1).map(Number);
    if (![start, end, manual, automatic].every(value => Number.isSafeInteger(value) && value >= 0) ||
        start !== previousTurn || end - start !== manual + automatic || Number(ending[1]) !== end) {
      throw new Error('The Chronicle contains an inconsistent turn range.');
    }
    previousTurn = end;
    automaticTotal += automatic;
    return { day, text, start, end, manual, automatic };
  });
  if (previousTurn !== world.turn || automaticTotal !== world.scheduledTurns) {
    throw new Error('World and Chronicle disagree. Restore both from the same successful Git commit before updating.');
  }
  return { introduction, days };
}

export function updateChronicle(
  world: World,
  markdown: string,
  now: Date,
  advancement: { mode: 'manual' | 'automatic'; turns: number } = { mode: 'manual', turns: 0 },
): string {
  const { introduction, days } = readChronicle(world, markdown);
  const today = calendarDay(world, now);
  if (today < days.length - 1) throw new Error('Chronicle time cannot precede its latest recorded day.');
  if (!Number.isSafeInteger(advancement.turns) || advancement.turns < 0 ||
      !Number.isSafeInteger(world.turn + advancement.turns)) {
    throw new Error('Chronicle turns must be nonnegative safe integers without overflow.');
  }
  // No saved advancement happened during these missing days: the file pair was
  // validated above. Record zero turns rather than moving today's work backward.
  for (let day = days.length; day <= today; day++) {
    const start = days.at(-1)!.end;
    days.push({
      day, start, end: start, manual: 0, automatic: 0,
      text: `${dayHeading(world, day)}\n\nStatus: In progress.\nTurns: ${start} → ${start} (0 manual, 0 automatic).\nSummary: No turns recorded so far. The land and ocean are unchanged.\nTurn: ${start}.\n`,
    });
  }
  const current = days.at(-1)!;
  current[advancement.mode] += advancement.turns;
  current.end += advancement.turns;
  const entries = days.map(entry => {
    const complete = entry.day < today;
    const count = entry.end - entry.start;
    const passage = count === 0
      ? (complete ? 'No turns were recorded.' : 'No turns recorded so far.')
      : `${count.toLocaleString('en-US')} ${count === 1 ? 'turn' : 'turns'} ${complete ? 'passed' : 'recorded so far'}.`;
    // Keep authored story paragraphs intact; only these four lines are managed.
    return '## ' + entry.text.trimEnd()
      .replace(/^Status: .+$/m, `Status: ${complete ? 'Complete' : 'In progress'}.`)
      .replace(turnLine, `Turns: ${entry.start} → ${entry.end} (${entry.manual} manual, ${entry.automatic} automatic).`)
      .replace(/^Summary: .+$/m, `Summary: ${passage} The land and ocean ${complete ? 'remained' : 'are'} unchanged.`)
      .replace(/^Turn: \d+\.$/m, `Turn: ${entry.end}.`);
  });
  return introduction.trimEnd() + '\n\n' + entries.join('\n\n') + '\n';
}
