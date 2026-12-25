/*
 * Plain language:
 * Save and automatically publish validated prose without touching Clio's world or
 * technical history. Keep a spending ledger so hourly retries cannot buy rerolls.
 *
 * Technical role:
 * Validate sources and Git continuity, reserve at most one API attempt per New
 * York date, and append accepted prose atomically. GitHub commits reservations
 * before generation and narration separately after securing the technical pair.
 * Zero-cost failed attempts record unavailable narration without spending a slot.
 * Open Day Zero previews share that budget but bind to an ancestral Git snapshot;
 * they can never become accepted history or suppress the completed day's draft.
 * A separate editorial policy keeps manually authored days out of generation;
 * their committed text can be published with the creator's own attribution.
 */
import { closeSync, existsSync, openSync, readFileSync, renameSync, unlinkSync, writeFileSync } from 'node:fs';
import { execFileSync } from 'node:child_process';
import { isAbsolute, join, relative, resolve } from 'node:path';
import { randomUUID } from 'node:crypto';
import { readWorldFiles } from './advance.ts';
import { checkCommittedHistory } from './canonical.ts';
import { calendarDay } from '../src/technical-chronicle.ts';
import { validateWorld } from '../src/world.ts';
import { appendEntry, assertLiteraryContinues, dayId, factPackets, HASH, narrationHash as draftHash, normalized, quietNarration, sha256, validatedLiterary, validateNarration, validateNarrationShape } from '../src/literary-chronicle.ts';
import type { FactPacket, LiteraryEntry, Narration } from '../src/literary-chronicle.ts';
import { MAX_REQUEST_USD, MONTHLY_REQUEST_LIMIT, NarratorApiError, NarratorDraftError, NarratorRequestError, requestCostCeiling, requestNarration } from './openai-narrator.ts';
import type { NarratorConfig } from './openai-narrator.ts';

export const SKILL_PATH = 'skills/clio-chronicler/SKILL.md';
export const STATE_PATH = 'data/narration-state.json';
export const LITERARY_PATH = 'LITERARY_CHRONICLE.md';
export const EDITORIAL_PATH = 'data/narration-editorial.json';

export interface Attempt {
  id: string;
  run_scope: string;
  budget_date: string;
  packet: FactPacket;
  skill_hash: string;
  model: string;
  cost_ceiling_usd: number;
  status: 'reserved' | 'attempted' | 'failed' | 'draft' | 'accepted';
  draft: Narration | null;
  draft_hash: string | null;
  preview_source?: string;
  retry_of?: string;
  rejected_draft?: Narration;
}
export interface NarrationState { version: 1; attempts: Attempt[] }
type Options = { canonical?: boolean };

/** Read a file's committed text, returning null when it was absent at that revision. */
function committed(directory: string, path: string, revision = 'HEAD'): string | null {
  if (revision === 'HEAD^' && execFileSync('git', ['rev-list', '--parents', '-n', '1', 'HEAD'], { cwd: directory, encoding: 'utf8' }).trim().split(' ').length < 2) return null;
  const present = execFileSync('git', ['ls-tree', '--name-only', revision, '--', path], { cwd: directory, encoding: 'utf8' });
  if (!present.trim()) return null;
  return execFileSync('git', ['show', `${revision}:${path}`], { cwd: directory, encoding: 'utf8' });
}

/**
 * Recover a preview's original open-day facts from its saved Git revision so
 * the preview can still be checked after the real day has closed.
 */
async function previewPacket(directory: string, attempt: Attempt): Promise<FactPacket | undefined> {
  const revision = attempt.preview_source!;
  if (!/^[a-f0-9]{40}$/.test(revision) || attempt.status === 'accepted') throw new Error('Invalid noncanonical preview source or status.');
  // Keep the original open-day evidence available after that day closes. A
  // pinned ancestor, never an edited live packet, establishes this test's facts.
  execFileSync('git', ['merge-base', '--is-ancestor', revision, 'HEAD'], { cwd: directory, stdio: 'pipe' });
  const world: unknown = JSON.parse(committed(directory, 'data/world.json', revision) ?? 'null');
  validateWorld(world);
  const packets = await factPackets(world, committed(directory, 'CHRONICLE.md', revision) ?? '');
  return packets.find(packet => packet.day === 0 && !packet.complete && packet.day_id === attempt.packet?.day_id);
}

