/*
 * Plain language:
 * Keep one factual Chronicle entry for each real calendar day. Add together the
 * turns, forest events and plate movements, keep its story text, and fill quiet days.
 *
 * Technical role:
 * Convert an instant to the world's calendar date, independently of turn counts.
 * Replay geography, including the recorded expansion, and verify forest positions.
 * Retain daily map snapshots for stable literary source fingerprints.
 * Append events and update owned Status, Turns, Summary and Turn lines. The CLI
 * saves the output; this module neither writes files nor advances the world.
 */
import { FIRST_FOREST_TILE } from './world.ts';
import type { Cell, World, WorldEvent } from './world.ts';
import { forestFrontier } from './forest.ts';
import { activateTectonics, movePlates, plateDirection, tectonicsAtTurn } from './tectonics.ts';
import type { PlateEvent } from './tectonics.ts';
import { expandWorld } from './world-expansion.ts';
import { enableElevation, raiseCollisionBoundary } from './elevation.ts';
import type { ElevationEvent, Height } from './elevation.ts';
import { historyFrame } from './history.ts';
import type { HistoryFrame, HistoryKind } from './history.ts';
import { enablePlateCycle, updatePlateCycle, cycleStatus, COLLISION_STEPS, OUTWARD_STEPS } from './plate-cycle.ts';
import type { CycleStatus, DirectionChangeEvent } from './plate-cycle.ts';
import { enableGlobe, updateGlobe, globeStatus } from './globe.ts';
import type { GlobeStatus, GlobeReversal } from './globe.ts';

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

/** Describe a whole-plate move or a blocked attempt without calling it growth. */
export function plateEventText(world: World, event: PlateEvent): string {
  const direction = event.direction ?? tectonicsAtTurn(world, event.turn)!.plates.find(value => value.id === event.plate)!.direction;
  const result = event.outcome === 'moved' ? `moved one cell ${plateDirection(direction).split(' ')[0]}`
    : event.outcome === 'blocked-edge' ? 'stopped at the map edge' : 'stopped at a land collision';
  return `Tectonics: turn ${event.turn}; plate ${event.plate + 1}; ${result}.${event.wrappedLand ? ` ${event.wrappedLand} land cells crossed the longitude seam.` : ''}`;
}

/** Record the new law at its actual activation time without inventing a turn. */
export function tectonicActivationText(world: World): string {
  const state = world.tectonics!;
  return `Tectonics activated: after turn ${state.origin.turn}; at ${state.activatedAt}; model ${state.model}. Three rigid plates carry land, forest and seafloor; each attempts one cell every 20 turns.`;
}

/** Record the creator's enlargement and new land without adding a simulation turn. */
export function worldExpansionText(world: World): string {
  const { before, at } = world.expansion!;
  return `World expanded: after turn ${before.turn}; at ${at}; board ${before.grid[0].length} by ${before.grid.length} to ${before.grid[0].length * 2} by ${before.grid.length * 2}. The First God united the three existing plates into one east-moving Western Plate and created a differently shaped, barren 19-cell island to the east on a west-moving Eastern Plate. The existing 19 land cells and First Forest were preserved in place. No turns or forest growth were added; the movement clock continues.`;
}

/** Describe a new prospective elevation law without assigning it a turn. */
export function elevationActivationText(world: World): string {
  const state = world.elevation!;
  return `Elevation activated: after turn ${state.before.turn}; at ${state.activatedAt}; model ${state.model}. Water starts at 0 and land at 1. Touching land on plates blocked by collision rises one level per plate step, to hills (2) then mountains (3). Heights travel with land; no land, life or turns are added.`;
}

/** Keep every raised cell and its before/after height in one factual event. */
export function elevationEventText(event: ElevationEvent): string {
  return `Elevation: turn ${event.turn}; ${event.cells.map(cell => `cell (${cell.at[0]}, ${cell.at[1]}) ${cell.from} to ${cell.to}`).join('; ')}.`;
}

/** Record when future collisions begin counting toward the new cycle. */
export function cycleActivationText(world: World): string {
  const state = world.cycle!;
  return `Plate cycle activated: after turn ${state.before.turn}; at ${state.activatedAt}; model ${state.model}. The two touching plates reverse after ${COLLISION_STEPS} consecutive collision-blocked steps, move apart for ${OUTWARD_STEPS} successful pair steps, then turn inward. Reaching an outward map edge ends separation early. Direction changes follow a completed step; movement waits until the next step. Counters start at zero; no turns, land, forest or random draws are added.`;
}

