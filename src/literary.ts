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
import { readChronicle, dayHeading } from './chronicle.ts';
import type { World } from './world.ts';
import { countIslands } from './worldcraft.ts';

export const LITERARY_HEADER = '# The Literary Chronicle of Clio\n\nLiterary history is derived from completed technical days. The Technical Chronicle remains authoritative. Completed days publish automatically after validation; creator-authored entries retain their attribution.\n';
export const LEGACY_LITERARY_HEADER = '# The Literary Chronicle of Clio\n\nLiterary history is derived from completed technical days. The Technical Chronicle remains authoritative. Entries awaiting closure or review have no accepted passage here.\n';
export const HASH = /^[a-f0-9]{64}$/;

export interface FactPacket {
  version: 1;
  day_id: string;
  day: number;
  heading: string;
  complete: boolean;
  start_turn: number;
  end_turn: number;
  manual_turns: number;
  automatic_turns: number;
  geography: { islands: number; fixed: true };
  forest_before: number;
  forest_after: number;
  events: { id: string; kind: 'planting' | 'growth'; turn: number; cell: [number, number] }[];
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

export function normalized(text: string): string { return text.replace(/\r\n/g, '\n'); }

export async function sha256(text: string): Promise<string> {
  const bytes = await crypto.subtle.digest('SHA-256', new TextEncoder().encode(text));
  return Array.from(new Uint8Array(bytes), value => value.toString(16).padStart(2, '0')).join('');
}

export function dayId(world: World, day: number): string {
  const date = new Date(Date.parse(`${world.calendar.dayZero}T00:00:00Z`) + day * 86_400_000);
  return `${date.toISOString().slice(0, 10)}@${world.calendar.timeZone}`;
}

export async function factPackets(world: World, chronicle: string): Promise<FactPacket[]> {
  const { days } = readChronicle(world, chronicle);
  let occupied = 0;
  const packets: FactPacket[] = [];
  for (const entry of days) {
    const before = occupied;
    occupied += entry.events.length;
    const id = dayId(world, entry.day);
    const events = await Promise.all(entry.events.map(async event => ({
      id: `event-${await sha256(JSON.stringify({ day_id: id, ...event }))}`,
      kind: event.kind, turn: event.turn, cell: event.at,
    })));
    packets.push({
      version: 1, day_id: id, day: entry.day, heading: dayHeading(world, entry.day),
      // A last/open day can never be selected merely by editing its Status line.
      complete: entry.day < days.length - 1 && /^Status: Complete\.$/m.test(entry.text),
      start_turn: entry.start, end_turn: entry.end, manual_turns: entry.manual,
      automatic_turns: entry.automatic, geography: { islands: countIslands(world), fixed: true },
      forest_before: before, forest_after: occupied, events,
      source_hash: await sha256(JSON.stringify({ version: 1, day_id: id, calendar: world.calendar,
        grid: world.grid, technical_record: entry.text.trimEnd() })),
    });
  }
  return packets;
}

function plain(value: unknown, min: number, max: number): value is string {
  return typeof value === 'string' && value.length >= min && value.length <= max &&
    value.trim() === value && !/[\u0000-\u0008\u000b-\u001f\u007f<>`]/.test(value);
}

// Shape-only validation also bounds a rejected candidate kept for diagnosis.
// Acceptance and ordinary drafts must still pass validateNarration below.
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
}

export function quietNarration(packet: FactPacket): Narration {
  if (!packet.complete || packet.events.length) throw new Error('Only a completed event-free day has a quiet formulation.');
  const prose = packet.start_turn === packet.end_turn
    ? (packet.forest_after === 0
      ? 'No turns were recorded; the three islands remained without recorded life.'
      : 'No turns were recorded; the First Forest remained within its former bounds.')
    : 'Turns passed, and no further growth was recorded. The First Forest remained within its former bounds.';
  return { day_id: packet.day_id, title: 'The Unchanged Bounds', prose, cited_event_ids: [] };
}

export function narrationOf(entry: LiteraryEntry): Narration {
  return { day_id: entry.day_id, title: entry.title, prose: entry.prose, cited_event_ids: entry.cited_event_ids };
}

export async function narrationHash(packet: FactPacket, skillHash: string, model: string, result: Narration): Promise<string> {
  return sha256(JSON.stringify({ source_hash: packet.source_hash, skill_hash: skillHash, model,
    day_id: result.day_id, title: result.title, prose: result.prose, cited_event_ids: [...result.cited_event_ids].sort() }));
}

export function entryBlock(entry: LiteraryEntry): string {
  const { title, prose, ...metadata } = entry;
  return `## ${entry.day_id}\n\n\`\`\`json\n${JSON.stringify(metadata, null, 2)}\n\`\`\`\n\n### ${title}\n\n${prose}\n`;
}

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

export async function validatedLiterary(markdown: string, packets: FactPacket[]): Promise<LiteraryEntry[]> {
  const entries = readLiterary(markdown, packets);
  for (const entry of entries) {
    const packet = packets.find(value => value.day_id === entry.day_id)!;
    if (entry.draft_hash !== await narrationHash(packet, entry.skill_hash, entry.model, entry)) throw new Error('Accepted passage checksum conflict. Review explicitly.');
  }
  return entries;
}

// The creator changed the publication policy on December 18. Normalize only
// its fixed introductory wording; every previously accepted entry stays exact.
function currentHeader(markdown: string): string {
  const text = normalized(markdown).trimEnd();
  const legacy = LEGACY_LITERARY_HEADER.trimEnd();
  return text === legacy || text.startsWith(legacy + '\n\n')
    ? LITERARY_HEADER.trimEnd() + text.slice(legacy.length) : text;
}

export function assertLiteraryContinues(before: string, after: string): void {
  if (!currentHeader(after).startsWith(currentHeader(before))) {
    throw new Error('Accepted literary history changed. An explicit editorial review is required; no automatic rewrite is allowed.');
  }
}