/** Reject removed reservations, rewritten saved drafts or backward changes in attempt status. */
function assertStateContinues(before: NarrationState, after: NarrationState): void {
  const allowed: Record<Attempt['status'], Attempt['status'][]> = {
    reserved: ['reserved', 'attempted', 'failed', 'draft', 'accepted'],
    attempted: ['attempted', 'failed', 'draft', 'accepted'], failed: ['failed'],
    draft: ['draft', 'accepted'], accepted: ['accepted'],
  };
  for (const saved of before.attempts) {
    const current = after.attempts.find(value => value.id === saved.id);
    const basis = { ...current, status: saved.status, draft: saved.draft, draft_hash: saved.draft_hash };
    if (!saved.rejected_draft && ['reserved', 'attempted'].includes(saved.status)) delete basis.rejected_draft;
    if (!current || JSON.stringify(basis) !== JSON.stringify(saved) ||
        !allowed[saved.status]?.includes(current.status) ||
        (saved.draft && (JSON.stringify(saved.draft) !== JSON.stringify(current.draft) || saved.draft_hash !== current.draft_hash))) {
      throw new Error('A spending reservation or saved draft changed. Preserve history for review.');
    }
  }
}

/**
 * Load and cross-check the world, literary entries, writing guide, policy and
 * spending ledger. Canonical mode also checks committed sources and preserved history.
 */