/** Describe both direction changes without claiming that land moved during the reversal. */
export function directionChangeText(event: DirectionChangeEvent): string {
  const reasons = { 'three-collisions': 'three consecutive touching collisions', 'ten-outward-steps': 'ten successful outward steps', 'map-edge': 'outward map edge reached' };
  return `Plate directions: turn ${event.turn}; ${reasons[event.reason]}; phase ${event.phase}; ${event.changes.map(change =>
    `plate ${change.plate + 1} ${plateDirection(change.from).split(' ')[0]} to ${plateDirection(change.to).split(' ')[0]}`).join('; ')}. New directions apply to the next plate step.`;
}

/** Record the new surface and retired turnaround without claiming any movement. */
export function globeActivationText(world: World): string {
  const state = world.globe!;
  return `Globe activated: after turn ${state.before.turn}; at ${state.activatedAt}; model ${state.model}. East and west join; each pole connects to its opposite longitude at the same pole. The existing east/west plates retain their headings. Three consecutive collision-blocked pair steps reverse both plates for the next step. Edge and ten-step turnarounds are retired. New collision counts start at zero; no turns, land, forest, elevation or random draws change.`;
}

/** Record actual heading changes separately from movement around the globe. */
export function globeReversalText(event: GlobeReversal): string {
  return `Globe directions: turn ${event.turn}; three consecutive collision-blocked pair steps; ${event.changes.map(change =>
    `plate ${change.plate + 1} ${plateDirection(change.from).split(' ')[0]} to ${plateDirection(change.to).split(' ')[0]}`).join('; ')}. New directions apply to the next plate step.`;
}

interface ChronicleDay {
  day: number;
  text: string;
  start: number;
  end: number;
  manual: number;
  automatic: number;
  events: WorldEvent[];
  plateEvents: PlateEvent[];
  gridBefore: Cell[][];
  gridAfter: Cell[][];
  forestBefore: number;
  forestAfter: number;
  tectonicsActive: boolean;
  activation: boolean;
  expansion: boolean;
  expansionActive: boolean;
  plateCount: number;
  elevationActivation: boolean;
  elevationActive: boolean;
  elevationEvents: ElevationEvent[];
  heightsBefore?: Height[][];
  heightsAfter?: Height[][];
  plateForestsBefore?: PlateForestCount[];
  plateForestsAfter?: PlateForestCount[];
  cycleActivation: boolean;
  cycleActive: boolean;
  cycleEvents: DirectionChangeEvent[];
  cycleBefore?: CycleStatus;
  cycleAfter?: CycleStatus;
  globeActivation: boolean;
  globeActive: boolean;
  globeEvents: GlobeReversal[];
  globeBefore?: GlobeStatus;
  globeAfter?: GlobeStatus;
}

interface PlateForestCount { plate: number; name: string; forest_cells: number }

