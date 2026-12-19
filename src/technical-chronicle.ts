/*
 * Plain language:
 * Keep one factual Chronicle entry for each real calendar day. Add together the
 * turns and actual forest events, keep its story text, and fill quiet days.
 *
 * Technical role:
 * Convert an instant to the world's calendar date, independently of turn counts.
 * Validate daily counters and exact event turns/coordinates against the forest.
 * Append events and update owned Status, Turns, Summary and Turn lines. The CLI
 * saves the output; this module neither writes files nor advances the world.
 */
import { FIRST_FOREST_TILE } from './world.ts';
import type { Coordinate, World, WorldEvent } from './world.ts';
import { forestFrontier } from './forest.ts';

const DAY_MS = 24 * 60 * 60 * 1000;
const turnLine = /^Turns: (\d+) → (\d+) \((\d+) manual, (\d+) automatic\)\.$/m;
const eventLine = /^Event: (creator intervention|natural growth); turn (\d+); cell \((\d+), (\d+)\)\. .+$/;

/** Turn a planting or growth event into the exact line saved in the Chronicle. */
export function eventText(event: WorldEvent): string {
  const kind = event.kind === 'planting' ? 'creator intervention' : 'natural growth';
  const story = event.kind === 'planting'
    ? 'The First Planting: the First God planted the First Forest. Life entered the world for the first time.'
    : 'The First Forest expanded onto new land.';
  return `Event: ${kind}; turn ${event.turn}; cell (${event.at[0]}, ${event.at[1]}). ${story}`;
}

/**
 * Find which numbered day an instant belongs to in the world's timezone.
 * Count calendar dates from Day Zero, including daylight-saving date boundaries.
 */
export function calendarDay(world: World, now: Date): number {
  if (!Number.isFinite(now.getTime())) throw new Error('Invalid Chronicle timestamp.');
  const parts = new Intl.DateTimeFormat('en-US', {
    timeZone: world.calendar.timeZone, year: 'numeric', month: '2-digit', day: '2-digit',
  }).formatToParts(now);
  /** Pick the year, month or day from the timezone-adjusted date parts. */
  const part = (type: string) => parts.find(value => value.type === type)!.value;
  const date = `${part('year')}-${part('month')}-${part('day')}`;
  // Subtract calendar dates in UTC, so a daylight-saving day need not be 24 hours.
  return (Date.parse(`${date}T00:00:00Z`) - Date.parse(`${world.calendar.dayZero}T00:00:00Z`)) / DAY_MS;
}

/** Make the readable heading for a numbered day, including its calendar date. */
export function dayHeading(world: World, day: number): string {
  const date = new Date(Date.parse(`${world.calendar.dayZero}T00:00:00Z`) + day * DAY_MS);
  const label = date.toLocaleDateString('en-US', { timeZone: 'UTC', year: 'numeric', month: 'long', day: 'numeric' });
  return `Day ${day === 0 ? 'Zero' : day} — ${label}`;
}

/**
 * Read daily entries and events from Markdown, then check that their dates,
 * turn totals and reconstructed forest agree with the supplied world.
 */