export async function readNarrationFiles(directory: string, options: Options = {}) {
  const pair = readWorldFiles(directory);
  const packets = await factPackets(pair.world, pair.chronicle);
  const editorialText = readFileSync(join(directory, EDITORIAL_PATH), 'utf8');
  const editorial: unknown = JSON.parse(editorialText);
  if (!editorial || typeof editorial !== 'object' || Object.keys(editorial).sort().join(',') !== 'manual_days,version' ||
      !('version' in editorial) || editorial.version !== 1 || !('manual_days' in editorial) || !Array.isArray(editorial.manual_days) ||
      editorial.manual_days.some(id => typeof id !== 'string' || !packets.some(packet => packet.day_id === id)) ||
      new Set(editorial.manual_days).size !== editorial.manual_days.length) throw new Error('Invalid narration editorial policy.');
  const manualDays = new Set<string>(editorial.manual_days);
  const literary = readFileSync(join(directory, LITERARY_PATH), 'utf8');
  const accepted = await validatedLiterary(literary, packets);
  const skill = normalized(readFileSync(join(directory, SKILL_PATH), 'utf8'));
  const skillHash = await sha256(skill);
  const stateText = readFileSync(join(directory, STATE_PATH), 'utf8');
  const raw: unknown = JSON.parse(stateText);
  if (!raw || typeof raw !== 'object' || Object.keys(raw).sort().join(',') !== 'attempts,version' ||
      (raw as NarrationState).version !== 1 || !Array.isArray((raw as NarrationState).attempts)) throw new Error('Malformed narration state.');
  const state = raw as NarrationState;
  const ids = new Set<string>();
  for (const attempt of state.attempts) {
    if (!attempt || typeof attempt !== 'object' ||
        Object.keys(attempt).sort().join(',') !== ['id','run_scope','budget_date','packet','skill_hash','model','cost_ceiling_usd','status','draft','draft_hash', ...['preview_source','retry_of','rejected_draft'].filter(key => key in attempt)].sort().join(',') ||
        typeof attempt.id !== 'string' || !/^[a-f0-9-]{36}$/.test(attempt.id) || ids.has(attempt.id) ||
        typeof attempt.run_scope !== 'string' || !/^[\w/-]{1,100}$/.test(attempt.run_scope) ||
        !/^\d{4}-\d{2}-\d{2}$/.test(attempt.budget_date) || !HASH.test(attempt.skill_hash) ||
        typeof attempt.model !== 'string' || !/^[\w.-]{1,100}$/.test(attempt.model) ||
        !Number.isFinite(attempt.cost_ceiling_usd) || attempt.cost_ceiling_usd < 0 || attempt.cost_ceiling_usd > MAX_REQUEST_USD ||
        (attempt.cost_ceiling_usd === 0 && attempt.status !== 'failed') ||
        !['reserved','attempted','failed','draft','accepted'].includes(attempt.status)) throw new Error('Invalid narration reservation.');
    ids.add(attempt.id);
    const isPreview = 'preview_source' in attempt;
    const packet = isPreview ? await previewPacket(directory, attempt) : packets.find(value => value.day_id === attempt.packet?.day_id);
    if (!packet || (!isPreview && !packet.complete) || JSON.stringify(packet) !== JSON.stringify(attempt.packet)) throw new Error('Narration source conflict. Preserve the draft and review the changed technical record.');
    if ('retry_of' in attempt) {
      const original = state.attempts.find(value => value.id === attempt.retry_of);
      if (!isPreview || !original?.preview_source || original.retry_of || original.status !== 'failed' ||
          original.budget_date !== attempt.budget_date || JSON.stringify(original.packet) !== JSON.stringify(packet) ||
          state.attempts.filter(value => value.retry_of === attempt.retry_of).length !== 1) throw new Error('Invalid one-time preview retry.');
    }
    if ('rejected_draft' in attempt) {
      if (attempt.status !== 'failed' || attempt.draft !== null) throw new Error('A rejected candidate cannot become a draft or accepted passage.');
      validateNarrationShape(attempt.rejected_draft, packet);
    }
    if (attempt.draft !== null) {
      validateNarration(attempt.draft, packet);
      if (!['draft', 'accepted'].includes(attempt.status) || attempt.draft_hash !== await draftHash(packet, attempt.skill_hash, attempt.model, attempt.draft)) {
        throw new Error('Draft checksum or status conflict. Review explicitly.');
      }
    } else if (attempt.draft_hash !== null || ['draft', 'accepted'].includes(attempt.status)) throw new Error('Missing narrator draft.');
  }
  if (options.canonical) {
    checkCommittedHistory(directory, pair.world, pair.chronicle);
    if (normalized(committed(directory, EDITORIAL_PATH) ?? '') !== normalized(editorialText)) throw new Error('Commit the editorial policy before narrating.');
    // A closed technical day must already be secured in Git before narration.
    for (const [path, content] of [['data/world.json', pair.worldText], ['CHRONICLE.md', pair.chronicle]]) {
      if (normalized(committed(directory, path) ?? '') !== normalized(content)) throw new Error('Commit the technical world and Chronicle before narrating.');
    }
    const before = committed(directory, LITERARY_PATH);
    if (before !== null) {
      assertLiteraryContinues(before, literary);
      const parent = committed(directory, LITERARY_PATH, 'HEAD^');
      if (parent !== null) assertLiteraryContinues(parent, before);
    }
    const oldState = committed(directory, STATE_PATH);
    if (oldState) {
      const old = JSON.parse(oldState) as NarrationState;
      assertStateContinues(old, state);
      const parentState = committed(directory, STATE_PATH, 'HEAD^');
      if (parentState) assertStateContinues(JSON.parse(parentState) as NarrationState, old);
    }
  }
  return { ...pair, packets, literary, accepted, skill, skillHash, state, stateText, manualDays };
}

/** Run one narration operation under a file lock, releasing it when the operation ends. */
async function locked<T>(directory: string, action: () => Promise<T>): Promise<T> {
  const path = join(directory, '.clio-narrate.lock');
  let handle: number;
  try { handle = openSync(path, 'wx'); }
  catch { throw new Error('Narration is locked; inspect the existing lock before retrying. Technical advancement is unaffected.'); }
  try { return await action(); } finally { closeSync(handle); unlinkSync(path); }
}

