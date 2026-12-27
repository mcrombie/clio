/*
 * Plain language:
 * Match the Chronicler's accepted words to the exact day they describe. An open
 * day waits; a changed source is a conflict, never a reason to rewrite history.
 *
 * Technical role:
 * Derive bounded fact packets from the existing Chronicle parser, hash their
 * sources, and validate a strict Markdown envelope. Browser and server share
 * these pure operations. No file writes, API calls, RNG draws or advancement.
 */
import { readChronicle, dayHeading } from './technical-chronicle.ts';
import type { World } from './world.ts';
import { countIslands } from './worldcraft.ts';
import { tectonicsAtTurn, plateDirection } from './tectonics.ts';
import { COLLISION_STEPS, OUTWARD_STEPS } from './plate-cycle.ts';
import type { CyclePhase } from './plate-cycle.ts';

export const LITERARY_HEADER = '# The Literary Chronicle of Clio\n\nLiterary history is derived from completed technical days. The Technical Chronicle remains authoritative. Completed days publish automatically after validation; creator-authored entries retain their attribution.\n';
export const LEGACY_LITERARY_HEADER = '# The Literary Chronicle of Clio\n\nLiterary history is derived from completed technical days. The Technical Chronicle remains authoritative. Entries awaiting closure or review have no accepted passage here.\n';
export const HASH = /^[a-f0-9]{64}$/;

export interface FactPacket {
  version: 1 | 2 | 3 | 4 | 5 | 6;
  day_id: string;
  day: number;
  heading: string;
  complete: boolean;
  start_turn: number;
  end_turn: number;
  manual_turns: number;
  automatic_turns: number;
  geography: { islands: number; fixed: boolean; plate_model?: string; plate_count?: number;
    columns?: number; rows?: number; land_cells?: number;
    elevation_model?: string; lowland_cells?: number; hill_cells?: number; mountain_cells?: number;
    islands_before?: number;
    forest_by_plate_before?: { plate: number; name: string; forest_cells: number }[];
    forest_by_plate_after?: { plate: number; name: string; forest_cells: number }[];
    cycle_model?: string; cycle_phase_before?: CyclePhase; cycle_phase_after?: CyclePhase;
    counted_collisions?: number; outward_steps?: number;
    globe_model?: string; globe_collision_steps?: number; longitude_wrap?: boolean; polar_neighbors?: string };
  forest_before: number;
  forest_after: number;
  events: { id: string; kind: 'planting' | 'growth' | 'plate-motion' | 'tectonic-activation' | 'world-expansion' | 'elevation-activation' | 'uplift' | 'cycle-activation' | 'direction-change' | 'globe-activation' | 'globe-reversal'; turn: number;
    cell?: [number, number]; plate?: number; outcome?: string; direction?: string; model?: string;
    creator?: string; board_before?: { columns: number; rows: number }; board_after?: { columns: number; rows: number };
    land_added?: number; added_land_barren?: boolean; existing_land_preserved?: number;
    plates_before?: number; plates_after?: number;
    raised_cells?: { cell: [number, number]; from: number; to: number }[];
    collision_steps_required?: number; outward_steps_required?: number; wrapped_land_cells?: number;
    reason?: string; phase?: CyclePhase; directions?: { plate: number; from: string; to: string }[] }[];
  source_hash: string;
}

export interface Narration {
  day_id: string;
  title: string;
  prose: string;
  cited_event_ids: string[];
}

export interface NarrationDayStatus {
  day_id: string;
  status: 'lost' | 'publishing' | 'manual';
}

export interface LiteraryEntry extends Narration {
  start_turn: number;
  end_turn: number;
  source_hash: string;
  skill_hash: string;
  model: string;
  accepted_at: string;
  acceptance: 'deterministic-quiet-v1' | 'creator-review' | 'automatic-validation-v1' | 'creator-authored';
  reviewed_by: string;
  draft_hash: string;
}

/** Use the same line endings on Windows and GitHub so text comparisons agree. */
export function normalized(text: string): string { return text.replace(/\r\n/g, '\n'); }