/** Count forest on each established western/eastern plate at this historical moment. */
function plateForests(world: World): PlateForestCount[] | undefined {
  if (!world.expansion || !world.tectonics) return undefined;
  const state = world.tectonics;
  return state.plates.map(plate => ({ plate: plate.id + 1, name: plate.name,
    forest_cells: world.forest.filter(([r, c]) => state.owners[r][c] === plate.id).length }));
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
export function readChronicle(world: World, markdown: string, includeHistory = false) {
  const [introduction, ...sections] = markdown.replace(/\r\n/g, '\n').trimEnd().split(/^## /m);
  if (sections.length === 0) throw new Error('The Chronicle needs a Day Zero entry.');
  let previousTurn = 0;
  let automaticTotal = 0;
  const events: WorldEvent[] = [];
  const origin = world.tectonics?.origin ?? world;
  let replay = structuredClone(origin);
  replay.turn = 0;
  replay.forest = [];
  // Plate history is replayed from its immutable starting map, not today's grid.
  if (world.tectonics) {
    replay.tectonics = activateTectonics(origin, world.tectonics.activatedAt).tectonics;
    replay.version = 3;
  }
  const activationDay = world.tectonics ? calendarDay(world, new Date(world.tectonics.activatedAt)) : Infinity;
  const expansionDay = world.expansion ? calendarDay(world, new Date(world.expansion.at)) : Infinity;
  const elevationDay = world.elevation ? calendarDay(world, new Date(world.elevation.activatedAt)) : Infinity;
  const cycleDay = world.cycle ? calendarDay(world, new Date(world.cycle.activatedAt)) : Infinity;
  const globeDay = world.globe ? calendarDay(world, new Date(world.globe.activatedAt)) : Infinity;
  let tectonicsApplied = false;
  let expansionApplied = false;
  let elevationApplied = false;
  let cycleApplied = false;
  let globeApplied = false;
  const frames: HistoryFrame[] = [];
  /** Save an independent display frame only when the caller requests history. */
  const capture = (day: number, kind: HistoryKind) => {
    if (includeHistory) frames.push(historyFrame(replay, day, kind, tectonicsApplied));
  };
  capture(0, 'founding');
  /** Apply the preserved intervention only after its real turn and on its recorded day. */
  const applyExpansion = (day: number) => {
    const expansion = world.expansion;
    if (!expansion || expansionApplied || day !== expansionDay || replay.turn !== expansion.before.turn) return;
    const before = expansion.before;
    if (JSON.stringify(replay.grid) !== JSON.stringify(before.grid) ||
        JSON.stringify(replay.forest) !== JSON.stringify(before.forest) ||
        JSON.stringify(replay.tectonics) !== JSON.stringify(before.tectonics)) {
      throw new Error('The expansion snapshot disagrees with its preceding history.');
    }
    replay = expandWorld(before, expansion.at);
    expansionApplied = true;
    capture(day, 'expansion');
  };
  /** Apply same-turn interventions in their recorded order after the preceding turn. */
  const applyInterventions = (day: number) => {
    if (!tectonicsApplied && world.tectonics && day === activationDay && replay.turn === origin.turn) {
      tectonicsApplied = true;
      capture(day, 'tectonics');
    }
    applyExpansion(day);
    const state = world.elevation;
    if (!elevationApplied && state && day === elevationDay && replay.turn === state.before.turn) {
      if (JSON.stringify(replay.grid) !== JSON.stringify(state.before.grid) ||
          JSON.stringify(replay.forest) !== JSON.stringify(state.before.forest) ||
          JSON.stringify(replay.tectonics) !== JSON.stringify(state.before.tectonics) ||
          JSON.stringify(replay.expansion) !== JSON.stringify(state.before.expansion)) {
        throw new Error('The elevation snapshot disagrees with its preceding history.');
      }
      replay = enableElevation(state.before, state.activatedAt);
      elevationApplied = true;
      capture(day, 'elevation');
    }
    const cycle = world.cycle;
    if (!cycleApplied && cycle && day === cycleDay && replay.turn === cycle.before.turn) {
      if (JSON.stringify(replay.grid) !== JSON.stringify(cycle.before.grid) ||
          JSON.stringify(replay.forest) !== JSON.stringify(cycle.before.forest) ||
          JSON.stringify(replay.tectonics) !== JSON.stringify(cycle.before.tectonics) ||
          JSON.stringify(replay.expansion) !== JSON.stringify(cycle.before.expansion) ||
          JSON.stringify(replay.elevation) !== JSON.stringify(cycle.before.elevation)) {
        throw new Error('The plate-cycle snapshot disagrees with its preceding history.');
      }
      replay = enablePlateCycle(cycle.before, cycle.activatedAt);
      cycleApplied = true;
      capture(day, 'cycle');
    }
    const globe = world.globe;
    if (!globeApplied && globe && day === globeDay && replay.turn === globe.before.turn) {
      if (JSON.stringify(replay.grid) !== JSON.stringify(globe.before.grid) ||
          JSON.stringify(replay.forest) !== JSON.stringify(globe.before.forest) ||
          JSON.stringify(replay.tectonics) !== JSON.stringify(globe.before.tectonics) ||
          JSON.stringify(replay.expansion) !== JSON.stringify(globe.before.expansion) ||
          JSON.stringify(replay.elevation) !== JSON.stringify(globe.before.elevation) ||
          JSON.stringify(replay.cycle) !== JSON.stringify(globe.before.cycle)) throw new Error('The globe snapshot disagrees with its preceding history.');
      replay = enableGlobe(globe.before, globe.activatedAt);
      globeApplied = true;
      capture(day, 'globe');
    }
  };
  const allPlateEvents: PlateEvent[] = [];
  const allElevationEvents: ElevationEvent[] = [];
  const allCycleEvents: DirectionChangeEvent[] = [];
  const allGlobeEvents: GlobeReversal[] = [];
  const days: ChronicleDay[] = sections.map((text, day) => {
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
      events.push(event);
      return event;
    });
    const gridBefore = structuredClone(replay.grid);
    const forestBefore = replay.forest.length;
    const heightsBefore = replay.elevation ? structuredClone(replay.elevation.heights) : undefined;
    const plateForestsBefore = plateForests(replay);
    const cycleBefore = cycleStatus(replay);
    const globeBefore = globeStatus(replay);
    const plateEvents: PlateEvent[] = [];
    const elevationEvents: ElevationEvent[] = [];
    const cycleEvents: DirectionChangeEvent[] = [];
    const globeEvents: GlobeReversal[] = [];
    const byTurn = new Map(dayEvents.map(event => [event.turn, event]));
    applyInterventions(day);
    while (replay.turn < end) {
      replay.turn++;
      if (replay.tectonics && replay.turn > origin.turn) {
        const moved = movePlates(replay);
        plateEvents.push(...moved);
        elevationEvents.push(...raiseCollisionBoundary(replay, moved));
        cycleEvents.push(...updatePlateCycle(replay, moved));
        globeEvents.push(...updateGlobe(replay, moved));
      }
      const event = byTurn.get(replay.turn);
      if (event) {
        if (replay.forest.length === 0) {
          if (event.kind !== 'planting' || event.turn !== 1 || event.at.join(',') !== FIRST_FOREST_TILE.join(',') ||
              replay.grid[event.at[0]]?.[event.at[1]] !== 1) throw new Error('The first biological event must be the First Planting at Turn 1.');
        } else if (event.kind !== 'growth' || !forestFrontier(replay).some(at => at.join(',') === event.at.join(','))) {
          throw new Error('Growth history must add one new adjacent land cell.');
        }
        replay.forest.push([...event.at]);
      }
      if (world.tectonics && replay.turn === origin.turn && JSON.stringify(replay.forest) !== JSON.stringify(origin.forest)) {
        throw new Error('The plate origin disagrees with the earlier biological history.');
      }
      capture(day, 'turn');
      applyInterventions(day);
    }
    const activation = day === activationDay;
    if ((day < activationDay && end > (world.tectonics?.origin.turn ?? Infinity)) ||
        (activation && (origin.turn < start || origin.turn > end))) throw new Error('Plate activation is outside its recorded day.');
    const expansion = day === expansionDay;
    if ((day < expansionDay && end > (world.expansion?.before.turn ?? Infinity)) ||
        (expansion && (world.expansion!.before.turn < start || world.expansion!.before.turn > end))) {
      throw new Error('World expansion is outside its recorded day.');
    }
    const lines = text.split('\n');
    const globeActivation = day === globeDay;
    if ((day < globeDay && end > (world.globe?.before.turn ?? Infinity)) ||
        (globeActivation && (world.globe!.before.turn < start || world.globe!.before.turn > end))) throw new Error('Globe activation is outside its recorded day.');
    if (JSON.stringify(lines.filter(line => line.startsWith('Globe activated:'))) !==
        JSON.stringify(globeActivation ? [globeActivationText(world)] : []) ||
        JSON.stringify(lines.filter(line => line.startsWith('Globe directions:'))) !==
        JSON.stringify(globeEvents.map(globeReversalText))) throw new Error('Globe events and saved headings disagree.');
    const cycleActivation = day === cycleDay;
    if ((day < cycleDay && end > (world.cycle?.before.turn ?? Infinity)) ||
        (cycleActivation && (world.cycle!.before.turn < start || world.cycle!.before.turn > end))) {
      throw new Error('Plate-cycle activation is outside its recorded day.');
    }
    if (JSON.stringify(lines.filter(line => line.startsWith('Plate cycle activated:'))) !==
        JSON.stringify(cycleActivation ? [cycleActivationText(world)] : []) ||
        JSON.stringify(lines.filter(line => line.startsWith('Plate directions:'))) !==
        JSON.stringify(cycleEvents.map(directionChangeText))) throw new Error('Plate-cycle events and the saved directions disagree.');
    const elevationActivation = day === elevationDay;
    if ((day < elevationDay && end > (world.elevation?.before.turn ?? Infinity)) ||
        (elevationActivation && (world.elevation!.before.turn < start || world.elevation!.before.turn > end))) {
      throw new Error('Elevation activation is outside its recorded day.');
    }
    if (JSON.stringify(lines.filter(line => line.startsWith('Elevation activated:'))) !==
        JSON.stringify(elevationActivation ? [elevationActivationText(world)] : []) ||
        JSON.stringify(lines.filter(line => line.startsWith('Elevation:'))) !==
        JSON.stringify(elevationEvents.map(elevationEventText))) throw new Error('Elevation and its recorded history disagree.');
    if (JSON.stringify(lines.filter(line => line.startsWith('Tectonics:'))) !==
        JSON.stringify(plateEvents.map(event => plateEventText(world, event))) ||
        JSON.stringify(lines.filter(line => line.startsWith('Tectonics activated:'))) !==
        JSON.stringify(activation ? [tectonicActivationText(world)] : [])) throw new Error('Tectonic events and the saved plate history disagree.');
    if (JSON.stringify(lines.filter(line => line.startsWith('World expanded:'))) !==
        JSON.stringify(expansion ? [worldExpansionText(world)] : [])) throw new Error('World expansion and its recorded intervention disagree.');
    allPlateEvents.push(...plateEvents);
    allElevationEvents.push(...elevationEvents);
    allCycleEvents.push(...cycleEvents);
    allGlobeEvents.push(...globeEvents);
    return { day, text, start, end, manual, automatic, events: dayEvents, plateEvents, gridBefore,
      gridAfter: structuredClone(replay.grid), forestBefore, forestAfter: replay.forest.length,
      tectonicsActive: day >= activationDay, activation, expansion, expansionActive: expansionApplied,
      plateCount: replay.tectonics?.plates.length ?? 0,
      elevationActivation, elevationActive: elevationApplied, elevationEvents, heightsBefore,
      heightsAfter: replay.elevation ? structuredClone(replay.elevation.heights) : undefined,
      plateForestsBefore, plateForestsAfter: plateForests(replay),
      cycleActivation, cycleActive: cycleApplied, cycleEvents, cycleBefore, cycleAfter: cycleStatus(replay),
      globeActivation, globeActive: globeApplied, globeEvents, globeBefore, globeAfter: globeStatus(replay) };
  });
  if (previousTurn !== world.turn || automaticTotal !== world.scheduledTurns) {
    throw new Error('World and Chronicle disagree. Stop and review the last committed canonical state; do not rewind outcomes.');
  }
  if (JSON.stringify(replay.forest) !== JSON.stringify(world.forest)) throw new Error('Forest and Chronicle events disagree. Review canonical history.');
  if (globeApplied !== !!world.globe || JSON.stringify(replay.globe) !== JSON.stringify(world.globe) ||
      cycleApplied !== !!world.cycle || JSON.stringify(replay.cycle) !== JSON.stringify(world.cycle) ||
      elevationApplied !== !!world.elevation || JSON.stringify(replay.elevation) !== JSON.stringify(world.elevation) ||
      expansionApplied !== !!world.expansion || JSON.stringify(replay.expansion) !== JSON.stringify(world.expansion) ||
      JSON.stringify(replay.grid) !== JSON.stringify(world.grid) || (world.tectonics &&
      (activationDay >= days.length || JSON.stringify(replay.tectonics) !== JSON.stringify(world.tectonics)))) {
    throw new Error('Geography and Chronicle events disagree. Review canonical history.');
  }
  return { introduction, days, events, plateEvents: allPlateEvents, elevationEvents: allElevationEvents, cycleEvents: allCycleEvents, globeEvents: allGlobeEvents, frames };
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
  geology: { plateEvents?: PlateEvent[]; activated?: World; expanded?: World; elevationEvents?: ElevationEvent[]; elevated?: World;
    cycleEvents?: DirectionChangeEvent[]; cycled?: World; globeEvents?: GlobeReversal[]; globed?: World } = {},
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
      day, start, end: start, manual: 0, automatic: 0, events: [], plateEvents: [],
      gridBefore: world.grid, gridAfter: world.grid, forestBefore: world.forest.length, forestAfter: world.forest.length,
      tectonicsActive: !!world.tectonics, activation: false, expansion: false,
      expansionActive: !!world.expansion, plateCount: world.tectonics?.plates.length ?? 0,
      elevationActivation: false, elevationActive: !!world.elevation, elevationEvents: [],
      heightsBefore: world.elevation?.heights, heightsAfter: world.elevation?.heights,
      plateForestsBefore: plateForests(world), plateForestsAfter: plateForests(world),
      cycleActivation: false, cycleActive: !!world.cycle, cycleEvents: [], cycleBefore: cycleStatus(world), cycleAfter: cycleStatus(world),
      globeActivation: false, globeActive: !!world.globe, globeEvents: [], globeBefore: globeStatus(world), globeAfter: globeStatus(world),
      text: `${dayHeading(world, day)}\n\nStatus: In progress.\nTurns: ${start} → ${start} (0 manual, 0 automatic).\nSummary: No turns recorded so far. The land and ocean are unchanged.\nTurn: ${start}.\n`,
    });
  }
  const current = days.at(-1)!;
  current[advancement.mode] += advancement.turns;
  current.end += advancement.turns;
  current.events.push(...events);
  current.plateEvents.push(...(geology.plateEvents ?? []));
  current.elevationEvents.push(...(geology.elevationEvents ?? []));
  current.cycleEvents.push(...(geology.cycleEvents ?? []));
  current.globeEvents.push(...(geology.globeEvents ?? []));
  if (events.length) current.text = current.text.trimEnd() + '\n\n' + events.map(eventText).join('\n') + '\n';
  if (geology.plateEvents?.length) current.text = current.text.trimEnd() + '\n\n' + geology.plateEvents.map(event => plateEventText(world, event)).join('\n') + '\n';
  if (geology.activated) {
    current.activation = true;
    current.tectonicsActive = true;
    current.text = current.text.trimEnd() + '\n\n' + tectonicActivationText(geology.activated) + '\n';
  }
  if (geology.expanded) {
    current.expansion = true;
    current.expansionActive = true;
    current.plateCount = geology.expanded.tectonics!.plates.length;
    current.text = current.text.trimEnd() + '\n\n' + worldExpansionText(geology.expanded) + '\n';
  }
  if (geology.elevated) {
    current.elevationActivation = true;
    current.elevationActive = true;
    current.text = current.text.trimEnd() + '\n\n' + elevationActivationText(geology.elevated) + '\n';
  }
  if (geology.elevationEvents?.length) current.text = current.text.trimEnd() + '\n\n' + geology.elevationEvents.map(elevationEventText).join('\n') + '\n';
  if (geology.cycled) {
    current.cycleActivation = true;
    current.cycleActive = true;
    current.text = current.text.trimEnd() + '\n\n' + cycleActivationText(geology.cycled) + '\n';
  }
  if (geology.cycleEvents?.length) current.text = current.text.trimEnd() + '\n\n' + geology.cycleEvents.map(directionChangeText).join('\n') + '\n';
  if (geology.globed) {
    current.globeActivation = true;
    current.globeActive = true;
    current.text = current.text.trimEnd() + '\n\n' + globeActivationText(geology.globed) + '\n';
  }
  if (geology.globeEvents?.length) current.text = current.text.trimEnd() + '\n\n' + geology.globeEvents.map(globeReversalText).join('\n') + '\n';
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
    const moved = entry.plateEvents.filter(event => event.outcome === 'moved').length;
    const movement = `${moved} plate movements recorded; forests traveled with their land.`;
    const geography = entry.expansion
      ? `The First God enlarged the world, united the western plates and created a barren eastern island.${moved ? ` ${movement}` : ''}`
      : moved ? movement
      : `The land and ocean ${complete ? 'remained' : 'are'} unchanged.`;
    const geologySummary = `${entry.activation ? ' Simple tectonics was activated.' : ''}${entry.plateEvents.length > moved ? ` ${entry.plateEvents.length - moved} plate moves were blocked.` : ''}${entry.elevationActivation ? ' Elevation was enabled.' : ''}${entry.elevationEvents.length ? ` ${entry.elevationEvents.reduce((sum, event) => sum + event.cells.length, 0)} land-cell height increases recorded.` : ''}`;
    // Keep authored story paragraphs and event lines intact.
    return '## ' + entry.text.trimEnd()
      .replace(/^Status: .+$/m, `Status: ${complete ? 'Complete' : 'In progress'}.`)
      .replace(turnLine, `Turns: ${entry.start} → ${entry.end} (${entry.manual} manual, ${entry.automatic} automatic).`)
      .replace(/^Summary: .+$/m, `Summary: ${passage} ${geography}${life}${geologySummary}${entry.cycleActivation ? ' The plate collision cycle was enabled.' : ''}${entry.cycleEvents.length ? ` ${entry.cycleEvents.length} paired direction reversals recorded.` : ''}${entry.globeActivation ? ' Globe wrapping replaced the bounded plate cycle.' : ''}${entry.globeEvents.length ? ` ${entry.globeEvents.length} globe collision reversals recorded.` : ''}`)
      .replace(/^Turn: \d+\.$/m, `Turn: ${entry.end}.`);
  });
  return introduction.trimEnd() + '\n\n' + entries.join('\n\n') + '\n';
}