/** Save through a temporary file, refusing to overwrite evidence of an unfinished save. */
function atomicText(directory: string, path: string, text: string): void {
  const file = join(directory, path);
  const temp = `${file}.tmp`;
  if (existsSync(temp)) throw new Error('A pending literary save needs explicit review.');
  writeFileSync(temp, text, { flag: 'wx' });
  try { renameSync(temp, file); } finally { if (existsSync(temp)) unlinkSync(temp); }
}

/** Write the updated narration-attempt ledger using the guarded text-saving helper. */
function saveState(directory: string, state: NarrationState): void {
  atomicText(directory, STATE_PATH, JSON.stringify(state, null, 2) + '\n');
}

/** Record an unavailable day at zero cost, avoiding another marker for the same day and budget date. */
function saveUnavailable(directory: string, data: Awaited<ReturnType<typeof readNarrationFiles>>, packet: FactPacket, runScope: string, budgetDate: string): void {
  // One marker per source/date is enough. It contains no API response or key,
  // and is not an accepted literary passage or a charged request reservation.
  if (data.state.attempts.some(attempt => !attempt.preview_source && attempt.packet.day_id === packet.day_id && attempt.budget_date === budgetDate)) return;
  data.state.attempts.push({
    id: randomUUID(), run_scope: runScope, budget_date: budgetDate, packet,
    skill_hash: data.skillHash, model: 'unavailable', cost_ceiling_usd: 0,
    status: 'failed', draft: null, draft_hash: null,
  });
  saveState(directory, data.state);
}

/**
 * Ensure the next eligible missing day has a failure marker without spending.
 * Leave manually authored days and days with saved prose out of this fallback.
 */
export async function recordNarrationFailure(directory: string, runScope: string, now = new Date(), options: Options = {}) {
  return locked(directory, async () => {
    const data = await readNarrationFiles(directory, options);
    const packet = data.packets.find(value => value.complete && !data.manualDays.has(value.day_id) &&
      !data.accepted.some(entry => entry.day_id === value.day_id) &&
      !data.state.attempts.some(attempt => !attempt.preview_source && attempt.packet.day_id === value.day_id && attempt.draft !== null));
    if (!packet) return false;
    saveUnavailable(directory, data, packet, runScope, dayId(data.world, calendarDay(data.world, now)).split('@')[0]);
    return true;
  });
}

/**
 * Save free quiet-day entries and reserve one paid request when a day is eligible
 * and the budget permits it. Return the reservation and warnings; generation is separate.
 */