/** Create a fingerprint of text so later checks can detect changes. */
export async function sha256(text: string): Promise<string> {
  const bytes = await crypto.subtle.digest('SHA-256', new TextEncoder().encode(text));
  return Array.from(new Uint8Array(bytes), value => value.toString(16).padStart(2, '0')).join('');
}

/** Identify a day by its calendar date and timezone, independently of its turn count. */
export function dayId(world: World, day: number): string {
  const date = new Date(Date.parse(`${world.calendar.dayZero}T00:00:00Z`) + day * 86_400_000);
  return `${date.toISOString().slice(0, 10)}@${world.calendar.timeZone}`;
}

/**
 * Turn verified daily history into small fact packets for narration. Include
 * events, counts and source fingerprints, while leaving out the saved random state.
 */
export async function factPackets(world: World, chronicle: string): Promise<FactPacket[]> {
  const { days } = readChronicle(world, chronicle);
  const packets: FactPacket[] = [];
  for (const entry of days) {
    const id = dayId(world, entry.day);
    const events: FactPacket['events'] = await Promise.all(entry.events.map(async event => ({
      id: `event-${await sha256(JSON.stringify({ day_id: id, ...event }))}`,
      kind: event.kind, turn: event.turn, cell: event.at,
    })));
    for (const event of entry.plateEvents) {
      const direction = event.direction ?? tectonicsAtTurn(world, event.turn)!.plates.find(plate => plate.id === event.plate)!.direction;
      const fact = { kind: 'plate-motion' as const, turn: event.turn, plate: event.plate + 1,
        outcome: event.outcome, direction: plateDirection(direction).split(' ')[0],
        ...(event.wrappedLand ? { wrapped_land_cells: event.wrappedLand } : {}) };
      events.push({ id: `event-${await sha256(JSON.stringify({ day_id: id, ...fact }))}`, ...fact });
    }
    if (entry.activation) {
      const fact = { kind: 'tectonic-activation' as const, turn: world.tectonics!.origin.turn, model: world.tectonics!.model };
      events.push({ id: `event-${await sha256(JSON.stringify({ day_id: id, ...fact }))}`, ...fact });
    }
    if (entry.expansion) {
      const before = world.expansion!.before;
      const fact = { kind: 'world-expansion' as const, turn: before.turn, creator: 'First God',
        board_before: { columns: before.grid[0].length, rows: before.grid.length },
        board_after: { columns: entry.gridAfter[0].length, rows: entry.gridAfter.length },
        land_added: 19, added_land_barren: true, existing_land_preserved: 19,
        plates_before: 3, plates_after: 2 };
      events.push({ id: `event-${await sha256(JSON.stringify({ day_id: id, ...fact }))}`, ...fact });
    }
    if (entry.elevationActivation) {
      const fact = { kind: 'elevation-activation' as const, turn: world.elevation!.before.turn, model: world.elevation!.model };
      events.push({ id: `event-${await sha256(JSON.stringify({ day_id: id, ...fact }))}`, ...fact });
    }
    for (const event of entry.elevationEvents) {
      const fact = { kind: 'uplift' as const, turn: event.turn,
        raised_cells: event.cells.map(cell => ({ cell: cell.at, from: cell.from, to: cell.to })) };
      events.push({ id: `event-${await sha256(JSON.stringify({ day_id: id, ...fact }))}`, ...fact });
    }
    if (entry.cycleActivation) {
      const fact = { kind: 'cycle-activation' as const, turn: world.cycle!.before.turn, model: world.cycle!.model,
        collision_steps_required: COLLISION_STEPS, outward_steps_required: OUTWARD_STEPS };
      events.push({ id: `event-${await sha256(JSON.stringify({ day_id: id, ...fact }))}`, ...fact });
    }
    for (const event of entry.cycleEvents) {
      const fact = { kind: 'direction-change' as const, turn: event.turn, reason: event.reason, phase: event.phase,
        directions: event.changes.map(change => ({ plate: change.plate + 1,
          from: plateDirection(change.from).split(' ')[0], to: plateDirection(change.to).split(' ')[0] })) };
      events.push({ id: `event-${await sha256(JSON.stringify({ day_id: id, ...fact }))}`, ...fact });
    }
    if (entry.globeActivation) {
      const fact = { kind: 'globe-activation' as const, turn: world.globe!.before.turn, model: world.globe!.model,
        collision_steps_required: COLLISION_STEPS };
      events.push({ id: `event-${await sha256(JSON.stringify({ day_id: id, ...fact }))}`, ...fact });
    }
    for (const event of entry.globeEvents) {
      const fact = { kind: 'globe-reversal' as const, turn: event.turn, reason: event.reason,
        directions: event.changes.map(change => ({ plate: change.plate + 1,
          from: plateDirection(change.from).split(' ')[0], to: plateDirection(change.to).split(' ')[0] })) };
      events.push({ id: `event-${await sha256(JSON.stringify({ day_id: id, ...fact }))}`, ...fact });
    }
    const order = (kind: FactPacket['events'][number]['kind']) =>
      kind === 'plate-motion' ? 0 : kind === 'uplift' ? 0.5 : kind === 'direction-change' || kind === 'globe-reversal' ? 0.75 : kind === 'tectonic-activation' ? 2 :
      kind === 'world-expansion' ? 3 : kind === 'elevation-activation' ? 4 : kind === 'cycle-activation' ? 5 : kind === 'globe-activation' ? 6 : 1;
    events.sort((a, b) => a.turn - b.turn || order(a.kind) - order(b.kind));
    const version = entry.globeActive ? 6 : entry.cycleActive ? 5 : entry.elevationActive ? 4 : entry.expansionActive ? 3 : entry.tectonicsActive ? 2 : 1;
    packets.push({
      version, day_id: id, day: entry.day, heading: dayHeading(world, entry.day),
      // A last/open day can never be selected merely by editing its Status line.
      complete: entry.day < days.length - 1 && /^Status: Complete\.$/m.test(entry.text),
      start_turn: entry.start, end_turn: entry.end, manual_turns: entry.manual,
      automatic_turns: entry.automatic,
      geography: { islands: countIslands({ grid: entry.gridAfter, globe: entry.globeAfter }), fixed: !entry.tectonicsActive,
        ...(entry.tectonicsActive ? { plate_model: world.tectonics!.model, plate_count: entry.plateCount } : {}),
        ...(entry.expansionActive ? { columns: entry.gridAfter[0].length, rows: entry.gridAfter.length,
          land_cells: entry.gridAfter.flat().filter(cell => cell === 1).length } : {}),
        ...(entry.elevationActive ? { elevation_model: world.elevation!.model,
          islands_before: countIslands({ grid: entry.gridBefore, globe: entry.globeBefore }),
          forest_by_plate_before: entry.plateForestsBefore, forest_by_plate_after: entry.plateForestsAfter,
          lowland_cells: entry.heightsAfter!.flat().filter(height => height === 1).length,
          hill_cells: entry.heightsAfter!.flat().filter(height => height === 2).length,
          mountain_cells: entry.heightsAfter!.flat().filter(height => height === 3).length } : {}),
        ...(entry.cycleActive && !entry.globeActive ? { cycle_model: world.cycle!.model, cycle_phase_before: entry.cycleBefore?.phase,
          cycle_phase_after: entry.cycleAfter!.phase, counted_collisions: entry.cycleAfter!.collisionSteps,
          outward_steps: entry.cycleAfter!.outwardSteps } : {}),
        ...(entry.globeActive ? { globe_model: world.globe!.model, globe_collision_steps: entry.globeAfter!.collisionSteps,
          longitude_wrap: true, polar_neighbors: 'opposite longitude at the same pole' } : {}) },
      forest_before: entry.forestBefore, forest_after: entry.forestAfter, events,
      // Legacy days retain their exact v1 hash. Later days fingerprint their own
      // before/after maps, so tomorrow's movement cannot alter today's source.
      source_hash: await sha256(JSON.stringify(version === 1
        ? { version: 1, day_id: id, calendar: world.calendar, grid: entry.gridAfter, technical_record: entry.text.trimEnd() }
        : { version, day_id: id, calendar: world.calendar, grid_before: entry.gridBefore, grid_after: entry.gridAfter,
          plate_model: world.tectonics!.model, ...(version >= 3 ? { plate_count: entry.plateCount } : {}),
          ...(version >= 4 ? { elevation_model: world.elevation!.model,
            heights_before: entry.heightsBefore ?? null, heights_after: entry.heightsAfter,
            forest_by_plate_before: entry.plateForestsBefore ?? null, forest_by_plate_after: entry.plateForestsAfter } : {}),
          ...(version >= 5 ? { cycle_model: world.cycle!.model, cycle_before: entry.cycleBefore ?? null, cycle_after: entry.cycleAfter } : {}),
          ...(version === 6 ? { globe_model: world.globe!.model, globe_before: entry.globeBefore ?? null, globe_after: entry.globeAfter } : {}),
          technical_record: entry.text.trimEnd() })),
    });
  }
  return packets;
}