export function readChronicle(world: World, markdown: string) {
  const [introduction, ...sections] = markdown.replace(/\r\n/g, '\n').trimEnd().split(/^## /m);
  if (sections.length === 0) throw new Error('The Chronicle needs a Day Zero entry.');
  let previousTurn = 0;
  let automaticTotal = 0;
  const events: WorldEvent[] = [];
  const recordedForest: Coordinate[] = [];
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
    const dayEvents = text.split('\n').filter(line => line.startsWith('Event:')).map(line => {
      const match = line.match(eventLine);
      if (!match) throw new Error('Malformed Chronicle event record.');
      const event: WorldEvent = {
        kind: match[1] === 'creator intervention' ? 'planting' : 'growth',
        turn: Number(match[2]), at: [Number(match[3]), Number(match[4])],
      };
      if (!Number.isSafeInteger(event.turn) || event.turn <= start || event.turn > end || event.turn <= (events.at(-1)?.turn ?? 0)) {
        throw new Error('Chronicle events must occur once, in order, within their recorded day.');
      }
      if (events.length === 0) {
        if (event.kind !== 'planting' || event.turn !== 1 || event.at.join(',') !== FIRST_FOREST_TILE.join(',')) {
          throw new Error('The first biological event must be the First Planting at Turn 1.');
        }
      } else if (event.kind !== 'growth' || !forestFrontier({ grid: world.grid, forest: recordedForest }).some(at => at.join(',') === event.at.join(','))) {
        throw new Error('Growth history must add one new adjacent land cell.');
      }
      recordedForest.push(event.at);
      events.push(event);
      return event;
    });
    return { day, text, start, end, manual, automatic, events: dayEvents };
  });
  if (previousTurn !== world.turn || automaticTotal !== world.scheduledTurns) {
    throw new Error('World and Chronicle disagree. Stop and review the last committed canonical state; do not rewind outcomes.');
  }
  if (JSON.stringify(recordedForest) !== JSON.stringify(world.forest)) throw new Error('Forest and Chronicle events disagree. Review canonical history.');
  return { introduction, days, events };
}

/**
 * Return updated Chronicle text for this date and the supplied turn results.
 * Close earlier days, fill missing dates and preserve existing story and events;
 * the caller remains responsible for saving the returned text.
 */
export function updateChronicle(
  world: World,
  markdown: string,
  now: Date,
  advancement: { mode: 'manual' | 'automatic'; turns: number } = { mode: 'manual', turns: 0 },
  events: WorldEvent[] = [],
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
      day, start, end: start, manual: 0, automatic: 0, events: [],
      text: `${dayHeading(world, day)}\n\nStatus: In progress.\nTurns: ${start} → ${start} (0 manual, 0 automatic).\nSummary: No turns recorded so far. The land and ocean are unchanged.\nTurn: ${start}.\n`,
    });
  }
  const current = days.at(-1)!;
  current[advancement.mode] += advancement.turns;
  current.end += advancement.turns;
  current.events.push(...events);
  if (events.length) current.text = current.text.trimEnd() + '\n\n' + events.map(eventText).join('\n') + '\n';
  const entries = days.map(entry => {
    const complete = entry.day < today;
    // Once closed, a past entry's words and outcomes are never regenerated.
    if (complete && /^Status: Complete\.$/m.test(entry.text)) return '## ' + entry.text.trimEnd();
    const count = entry.end - entry.start;
    const passage = count === 0
      ? (complete ? 'No turns were recorded.' : 'No turns recorded so far.')
      : `${count.toLocaleString('en-US')} ${count === 1 ? 'turn' : 'turns'} ${complete ? 'passed' : 'recorded so far'}.`;
    const growth = entry.events.filter(event => event.kind === 'growth').length;
    const life = entry.events.length === 0 ? (entry.end > 0 ? ' No forest expansion was recorded.' : '')
      : ` ${entry.events.some(event => event.kind === 'planting') ? 'The First God planted one forest tile. ' : ''}${growth} natural expansions recorded.`;
    // Keep authored story paragraphs and event lines intact.
    return '## ' + entry.text.trimEnd()
      .replace(/^Status: .+$/m, `Status: ${complete ? 'Complete' : 'In progress'}.`)
      .replace(turnLine, `Turns: ${entry.start} → ${entry.end} (${entry.manual} manual, ${entry.automatic} automatic).`)
      .replace(/^Summary: .+$/m, `Summary: ${passage} The land and ocean ${complete ? 'remained' : 'are'} unchanged.${life}`)
      .replace(/^Turn: \d+\.$/m, `Turn: ${entry.end}.`);
  });
  return introduction.trimEnd() + '\n\n' + entries.join('\n\n') + '\n';
}