export async function prepareNarration(directory: string, config: NarratorConfig, runScope: string, now = new Date(), options: Options & { previewDayZero?: boolean; retryPreviewId?: string } = {}) {
  return locked(directory, async () => {
    const preview = options.previewDayZero === true;
    if (options.retryPreviewId && !preview) throw new Error('Only a manually requested Day Zero preview can request a diagnostic retry.');
    const data = await readNarrationFiles(directory, preview ? { canonical: true } : options);
    let literary = data.literary;
    let quietCount = 0;
    const warnings: string[] = [];
    if (preview && (calendarDay(data.world, now) !== 0 || !data.packets.some(packet => packet.day === 0 && !packet.complete && packet.events.length > 0))) {
      throw new Error('A paid preview requires still-open, eventful Day Zero on its actual calendar date.');
    }
    const missing = data.packets.filter(packet => (preview ? packet.day === 0 && !packet.complete : packet.complete) && !data.accepted.some(entry => entry.day_id === packet.day_id));
    const automatic = missing.filter(packet => !data.manualDays.has(packet.day_id));
    if (automatic.length !== missing.length) warnings.push('Manually authored days are awaiting the author; no API request or failure marker will be created for them.');
    // Quiet backfill is bounded too. It neither needs a key nor spends tokens.
    for (const packet of automatic.filter(value => value.events.length === 0).slice(0, 5)) {
      const result = quietNarration(packet);
      literary = appendEntry(literary, {
        ...result, start_turn: packet.start_turn, end_turn: packet.end_turn, source_hash: packet.source_hash,
        skill_hash: data.skillHash, model: 'deterministic-quiet-v1', accepted_at: now.toISOString(),
        acceptance: 'deterministic-quiet-v1', reviewed_by: 'tested-quiet-template-v1',
        draft_hash: await draftHash(packet, data.skillHash, 'deterministic-quiet-v1', result),
      }, data.packets);
      quietCount++;
    }
    if (literary !== data.literary) atomicText(directory, LITERARY_PATH, literary);
    const packet = automatic.find(value => value.events.length > 0 &&
      !data.state.attempts.some(attempt => Boolean(attempt.preview_source) === preview && attempt.packet.day_id === value.day_id && attempt.draft !== null));
    if (!packet) return { reservation: null, quietCount, warnings };
    if (!config.enabled) {
      warnings.push('Eventful days remain pending: paid narration is disabled.');
      return { reservation: null, quietCount, warnings };
    }
    const budgetDate = dayId(data.world, calendarDay(data.world, now)).split('@')[0];
    /** Mark unavailable completed-day narration while keeping test previews out of public failures. */
    const unavailable = () => { if (!preview) saveUnavailable(directory, data, packet, runScope, budgetDate); };
    if (data.state.attempts.some(attempt => attempt.budget_date > budgetDate)) throw new Error('The narration budget clock cannot move backward.');
    if (!config.apiKey) {
      unavailable();
      warnings.push('OPENAI_API_KEY is missing. No paid request was made; the technical record is untouched.');
      return { reservation: null, quietCount, warnings };
    }
    const paidAttempts = data.state.attempts.filter(attempt => attempt.cost_ceiling_usd > 0);
    const thisMonth = paidAttempts.filter(attempt => attempt.budget_date.slice(0, 7) === budgetDate.slice(0, 7));
    const today = paidAttempts.filter(attempt => attempt.budget_date === budgetDate);
    if (options.retryPreviewId && (today.length !== 1 || today[0].id !== options.retryPreviewId ||
        !today[0].preview_source || today[0].retry_of || today[0].status !== 'failed' ||
        JSON.stringify(today[0].packet) !== JSON.stringify(packet))) throw new Error('Only one explicit diagnostic retry of the exact failed Day Zero preview is permitted.');
    if (today.length > 0 && !options.retryPreviewId) {
      unavailable();
      warnings.push('Today already has a reserved API attempt; hourly retries spend nothing.');
      return { reservation: null, quietCount, warnings };
    }
    let ceiling: number;
    try { ceiling = requestCostCeiling(packet, data.skill, config, preview ? 'preview' : 'complete'); }
    catch (error) {
      unavailable();
      warnings.push(`Request bounds prevent narration. ${error instanceof NarratorRequestError ? error.message + ' ' : ''}No API call was made.`);
      return { reservation: null, quietCount, warnings };
    }
    if (thisMonth.length >= MONTHLY_REQUEST_LIMIT || thisMonth.reduce((total, attempt) => total + attempt.cost_ceiling_usd, 0) + ceiling > config.monthlyUsd) {
      unavailable();
      warnings.push('Monthly narration budget reached; missing passages remain pending.');
      return { reservation: null, quietCount, warnings };
    }
    const attempt: Attempt = {
      id: randomUUID(), run_scope: runScope, budget_date: budgetDate, packet,
      skill_hash: data.skillHash, model: config.model, cost_ceiling_usd: ceiling,
      status: 'reserved', draft: null, draft_hash: null,
      ...(preview ? { preview_source: execFileSync('git', ['rev-parse', 'HEAD'], { cwd: directory, encoding: 'utf8' }).trim() } : {}),
      ...(options.retryPreviewId ? { retry_of: options.retryPreviewId } : {}),
    };
    data.state.attempts.push(attempt);
    saveState(directory, data.state);
    return { reservation: attempt.id, quietCount, warnings };
  });
}

/**
 * Consume this run's unused reservation, request prose and save a valid draft
 * or failed attempt. The publication step handles any resulting accepted entry.
 */