/** Check text length, surrounding whitespace and forbidden control/markup characters. */
function plain(value: unknown, min: number, max: number): value is string {
  return typeof value === 'string' && value.length >= min && value.length <= max &&
    value.trim() === value && !/[\u0000-\u0008\u000b-\u001f\u007f<>`]/.test(value);
}

/**
 * Check output fields, text limits, day identity and exact event references.
 * This also bounds rejected text kept for diagnosis; it does not check its claims.
 */
export function validateNarrationShape(value: unknown, packet: FactPacket): asserts value is Narration {
  if (!value || typeof value !== 'object') throw new Error('Malformed narrator output.');
  const result = value as Record<string, unknown>;
  if (Object.keys(result).sort().join(',') !== 'cited_event_ids,day_id,prose,title' ||
      result.day_id !== packet.day_id || !plain(result.title, 1, 90) || /\n/.test(result.title) ||
      !plain(result.prose, 10, 1800) || result.prose.split(/\s+/).length > 180 ||
      /^#+ /m.test(result.prose) || !Array.isArray(result.cited_event_ids) ||
      !result.cited_event_ids.every(id => typeof id === 'string') ||
      new Set(result.cited_event_ids).size !== result.cited_event_ids.length ||
      [...result.cited_event_ids].sort().join(',') !== packet.events.map(event => event.id).sort().join(',')) {
    throw new Error('Narrator day, text limits or event citations do not match the verified record.');
  }
}

/** Check output structure and reject obvious claims that the supplied events do not support. */
export function validateNarration(value: unknown, packet: FactPacket): asserts value is Narration {
  validateNarrationShape(value, packet);
  // These catch obvious unsupported claims, not every possible factual error.
  // The creator authorizes automatic publication after these bounded checks.
  const words = `${value.title} ${value.prose}`;
  if (/\b(wind|winds|rain|storm|snow|sunrise|sunset|weather|birds?|animals?|war|prophec\w*|destin\w*|whisper\w*|said|spoke|wanted|intended|decided|dream\w*)\b/i.test(words)) {
    throw new Error('Narrator output includes an unsupported physical event, speech, motive or prophecy.');
  }
  if (!packet.events.some(event => event.kind === 'growth') &&
      /\b(forest (?:grew|spread|expanded)|growth (?:spread|increased)|new trees)\b/i.test(words)) {
    throw new Error('Narrator output claims growth without a recorded growth event.');
  }
  if (packet.version >= 2 && /\b(volcano\w*|earthquake\w*|subduction|erupt\w*|submerg\w*)\b/i.test(words)) {
    throw new Error('Narrator output claims geological processes outside the rigid plate model.');
  }
  if (packet.version >= 2 && ((/\bmountains?\b/i.test(words) && !packet.geography.mountain_cells) ||
      (/\bhills?\b/i.test(words) && !packet.geography.hill_cells))) {
    throw new Error('Narrator output names elevated terrain absent from the recorded map.');
  }
  if (packet.version >= 4 && !packet.events.some(event => event.kind === 'uplift') && /\b(rose|rising|uplift\w*|higher)\b/i.test(words)) {
    throw new Error('Narrator output claims uplift without a recorded height increase.');
  }
  if (packet.version >= 2 && !packet.events.some(event => event.kind === 'plate-motion' && event.outcome === 'moved') &&
      /\b(?:islands?|plates?|land) (?:moved|drifted|shifted|collided)\b/i.test(words)) {
    throw new Error('Narrator output claims plate movement without a recorded movement.');
  }
  if (packet.version >= 5 && !packet.events.some(event => event.kind === 'plate-motion' && event.outcome === 'moved') &&
      /\b(?:islands?|plates?|continents?|landmasses?) (?:separated|parted|pulled apart|drew apart)\b/i.test(words)) {
    throw new Error('A direction reversal alone does not establish physical separation.');
  }
  if (packet.version >= 5 && !packet.events.some(event => event.kind === 'direction-change' || event.kind === 'globe-reversal') &&
      /\bplates? (?:reversed|turned inward|turned outward|changed direction)\b/i.test(words)) {
    throw new Error('Narrator output claims a direction change without a recorded reversal.');
  }
}

/** Return free, fixed wording for a closed day with no planting or growth events. */
export function quietNarration(packet: FactPacket): Narration {
  if (!packet.complete || packet.events.length) throw new Error('Only a completed event-free day has a quiet formulation.');
  const prose = packet.start_turn === packet.end_turn
    ? (packet.forest_after === 0
      ? 'No turns were recorded; the three islands remained without recorded life.'
      : 'No turns were recorded; the First Forest remained within its former bounds.')
    : 'Turns passed, and no further growth was recorded. The First Forest remained within its former bounds.';
  return { day_id: packet.day_id, title: 'The Unchanged Bounds', prose, cited_event_ids: [] };
}

/** Keep just the day, title, prose and event references from a published entry. */
export function narrationOf(entry: LiteraryEntry): Narration {
  return { day_id: entry.day_id, title: entry.title, prose: entry.prose, cited_event_ids: entry.cited_event_ids };
}

/** Fingerprint a passage together with the facts, writing guide and model behind it. */
export async function narrationHash(packet: FactPacket, skillHash: string, model: string, result: Narration): Promise<string> {
  return sha256(JSON.stringify({ source_hash: packet.source_hash, skill_hash: skillHash, model,
    day_id: result.day_id, title: result.title, prose: result.prose, cited_event_ids: [...result.cited_event_ids].sort() }));
}

/** Format one literary entry as Markdown with its source and publication metadata. */
export function entryBlock(entry: LiteraryEntry): string {
  const { title, prose, ...metadata } = entry;
  return `## ${entry.day_id}\n\n\`\`\`json\n${JSON.stringify(metadata, null, 2)}\n\`\`\`\n\n### ${title}\n\n${prose}\n`;
}

/**
 * Parse the literary file and check each entry against a unique, closed technical
 * day. Fingerprint recalculation is handled separately by validatedLiterary.
 */
export function readLiterary(markdown: string, packets: FactPacket[]): LiteraryEntry[] {
  const [intro, ...blocks] = normalized(markdown).trimEnd().split(/^## /m);
  if (![LITERARY_HEADER, LEGACY_LITERARY_HEADER].some(header => intro.trimEnd() === header.trimEnd())) throw new Error('Invalid Literary Chronicle header.');
  const byId = new Map(packets.map(packet => [packet.day_id, packet]));
  const seen = new Set<string>();
  return blocks.map(block => {
    const match = block.match(/^([^\n]+)\n\n```json\n([\s\S]*?)\n```\n\n### ([^\n]+)\n\n([\s\S]+?)\n?$/);
    if (!match) throw new Error('Malformed Literary Chronicle entry.');
    const metadata: unknown = JSON.parse(match[2]);
    if (!metadata || typeof metadata !== 'object' || Array.isArray(metadata)) throw new Error('Invalid literary metadata.');
    const entry = { ...metadata, title: match[3], prose: match[4].trimEnd() } as LiteraryEntry;
    const expectedKeys = ['day_id','cited_event_ids','start_turn','end_turn','source_hash','skill_hash','model','accepted_at','acceptance','reviewed_by','draft_hash','title','prose'];
    if (Object.keys(entry).sort().join(',') !== expectedKeys.sort().join(',')) throw new Error('Unexpected literary metadata fields.');
    const packet = byId.get(entry.day_id);
    if (!packet || seen.has(entry.day_id) || match[1] !== entry.day_id || !packet.complete ||
        entry.start_turn !== packet.start_turn || entry.end_turn !== packet.end_turn ||
        entry.source_hash !== packet.source_hash) throw new Error('Literary source conflict: missing, open, duplicate or changed technical day. Review explicitly.');
    if (!HASH.test(entry.skill_hash) || !HASH.test(entry.draft_hash) || !plain(entry.model, 1, 100) ||
        !plain(entry.reviewed_by, 1, 100) || !['deterministic-quiet-v1', 'creator-review', 'automatic-validation-v1', 'creator-authored'].includes(entry.acceptance) ||
        typeof entry.accepted_at !== 'string' || !Number.isFinite(Date.parse(entry.accepted_at)) ||
        new Date(entry.accepted_at).toISOString() !== entry.accepted_at) throw new Error('Invalid literary provenance.');
    validateNarration(narrationOf(entry), packet);
    if (entry.acceptance === 'automatic-validation-v1' && entry.reviewed_by !== 'automated-validation-v1') throw new Error('Automatic publication must identify automated validation.');
    if (entry.acceptance === 'creator-authored' && entry.model !== 'creator-authored-v1') throw new Error('Authored prose must identify its manual origin.');
    if (entry.acceptance === 'deterministic-quiet-v1' && JSON.stringify(narrationOf(entry)) !== JSON.stringify(quietNarration(packet))) {
      throw new Error('Quiet-day text differs from the tested formulation.');
    }
    seen.add(entry.day_id);
    return entry;
  });
}

/**
 * Return Markdown with one entry added. Reuse an identical existing entry and
 * reject replacements; this function returns text without writing a file.
 */
export function appendEntry(markdown: string, entry: LiteraryEntry, packets: FactPacket[]): string {
  const existing = readLiterary(markdown, packets);
  const saved = existing.find(value => value.day_id === entry.day_id);
  if (saved) {
    if (Object.keys(entry).some(key => JSON.stringify(saved[key as keyof LiteraryEntry]) !== JSON.stringify(entry[key as keyof LiteraryEntry]))) throw new Error('An accepted literary entry cannot be replaced.');
    return markdown;
  }
  const next = currentHeader(markdown) + '\n\n' + entryBlock(entry);
  readLiterary(next, packets);
  return next;
}

/** Read accepted entries and also verify that their saved prose fingerprints match. */
export async function validatedLiterary(markdown: string, packets: FactPacket[]): Promise<LiteraryEntry[]> {
  const entries = readLiterary(markdown, packets);
  for (const entry of entries) {
    const packet = packets.find(value => value.day_id === entry.day_id)!;
    if (entry.draft_hash !== await narrationHash(packet, entry.skill_hash, entry.model, entry)) throw new Error('Accepted passage checksum conflict. Review explicitly.');
  }
  return entries;
}

/**
 * Apply the December 18 publication-policy header when comparing or extending
 * older files. Normalize only that introductory wording, leaving entry text alone.
 */
function currentHeader(markdown: string): string {
  const text = normalized(markdown).trimEnd();
  const legacy = LEGACY_LITERARY_HEADER.trimEnd();
  return text === legacy || text.startsWith(legacy + '\n\n')
    ? LITERARY_HEADER.trimEnd() + text.slice(legacy.length) : text;
}

/** Require new records to retain the saved text at the start, allowing the known header update. */
export function assertLiteraryContinues(before: string, after: string): void {
  if (!currentHeader(after).startsWith(currentHeader(before))) {
    throw new Error('Accepted literary history changed. An explicit editorial review is required; no automatic rewrite is allowed.');
  }
}