export async function generateReserved(directory: string, id: string, runScope: string, config: NarratorConfig,
  client: typeof requestNarration = requestNarration, options: Options = {}) {
  return locked(directory, async () => {
    const data = await readNarrationFiles(directory, options);
    const attempt = data.state.attempts.find(value => value.id === id);
    if (!attempt || attempt.run_scope !== runScope || attempt.status !== 'reserved') throw new Error('No unused reservation belongs to this run attempt.');
    if (data.manualDays.has(attempt.packet.day_id)) return { draft: false, warning: 'This day is manually authored. No API request was made; the existing reservation remains preserved.' };
    if (data.accepted.some(entry => entry.day_id === attempt.packet.day_id)) return { draft: false, warning: 'This day already has accepted prose.' };
    if (options.canonical && normalized(committed(directory, STATE_PATH) ?? '') !== normalized(data.stateText)) {
      throw new Error('Commit and push the spending reservation before sending an API request.');
    }
    const mode = attempt.preview_source ? 'preview' : 'complete';
    if (attempt.skill_hash !== data.skillHash || attempt.model !== config.model ||
        requestCostCeiling(attempt.packet, data.skill, config, mode) > attempt.cost_ceiling_usd) throw new Error('Narrator instructions, model or price changed after reservation. Review before retrying.');
    attempt.status = 'attempted';
    saveState(directory, data.state);
    try {
      const result = await client(attempt.packet, data.skill, config, undefined, mode);
      validateNarration(result, attempt.packet);
      attempt.draft = result;
      attempt.draft_hash = await draftHash(attempt.packet, attempt.skill_hash, attempt.model, result);
      attempt.status = 'draft';
      saveState(directory, data.state);
      return { draft: true, warning: attempt.preview_source ? 'A noncanonical Day Zero preview is saved. The day remains open and no literary passage was published.' : 'Validated prose is saved. Commit it before automatic publication.' };
    } catch (error) {
      // Deliberately do not log an arbitrary client error, response or secret.
      attempt.status = 'failed'; attempt.draft = null; attempt.draft_hash = null;
      if (error instanceof NarratorDraftError) attempt.rejected_draft = error.candidate;
      saveState(directory, data.state);
      return { draft: false, warning: error instanceof NarratorApiError ? error.message : 'Narration failed validation, saving, or the API request. The technical world is untouched; retry a missing day on a later budget date.' };
    }
  });
}

/**
 * Append an exact saved draft and mark its ledger record accepted. If an earlier
 * attempt saved the passage but not the status, finish that status update only.
 */
function publishSavedDraft(directory: string, data: Awaited<ReturnType<typeof readNarrationFiles>>, attempt: Attempt,
  acceptance: 'creator-review' | 'automatic-validation-v1', reviewer: string, now: Date, options: Options): boolean {
  if (!attempt.draft || !attempt.draft_hash || attempt.preview_source || !attempt.packet.complete) throw new Error('Only a completed-day draft can be published.');
  if (options.canonical) {
    const saved = JSON.parse(committed(directory, STATE_PATH) ?? '{}') as NarrationState;
    if (!saved.attempts?.some(value => value.id === attempt.id && value.draft_hash === attempt.draft_hash)) throw new Error('Commit the saved draft before publication.');
  }
  const existing = data.accepted.find(entry => entry.day_id === attempt.packet.day_id);
  if (existing && existing.draft_hash !== attempt.draft_hash) throw new Error('This literary day is already accepted and cannot be overwritten.');
  if (!existing) {
    const packet = attempt.packet;
    const entry: LiteraryEntry = { ...attempt.draft,
      start_turn: packet.start_turn, end_turn: packet.end_turn, source_hash: packet.source_hash,
      skill_hash: attempt.skill_hash, model: attempt.model, accepted_at: now.toISOString(),
      acceptance, reviewed_by: reviewer, draft_hash: attempt.draft_hash,
    };
    const next = appendEntry(data.literary, entry, data.packets);
    atomicText(directory, LITERARY_PATH, next);
    data.literary = next;
    data.accepted.push(entry);
  }
  // If this second save fails, the published Markdown wins. The next retry
  // reconciles the ledger without rewriting the passage or requesting prose.
  attempt.status = 'accepted';
  saveState(directory, data.state);
  return !existing;
}

/**
 * Publish up to five eligible saved drafts, excluding previews and manual days.
 * Reuse their existing prose so publication retries need no further API request.
 */
export async function publishAutomatic(directory: string, now = new Date(), options: Options = {}) {
  return locked(directory, async () => {
    const data = await readNarrationFiles(directory, options);
    const drafts = data.state.attempts.filter(attempt => !attempt.preview_source && attempt.status === 'draft' &&
      !data.manualDays.has(attempt.packet.day_id) &&
      !data.accepted.some(entry => entry.day_id === attempt.packet.day_id && entry.draft_hash !== attempt.draft_hash)).slice(0, 5);
    let published = 0;
    for (const attempt of drafts) {
      if (publishSavedDraft(directory, data, attempt, 'automatic-validation-v1', 'automated-validation-v1', now, options)) published++;
    }
    return published;
  });
}

/**
 * Publish an authored JSON passage for a listed, closed day with the author's
 * attribution. Preserve any accepted entry and leave paid-attempt records untouched.
 */
export async function publishManual(directory: string, day: string, file: string, author: string, now = new Date(), options: Options = {}) {
  return locked(directory, async () => {
    const data = await readNarrationFiles(directory, options);
    const packet = data.packets.find(value => value.day_id === day);
    if (!packet?.complete || !data.manualDays.has(day)) throw new Error('Manual publication requires a completed, manually authored day.');
    if (!/^[\p{L}\p{N} ._-]{1,100}$/u.test(author)) throw new Error('Supply the author attribution.');
    const path = relative(resolve(directory), resolve(directory, file)).replaceAll('\\', '/');
    if (isAbsolute(path) || path === '..' || path.startsWith('../')) throw new Error('The authored source must be inside this repository.');
    const text = readFileSync(join(directory, path), 'utf8');
    if (options.canonical && normalized(committed(directory, path) ?? '') !== normalized(text)) throw new Error('Commit the authored source before publication.');
    const source: unknown = JSON.parse(text);
    if (!source || typeof source !== 'object' || Object.keys(source).sort().join(',') !== 'prose,title') throw new Error('The authored source must contain only title and prose.');
    const narration = { ...source, day_id: day, cited_event_ids: packet.events.map(event => event.id) };
    validateNarration(narration, packet);
    const existing = data.accepted.find(entry => entry.day_id === day);
    if (existing) {
      if (existing.acceptance === 'creator-authored' && existing.reviewed_by === author &&
          existing.draft_hash === await draftHash(packet, existing.skill_hash, existing.model, narration)) return false;
      throw new Error('This literary day is already accepted and cannot be overwritten.');
    }
    const model = 'creator-authored-v1';
    const next = appendEntry(data.literary, { ...narration,
      start_turn: packet.start_turn, end_turn: packet.end_turn, source_hash: packet.source_hash,
      skill_hash: data.skillHash, model, accepted_at: now.toISOString(), acceptance: 'creator-authored',
      reviewed_by: author, draft_hash: await draftHash(packet, data.skillHash, model, narration),
    }, data.packets);
    atomicText(directory, LITERARY_PATH, next);
    return true;
  });
}

/**
 * Publish the exact saved draft identified by a reviewer's supplied fingerprint.
 * This supports explicit reviews; daily publication uses publishAutomatic instead.
 */
export async function acceptDraft(directory: string, day: string, expectedHash: string, reviewer: string, now = new Date(), options: Options = {}) {
  return locked(directory, async () => {
    const data = await readNarrationFiles(directory, options);
    const existing = data.accepted.find(entry => entry.day_id === day);
    if (existing) {
      if (existing.draft_hash === expectedHash) return false;
      throw new Error('This literary day is already accepted and cannot be overwritten.');
    }
    const attempt = data.state.attempts.find(value => !value.preview_source && value.packet.day_id === day && value.status === 'draft' && value.draft_hash === expectedHash);
    if (!attempt?.draft || !HASH.test(expectedHash) || !/^[\p{L}\p{N} ._-]{1,100}$/u.test(reviewer)) throw new Error('Review the exact saved draft and supply its SHA-256 and reviewer name.');
    return publishSavedDraft(directory, data, attempt, 'creator-review', reviewer, now, options);
  });
}
