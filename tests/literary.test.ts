/*
 * Plain language:
 * Prove that literary history stays attached to real completed days and cannot
 * advance, rewrite or hold back the world when narration is missing or fails.
 *
 * Technical role:
 * Use disposable file/Git fixtures and mocked HTTP responses. Exercise source
 * hashes, automatic publication, authorship, budgeting and escaped paired HTML.
 * No test contacts OpenAI or edits the repository's canonical world files.
 */
import assert from 'node:assert/strict';
import { copyFileSync, existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import fs from 'node:fs';
import { syncBuiltinESMExports } from 'node:module';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';
import { execFileSync } from 'node:child_process';
import test from 'node:test';
import type { TestContext } from 'node:test';
import { advanceFiles, readWorldFiles } from '../scripts/advance.ts';
import { acceptDraft, EDITORIAL_PATH, generateReserved, LITERARY_PATH, prepareNarration, publishAutomatic, publishManual, readNarrationFiles, recordNarrationFailure, SKILL_PATH, STATE_PATH } from '../scripts/narration-store.ts';
import { publicNarrationStatus } from '../scripts/narration-status.ts';
import { dryRun, previewDayZero } from '../scripts/narrate.ts';
import { MAX_OUTPUT_TOKENS, MAX_REQUEST_BYTES, NarratorDraftError, narratorConfig, requestCostCeiling, requestNarration, responseRequest, VERIFIED_MODEL } from '../scripts/openai-narrator.ts';
import { appendEntry, assertLiteraryContinues, factPackets, LEGACY_LITERARY_HEADER, LITERARY_HEADER, quietNarration, readLiterary, validateNarration } from '../src/literary-chronicle.ts';
import type { FactPacket, Narration } from '../src/literary-chronicle.ts';
import { pairedDays, renderChroniclePairs } from '../src/chronicle-view.ts';

const nextMorning = new Date('2026-12-18T15:00:00Z');
const config = narratorConfig({ CLIO_NARRATION_ENABLED: 'enabled', OPENAI_API_KEY: 'fixture-key-never-sent' });

/** Create an isolated Turn 1 world, optionally close Day Zero, and arrange cleanup after the test. */
function fixture(t: TestContext, closed = true): string {
  const directory = mkdtempSync(join(tmpdir(), 'clio-literary-'));
  mkdirSync(join(directory, 'data'));
  mkdirSync(join(directory, 'skills/clio-chronicler'), { recursive: true });
  const saved = JSON.parse(readFileSync(new URL('../data/world.json', import.meta.url), 'utf8'));
  const world = saved.tectonics?.origin ?? saved;
  Object.assign(world, { turn: 1, scheduledTurns: 0, forest: [[3, 3]],
    lastAdvancedAt: '2026-12-17T20:00:00.000Z', automationStartedAt: '2026-12-17T20:01:00.000Z',
    calendar: { dayZero: '2026-12-17', timeZone: 'America/New_York' }, rng: { seed: world.rng.seed, state: world.rng.seed } });
  writeFileSync(join(directory, 'data/world.json'), JSON.stringify(world));
  writeFileSync(join(directory, 'CHRONICLE.md'), `# The Chronicle of Clio\n\n## Day Zero — December 17, 2026\n\nThe First God created a lifeless ocean world with three small islands.\n\nStatus: In progress.\nTurns: 0 → 1 (1 manual, 0 automatic).\nSummary: The First God planted one forest tile.\nTurn: 1.\n\nEvent: creator intervention; turn 1; cell (3, 3). The First Planting: the First God planted the First Forest. Life entered the world for the first time.\n`);
  writeFileSync(join(directory, LITERARY_PATH), LITERARY_HEADER);
  writeFileSync(join(directory, STATE_PATH), '{"version":1,"attempts":[]}\n');
  writeFileSync(join(directory, EDITORIAL_PATH), '{"version":1,"manual_days":[]}\n');
  copyFileSync(new URL(`../${SKILL_PATH}`, import.meta.url), join(directory, SKILL_PATH));
  if (closed) advanceFiles(directory, { mode: 'chronicle' }, nextMorning);
  t.after(() => {
    assert.ok(resolve(directory).startsWith(join(resolve(tmpdir()), 'clio-literary-')));
    rmSync(directory, { recursive: true, force: true });
  });
  return directory;
}

/** Capture the technical files as text so narration tests can prove they stayed unchanged. */
function technicalBytes(directory: string) {
  return ['data/world.json', 'CHRONICLE.md'].map(path => readFileSync(join(directory, path), 'utf8'));
}

/** Make a mock First Planting response using the supplied day's identity and event references. */
function prose(packet: FactPacket): Narration {
  return { day_id: packet.day_id, title: 'The First Planting',
    prose: 'The First God planted the First Forest upon a single patch of land. The three islands and their surrounding waters remained unchanged.',
    cited_event_ids: packet.events.map(event => event.id) };
}

/** Prepare and save a mock draft through the real storage functions, then return its attempt record. */
async function draft(directory: string) {
  const preparation = await prepareNarration(directory, config, 'fixture/1', nextMorning);
  assert.ok(preparation.reservation);
  await generateReserved(directory, preparation.reservation, 'fixture/1', config, async packet => prose(packet));
  const state = await readNarrationFiles(directory);
  const attempt = state.state.attempts[0];
  assert.equal(attempt.status, 'draft');
  return attempt;
}

/** Run Git in the fixture with a test identity and return the command's output. */
function git(directory: string, ...args: string[]) {
  return execFileSync('git', ['-c', 'user.name=Clio tests', '-c', 'user.email=clio-tests@example.invalid', ...args], { cwd: directory, encoding: 'utf8', stdio: ['ignore', 'pipe', 'pipe'] });
}
/** Commit the fixture's files so publication tests can enforce the normal Git checks. */
function commit(directory: string) { git(directory, 'add', '.'); git(directory, 'commit', '-m', 'Save isolated literary fixture'); }

test('fact packets contain only verified planting facts and keep a closed source hash stable', async t => {
  const directory = fixture(t);
  const initial = await readNarrationFiles(directory);
  const packet = initial.packets[0];
  assert.equal(packet.day_id, '2026-12-17@America/New_York');
  assert.deepEqual([packet.start_turn, packet.end_turn, packet.forest_before, packet.forest_after], [0, 1, 0, 1]);
  assert.equal(packet.events.length, 1);
  assert.equal(packet.events[0].kind, 'planting');
  assert.deepEqual(packet.events[0].cell, [3, 3]);
  assert.ok(!JSON.stringify(packet).includes('weather'));
  assert.ok(!JSON.stringify(packet).includes('rng'));
  advanceFiles(directory, { mode: 'automatic' }, new Date('2026-12-19T15:00:00Z'));
  const later = await readNarrationFiles(directory);
  assert.deepEqual(later.packets[0], packet);
});

test('open Day Zero stays pending and makes no reservation even with credentials', async t => {
  const directory = fixture(t, false);
  const before = technicalBytes(directory);
  const result = await prepareNarration(directory, config, 'fixture/1', new Date('2026-12-17T22:00:00Z'));
  assert.equal(result.reservation, null);
  assert.equal(result.quietCount, 0);
  assert.equal(readFileSync(join(directory, LITERARY_PATH), 'utf8'), LITERARY_HEADER);
  const data = await readNarrationFiles(directory);
  assert.match(renderChroniclePairs(data.world, data.chronicle, []), /Awaiting the Chronicler/);
  assert.deepEqual(technicalBytes(directory), before);
});

test('a manually authored closed day reserves nothing, avoids a loss notice, and leaves the daily turn usable', async t => {
  const directory = fixture(t);
  const before = technicalBytes(directory);
  const day = '2026-12-17@America/New_York';
  writeFileSync(join(directory, EDITORIAL_PATH), JSON.stringify({ version: 1, manual_days: [day] }));
  const prepared = await prepareNarration(directory, config, 'manual/1', nextMorning);
  assert.equal(prepared.reservation, null);
  assert.equal(prepared.quietCount, 0);
  assert.match(prepared.warnings[0], /Manually authored/);
  assert.equal(await recordNarrationFailure(directory, 'manual/1', nextMorning), false);
  const data = await readNarrationFiles(directory);
  assert.equal(data.state.attempts.length, 0);
  assert.equal(data.literary, LITERARY_HEADER);
  const status = await publicNarrationStatus(directory);
  assert.deepEqual(status, { conflict: false, days: [{ day_id: day, status: 'manual' }] });
  const html = renderChroniclePairs(data.world, data.chronicle, [], undefined, status.days);
  assert.match(html, /Awaiting the author/);
  assert.ok(!html.includes('The Chronicle for this day was lost.'));
  assert.deepEqual(technicalBytes(directory), before);
  assert.equal(advanceFiles(directory, { mode: 'automatic' }, nextMorning), 1);
  assert.equal(readWorldFiles(directory).world.turn, 2);
});

test('manual authorship blocks an explicit open-day API preview and any previously reserved request', async t => {
  const directory = fixture(t, false);
  git(directory, 'init'); commit(directory);
  const today = new Date('2026-12-17T22:00:00Z');
  const prepared = await prepareNarration(directory, config, 'preview/1', today, { previewDayZero: true });
  commit(directory);
  const day = '2026-12-17@America/New_York';
  writeFileSync(join(directory, EDITORIAL_PATH), JSON.stringify({ version: 1, manual_days: [day] }));
  commit(directory);
  const ledger = readFileSync(join(directory, STATE_PATH), 'utf8');
  const result = await generateReserved(directory, prepared.reservation!, 'preview/1', config, async () => { assert.fail('A manually authored day must not call the API.'); }, { canonical: true });
  assert.equal(result.draft, false);
  assert.match(result.warning, /manually authored/);
  const repeated = await prepareNarration(directory, config, 'preview/2', today, { previewDayZero: true });
  assert.equal(repeated.reservation, null);
  assert.equal(readFileSync(join(directory, STATE_PATH), 'utf8'), ledger);
  const data = await readNarrationFiles(directory);
  const status = await publicNarrationStatus(directory);
  assert.match(renderChroniclePairs(data.world, data.chronicle, [], undefined, status.days), /Awaiting the author/);
  assert.equal(data.packets[0].complete, false);
});

test('manual authorship applies only to named days and other eventful days remain eligible', async t => {
  const directory = fixture(t);
  writeFileSync(join(directory, EDITORIAL_PATH), JSON.stringify({ version: 1, manual_days: ['2026-12-18@America/New_York'] }));
  const prepared = await prepareNarration(directory, config, 'automatic/1', nextMorning);
  assert.ok(prepared.reservation);
  const attempt = (await readNarrationFiles(directory)).state.attempts[0];
  assert.equal(attempt.packet.day_id, '2026-12-17@America/New_York');
});

test('invalid editorial policies stop narration rather than silently permitting a paid request', async t => {
  const directory = fixture(t);
  for (const policy of [null, { version: 1, manual_days: ['unknown'] }, { version: 1, manual_days: ['2026-12-17@America/New_York', '2026-12-17@America/New_York'] }]) {
    writeFileSync(join(directory, EDITORIAL_PATH), JSON.stringify(policy));
    await assert.rejects(prepareNarration(directory, config, 'manual/1', nextMorning), /editorial policy/);
    assert.equal(JSON.parse(readFileSync(join(directory, STATE_PATH), 'utf8')).attempts.length, 0);
    assert.deepEqual(await publicNarrationStatus(directory), { conflict: true, days: [] });
  }
});

test('quiet zero-turn days are accepted once without credentials and backfill by stable ID', async t => {
  const directory = fixture(t);
  advanceFiles(directory, { mode: 'chronicle' }, new Date('2026-12-21T15:00:00Z'));
  const before = technicalBytes(directory);
  const result = await prepareNarration(directory, narratorConfig({}), 'fixture/1', new Date('2026-12-21T15:00:00Z'));
  assert.equal(result.quietCount, 3);
  assert.equal(result.reservation, null);
  const data = await readNarrationFiles(directory);
  assert.deepEqual(data.accepted.map(entry => entry.day_id), ['2026-12-18@America/New_York', '2026-12-19@America/New_York', '2026-12-20@America/New_York']);
  assert.ok(data.accepted.every(entry => entry.start_turn === 1 && entry.end_turn === 1));
  const bytes = readFileSync(join(directory, LITERARY_PATH), 'utf8');
  await prepareNarration(directory, narratorConfig({}), 'fixture/2', new Date('2026-12-21T16:00:00Z'));
  assert.equal(readFileSync(join(directory, LITERARY_PATH), 'utf8'), bytes);
  assert.deepEqual(technicalBytes(directory), before);
});

test('one missing eventful day produces a stable draft, explicit acceptance and no rerolls', async t => {
  const directory = fixture(t);
  const before = technicalBytes(directory);
  const attempt = await draft(directory);
  assert.equal(readFileSync(join(directory, LITERARY_PATH), 'utf8'), LITERARY_HEADER);
  await assert.rejects(acceptDraft(directory, attempt.packet.day_id, '0'.repeat(64), 'Michael', nextMorning), /exact saved draft/);
  assert.equal(await acceptDraft(directory, attempt.packet.day_id, attempt.draft_hash!, 'Michael', nextMorning), true);
  const acceptedBytes = readFileSync(join(directory, LITERARY_PATH), 'utf8');
  assert.equal(await acceptDraft(directory, attempt.packet.day_id, attempt.draft_hash!, 'Michael', nextMorning), false);
  assert.equal((await prepareNarration(directory, config, 'fixture/2', new Date('2026-12-19T15:00:00Z'))).reservation, null);
  assert.equal(readFileSync(join(directory, LITERARY_PATH), 'utf8'), acceptedBytes);
  await assert.rejects(generateReserved(directory, attempt.id, 'fixture/1', config, async () => { throw new Error('Must not call'); }), /unused reservation/);
  assert.deepEqual(technicalBytes(directory), before);
});

test('automatic publication commits a validated daily account once without creator approval or another request', async t => {
  const directory = fixture(t);
  git(directory, 'init'); commit(directory);
  const before = technicalBytes(directory);
  const prepared = await prepareNarration(directory, config, 'automatic/1', nextMorning, { canonical: true });
  commit(directory);
  let requests = 0;
  await generateReserved(directory, prepared.reservation!, 'automatic/1', config, async packet => { requests++; return prose(packet); }, { canonical: true });
  await assert.rejects(publishAutomatic(directory, nextMorning, { canonical: true }), /Commit the saved draft/);
  assert.equal(readFileSync(join(directory, LITERARY_PATH), 'utf8'), LITERARY_HEADER);
  commit(directory);
  assert.equal(await publishAutomatic(directory, nextMorning, { canonical: true }), 1);
  const published = await readNarrationFiles(directory, { canonical: true });
  assert.equal(published.accepted[0].acceptance, 'automatic-validation-v1');
  assert.equal(published.accepted[0].reviewed_by, 'automated-validation-v1');
  assert.equal(published.state.attempts[0].status, 'accepted');
  const saved = [published.literary, published.stateText];
  commit(directory);
  assert.equal(await publishAutomatic(directory, nextMorning, { canonical: true }), 0);
  assert.equal((await prepareNarration(directory, config, 'automatic/2', nextMorning, { canonical: true })).reservation, null);
  assert.equal(requests, 1);
  assert.deepEqual([readFileSync(join(directory, LITERARY_PATH), 'utf8'), readFileSync(join(directory, STATE_PATH), 'utf8')], saved);
  const html = renderChroniclePairs(published.world, published.chronicle, published.accepted);
  assert.match(html, /The First Planting/);
  assert.ok(!html.includes('Awaiting review'));
  assert.deepEqual(technicalBytes(directory), before);
});

test('automatic publication skips failed requests and keeps the lost-chronicle fallback', async t => {
  const directory = fixture(t);
  const before = technicalBytes(directory);
  const prepared = await prepareNarration(directory, config, 'failed/1', nextMorning);
  await generateReserved(directory, prepared.reservation!, 'failed/1', config, async () => { throw new Error('Fixture API failure'); });
  assert.equal(await publishAutomatic(directory, nextMorning), 0);
  const data = await readNarrationFiles(directory);
  const status = await publicNarrationStatus(directory);
  assert.equal(data.accepted.length, 0);
  assert.match(renderChroniclePairs(data.world, data.chronicle, data.accepted, undefined, status.days), /The Chronicle for this day was lost/);
  assert.deepEqual(technicalBytes(directory), before);
});

test('automatic publication excludes manual days and preserves paid previews after their day closes', async t => {
  const manual = fixture(t);
  const attempt = await draft(manual);
  writeFileSync(join(manual, EDITORIAL_PATH), JSON.stringify({ version: 1, manual_days: [attempt.packet.day_id] }));
  assert.equal(await publishAutomatic(manual, nextMorning), 0);
  assert.equal((await readNarrationFiles(manual)).accepted.length, 0);

  const preview = fixture(t, false);
  git(preview, 'init'); commit(preview);
  const today = new Date('2026-12-17T22:00:00Z');
  const prepared = await prepareNarration(preview, config, 'preview/1', today, { previewDayZero: true });
  commit(preview);
  await generateReserved(preview, prepared.reservation!, 'preview/1', config, async packet => prose(packet), { canonical: true });
  commit(preview);
  advanceFiles(preview, { mode: 'chronicle' }, nextMorning);
  commit(preview);
  const ledger = readFileSync(join(preview, STATE_PATH), 'utf8');
  assert.equal(await publishAutomatic(preview, nextMorning, { canonical: true }), 0);
  assert.equal(readFileSync(join(preview, STATE_PATH), 'utf8'), ledger);
  assert.equal((await readNarrationFiles(preview)).accepted.length, 0);
});

test('automatic publication recovers a ledger save failure without replacing the already published passage', async t => {
  const directory = fixture(t);
  git(directory, 'init'); commit(directory);
  await draft(directory);
  commit(directory);
  const before = technicalBytes(directory);
  const rename = fs.renameSync;
  const failing = t.mock.method(fs, 'renameSync', (from: fs.PathLike, to: fs.PathLike) => {
    if (String(to) === join(directory, STATE_PATH)) throw new Error('Fixture ledger save failure');
    return rename(from, to);
  });
  syncBuiltinESMExports();
  try {
    await assert.rejects(publishAutomatic(directory, nextMorning, { canonical: true }), /Fixture ledger save failure/);
  } finally { failing.mock.restore(); syncBuiltinESMExports(); }
  const passage = readFileSync(join(directory, LITERARY_PATH), 'utf8');
  assert.equal((await readNarrationFiles(directory)).accepted.length, 1);
  assert.equal(await publishAutomatic(directory, nextMorning, { canonical: true }), 0);
  assert.equal(readFileSync(join(directory, LITERARY_PATH), 'utf8'), passage);
  assert.equal((await readNarrationFiles(directory)).state.attempts[0].status, 'accepted');
  assert.deepEqual(technicalBytes(directory), before);
});

test('the committed manual Day Zero text publishes with authorship and preserves history and the spending ledger', async t => {
  const directory = fixture(t);
  const day = '2026-12-17@America/New_York';
  const path = 'authored-day-zero.json';
  const source = readFileSync(new URL('../examples/day-zero-prose.json', import.meta.url), 'utf8');
  writeFileSync(join(directory, EDITORIAL_PATH), JSON.stringify({ version: 1, manual_days: [day] }));
  writeFileSync(join(directory, LITERARY_PATH), LEGACY_LITERARY_HEADER);
  git(directory, 'init'); commit(directory);
  writeFileSync(join(directory, path), source);
  await assert.rejects(publishManual(directory, day, path, 'Michael Crombie', nextMorning, { canonical: true }), /Commit the authored source/);
  commit(directory);
  const before = technicalBytes(directory);
  const ledger = readFileSync(join(directory, STATE_PATH), 'utf8');
  assert.equal(await publishManual(directory, day, path, 'Michael Crombie', nextMorning, { canonical: true }), true);
  const data = await readNarrationFiles(directory, { canonical: true });
  assert.equal(data.accepted[0].prose, JSON.parse(source).prose);
  assert.equal(data.accepted[0].acceptance, 'creator-authored');
  assert.equal(data.accepted[0].reviewed_by, 'Michael Crombie');
  assert.equal(data.accepted[0].source_hash, data.packets[0].source_hash);
  assert.equal(readFileSync(join(directory, STATE_PATH), 'utf8'), ledger);
  assert.ok(data.literary.startsWith(LITERARY_HEADER));
  assertLiteraryContinues(LEGACY_LITERARY_HEADER, data.literary);
  assert.throws(() => assertLiteraryContinues(data.literary, data.literary.replace('boundless ocean', 'endless ocean')), /history changed/);
  commit(directory);
  assert.equal(await publishManual(directory, day, path, 'Michael Crombie', nextMorning, { canonical: true }), false);
  assert.equal(readFileSync(join(directory, LITERARY_PATH), 'utf8'), data.literary);
  const status = await publicNarrationStatus(directory);
  assert.deepEqual(status.days, []);
  const html = renderChroniclePairs(data.world, data.chronicle, data.accepted, undefined, status.days);
  assert.match(html, /The Making of a World/);
  assert.ok(!html.includes('Awaiting the author'));
  writeFileSync(join(directory, path), source.replace('boundless ocean', 'endless ocean'));
  commit(directory);
  await assert.rejects(publishManual(directory, day, path, 'Michael Crombie', nextMorning, { canonical: true }), /cannot be overwritten/);
  assert.deepEqual(technicalBytes(directory), before);
});

test('manual publication rejects open days, unlisted days and sources outside the repository', async t => {
  const day = '2026-12-17@America/New_York';
  const open = fixture(t, false);
  writeFileSync(join(open, EDITORIAL_PATH), JSON.stringify({ version: 1, manual_days: [day] }));
  await assert.rejects(publishManual(open, day, 'source.json', 'Michael', nextMorning), /completed, manually authored/);
  const closed = fixture(t);
  await assert.rejects(publishManual(closed, day, 'source.json', 'Michael', nextMorning), /completed, manually authored/);
  writeFileSync(join(closed, EDITORIAL_PATH), JSON.stringify({ version: 1, manual_days: [day] }));
  await assert.rejects(publishManual(closed, day, '../source.json', 'Michael', nextMorning), /inside this repository/);
});

test('late accepted Day Zero joins quiet days by ID instead of file position', async t => {
  const directory = fixture(t);
  advanceFiles(directory, { mode: 'chronicle' }, new Date('2026-12-20T15:00:00Z'));
  await prepareNarration(directory, narratorConfig({}), 'fixture/quiet', new Date('2026-12-20T15:00:00Z'));
  const attempt = await draft(directory);
  await acceptDraft(directory, attempt.packet.day_id, attempt.draft_hash!, 'Michael', nextMorning);
  const data = await readNarrationFiles(directory);
  assert.equal(data.accepted.at(-1)!.day_id, '2026-12-17@America/New_York');
  const rows = pairedDays(data.world, data.chronicle, data.accepted);
  assert.deepEqual(rows.map(row => row.day_id), data.packets.map(packet => packet.day_id).reverse());
  assert.equal(rows[0].literary, undefined);
  assert.equal(rows.at(-1)!.literary!.title, 'The First Planting');
  assert.equal(rows[1].literary!.title, 'The Unchanged Bounds');
});

test('paired markup escapes source text, keeps technical first, and has responsive columns', async t => {
  const directory = fixture(t);
  const data = await readNarrationFiles(directory);
  const technical = data.chronicle.replace('The First God created', '<script>alert("unsafe")</script> The First God created');
  const html = renderChroniclePairs(data.world, technical, []);
  assert.ok(!html.includes('<script>'));
  assert.ok(html.includes('&lt;script&gt;'));
  assert.ok(html.indexOf('class="technical-chronicle"') < html.indexOf('class="literary-chronicle"'));
  assert.match(html, /class="chronicle-pair"/);
  const css = readFileSync(new URL('../style.css', import.meta.url), 'utf8');
  assert.match(css, /repeat\(2, minmax\(0, 1fr\)\)/);
  assert.match(css, /@media \(max-width: 700px\)[\s\S]*grid-template-columns: minmax\(0, 1fr\)/);
});

test('invalid narrator IDs, event citations, types, excessive text and invented claims are rejected', async t => {
  const packet = (await readNarrationFiles(fixture(t))).packets[0];
  const good = prose(packet);
  for (const bad of [
    null, { ...good, day_id: 'wrong' }, { ...good, prose: 3 }, { ...good, title: '' },
    { ...good, cited_event_ids: [] }, { ...good, cited_event_ids: ['invented'] },
    { ...good, cited_event_ids: [good.cited_event_ids[0], good.cited_event_ids[0]] },
    { ...good, extra: true }, { ...good, prose: 'word '.repeat(181).trim() },
    { ...good, prose: 'Winds stirred the leaves of the First Forest.' },
    { ...good, prose: 'The forest expanded across the island.' },
    { ...good, prose: '<script>The First God planted.</script>' },
  ]) assert.throws(() => validateNarration(bad, packet));
  assert.doesNotThrow(() => validateNarration(good, packet));
});

test('stored source conflicts and duplicate or open-day literary records are rejected', async t => {
  const directory = fixture(t);
  const attempt = await draft(directory);
  await acceptDraft(directory, attempt.packet.day_id, attempt.draft_hash!, 'Michael', nextMorning);
  const data = await readNarrationFiles(directory);
  assert.throws(() => readLiterary(data.literary.replace(data.packets[0].source_hash, '0'.repeat(64)), data.packets), /source conflict/);
  assert.throws(() => readLiterary(data.literary + '\n' + data.literary.slice(data.literary.indexOf('## ')), data.packets), /source conflict/);
  const changed = await factPackets(data.world, data.chronicle.replace('three small islands', 'three enduring islands'));
  assert.throws(() => readLiterary(data.literary, changed), /source conflict/);
  assert.throws(() => readLiterary(data.literary, data.packets.map(packet => ({ ...packet, complete: false }))), /source conflict/);
  assert.throws(() => appendEntry(data.literary, { ...data.accepted[0], prose: 'A revised but unapproved passage.' }, data.packets), /cannot be replaced/);
  assert.equal(appendEntry(data.literary, data.accepted[0], data.packets), data.literary);
});

test('missing credentials and failed API requests leave technical files untouched and advancement usable', async t => {
  const directory = fixture(t);
  const before = technicalBytes(directory);
  const noKey = await prepareNarration(directory, { ...config, apiKey: undefined }, 'fixture/1', nextMorning);
  assert.equal(noKey.reservation, null);
  assert.match(noKey.warnings[0], /missing/);
  const reserved = await prepareNarration(directory, config, 'fixture/1', nextMorning);
  const result = await generateReserved(directory, reserved.reservation!, 'fixture/1', config, async () => { throw new Error('secret body must not be logged'); });
  assert.equal(result.draft, false);
  assert.ok(!result.warning.includes('secret body'));
  assert.deepEqual(technicalBytes(directory), before);
  assert.equal(readFileSync(join(directory, LITERARY_PATH), 'utf8'), LITERARY_HEADER);
  assert.ok(!existsSync(join(directory, '.clio-narrate.lock')));
  assert.equal(advanceFiles(directory, { mode: 'automatic' }, nextMorning), 1);
  assert.equal(readWorldFiles(directory).world.turn, 2);
});

test('a reserved attempt consumes the daily allowance even after a crash or API failure', async t => {
  const directory = fixture(t);
  const first = await prepareNarration(directory, config, 'fixture/1', nextMorning);
  const repeated = await prepareNarration(directory, config, 'fixture/2', new Date('2026-12-18T16:00:00Z'));
  assert.ok(first.reservation);
  assert.equal(repeated.reservation, null);
  await assert.rejects(generateReserved(directory, first.reservation!, 'fixture/2', config), /belongs to this run/);
  await generateReserved(directory, first.reservation!, 'fixture/1', config, async () => { throw new Error('quota'); });
  const later = await prepareNarration(directory, config, 'fixture/3', new Date('2026-12-19T15:00:00Z'));
  assert.ok(later.reservation);
  const attempts = (await readNarrationFiles(directory)).state.attempts;
  assert.deepEqual(attempts[0].packet, attempts[1].packet);
});

test('monthly budget and request-size limits prevent unbounded backlog spending', async t => {
  const directory = fixture(t);
  const capped = await prepareNarration(directory, { ...config, monthlyUsd: 0.001 }, 'fixture/1', nextMorning);
  assert.equal(capped.reservation, null);
  assert.match(capped.warnings[0], /budget/);
  const data = await readNarrationFiles(directory);
  assert.throws(() => requestCostCeiling(data.packets[0], 'x'.repeat(MAX_REQUEST_BYTES), config), /bytes.*limit/);
  assert.throws(() => narratorConfig({ CLIO_NARRATOR_MODEL: 'unpriced-model' }), /price/);
  assert.throws(() => narratorConfig({ CLIO_NARRATOR_MONTHLY_USD: '-1' }), /budget/);
});

test('the real Day 7 record fits the resized request limit without weakening spending or size checks', async t => {
  const ledger = JSON.parse(readFileSync(new URL('../data/narration-state.json', import.meta.url), 'utf8'));
  const attempt = ledger.attempts.find((value: { packet: FactPacket }) => value.packet.day_id === '2026-12-24@America/New_York');
  assert.ok(attempt, 'Retain the actual failed request as regression evidence.');
  const skill = readFileSync(new URL('../skills/clio-chronicler/SKILL.md', import.meta.url), 'utf8');
  const bytes = Buffer.byteLength(JSON.stringify(responseRequest(attempt.packet, skill, config.model)));
  assert.ok(bytes > 24_576); assert.ok(bytes <= MAX_REQUEST_BYTES);
  assert.ok(requestCostCeiling(attempt.packet, skill, config) < 1);
  const data = await readNarrationFiles(fixture(t));
  const packet = data.packets[0];
  const overhead = Buffer.byteLength(JSON.stringify(responseRequest(packet, '', config.model)));
  const exact = 'x'.repeat(MAX_REQUEST_BYTES - overhead);
  assert.ok(requestCostCeiling(packet, exact, config) < 1);
  assert.throws(() => requestCostCeiling(packet, exact + 'x', config), /bytes.*limit/);
  assert.throws(() => requestCostCeiling(packet, '', { ...config, outputUsdPerMillion: 100 }), /\$1 ceiling/);
  assert.throws(() => requestCostCeiling({ ...packet, events: Array.from({ length: 33 }, () => packet.events[0]) }, '', config), /33 events.*32 events/);
});

test('quiet backlog is limited to five accepted dates per run and never consumes requests', async t => {
  const directory = fixture(t);
  advanceFiles(directory, { mode: 'chronicle' }, new Date('2027-01-01T15:00:00Z'));
  const prepared = await prepareNarration(directory, narratorConfig({}), 'fixture/1', new Date('2027-01-01T15:00:00Z'));
  assert.equal(prepared.quietCount, 5);
  assert.equal((await readNarrationFiles(directory)).state.attempts.length, 0);
});

test('Responses integration uses strict structured output and only the skill and bounded facts', async t => {
  const data = await readNarrationFiles(fixture(t));
  let calls = 0;
  const client: typeof fetch = async (url, options) => {
    calls++;
    assert.equal(url, 'https://api.openai.com/v1/responses');
    assert.equal(options!.redirect, 'error');
    const body = JSON.parse(options!.body as string);
    assert.equal(body.instructions, data.skill);
    assert.equal(body.model, VERIFIED_MODEL);
    assert.equal(body.store, false);
    assert.equal(body.service_tier, 'default');
    assert.equal(body.max_output_tokens, MAX_OUTPUT_TOKENS);
    assert.equal(body.reasoning.effort, 'max');
    assert.equal(body.text.format.type, 'json_schema');
    assert.equal(body.text.format.strict, true);
    assert.ok(!('tools' in body));
    assert.ok(!JSON.stringify(body).includes(config.apiKey!));
    return new Response(JSON.stringify({ status: 'completed', output: [{ type: 'message', content: [{ type: 'output_text', text: JSON.stringify(prose(data.packets[0])) }] }] }));
  };
  assert.deepEqual(await requestNarration(data.packets[0], data.skill, config, client), prose(data.packets[0]));
  assert.equal(calls, 1);
});

test('Responses refusal, incomplete, quota, malformed JSON and wrong citations never become prose', async t => {
  const data = await readNarrationFiles(fixture(t));
  const responses = [
    new Response('quota', { status: 429 }), new Response('not JSON'),
    new Response(JSON.stringify({ status: 'incomplete', output: [] })),
    new Response(JSON.stringify({ status: 'completed', output: [{ type: 'message', content: [{ type: 'refusal', refusal: 'No' }] }] })),
    new Response(JSON.stringify({ status: 'completed', output: [{ type: 'message', content: [{ type: 'output_text', text: JSON.stringify({ ...prose(data.packets[0]), cited_event_ids: ['fake'] }) }] }] })),
  ];
  for (const response of responses) await assert.rejects(requestNarration(data.packets[0], data.skill, config, async () => response));
  await assert.rejects(requestNarration(data.packets[0], data.skill, { ...config, apiKey: undefined }, async () => { assert.fail('Must not call API'); }));
});

test('flagship pricing cannot reuse stale mini-model rates or exceed the monthly hard cap', () => {
  const current = narratorConfig({ CLIO_NARRATOR_INPUT_USD_PER_MILLION: '0.75', CLIO_NARRATOR_OUTPUT_USD_PER_MILLION: '4.5', CLIO_NARRATOR_MONTHLY_USD: '1000' });
  assert.equal(current.model, 'gpt-6.3-astra');
  assert.equal(current.inputUsdPerMillion, 8);
  assert.equal(current.outputUsdPerMillion, 40);
  assert.equal(current.monthlyUsd, 31);
});

test('only an explicit preview request may send an open Day Zero packet to the API', async t => {
  const data = await readNarrationFiles(fixture(t, false));
  let calls = 0;
  const client: typeof fetch = async (_url, options) => {
    calls++;
    const body = JSON.parse(options!.body as string);
    assert.match(body.input[0].content, /noncanonical preview/);
    assert.match(body.input[0].content, /"complete":false/);
    return new Response(JSON.stringify({ status: 'completed', output: [{ type: 'message', content: [{ type: 'output_text', text: JSON.stringify(prose(data.packets[0])) }] }] }));
  };
  await assert.rejects(requestNarration(data.packets[0], data.skill, config, client), /completed/);
  assert.equal(calls, 0);
  await requestNarration(data.packets[0], data.skill, config, client, 'preview');
  assert.equal(calls, 1);
  assert.throws(() => requestCostCeiling({ ...data.packets[0], day: 1 }, data.skill, config, 'preview'));
});

test('a paid preview preserves technical bytes, shares the daily budget, and cannot replace tonight\'s completed account', async t => {
  const directory = fixture(t, false);
  git(directory, 'init'); commit(directory);
  const before = technicalBytes(directory);
  const today = new Date('2026-12-17T22:00:00Z');
  const options = { canonical: true, previewDayZero: true };
  const prepared = await prepareNarration(directory, config, 'preview/1', today, options);
  assert.ok(prepared.reservation);
  const repeated = await prepareNarration(directory, config, 'preview/2', today, options);
  assert.equal(repeated.reservation, null);
  await assert.rejects(generateReserved(directory, prepared.reservation!, 'preview/1', config, async packet => prose(packet), { canonical: true }), /Commit and push/);
  commit(directory);
  let calls = 0;
  await generateReserved(directory, prepared.reservation!, 'preview/1', config, async (packet, _skill, _config, _fetcher, mode) => {
    calls++;
    assert.equal(packet.complete, false);
    assert.equal(mode, 'preview');
    return prose(packet);
  }, { canonical: true });
  assert.equal(calls, 1);
  const preview = (await readNarrationFiles(directory, { canonical: true })).state.attempts[0];
  assert.ok(preview.preview_source);
  assert.deepEqual(technicalBytes(directory), before);
  assert.equal(readFileSync(join(directory, LITERARY_PATH), 'utf8'), LITERARY_HEADER);
  await assert.rejects(acceptDraft(directory, preview.packet.day_id, preview.draft_hash!, 'Michael', today), /exact saved draft/);
  commit(directory);
  assert.equal(advanceFiles(directory, { mode: 'automatic' }, nextMorning, { canonical: true }), 1);
  commit(directory);
  const after = await readNarrationFiles(directory, { canonical: true });
  assert.equal(after.world.turn, 2);
  assert.equal(after.world.scheduledTurns, 1);
  assert.equal(after.packets[0].complete, true);
  assert.deepEqual(after.state.attempts[0], preview);
  assert.deepEqual(await publicNarrationStatus(directory), { conflict: false, days: [] });
  const nightly = await prepareNarration(directory, config, 'nightly/1', nextMorning, { canonical: true });
  assert.ok(nightly.reservation);
  const attempts = (await readNarrationFiles(directory)).state.attempts;
  assert.equal(attempts.length, 2);
  assert.equal(attempts[1].preview_source, undefined);
  assert.equal(attempts[1].packet.complete, true);
  assert.equal(attempts[1].packet.end_turn, 1);
  assert.equal(attempts[1].budget_date, '2026-12-18');
  await assert.rejects(acceptDraft(directory, preview.packet.day_id, preview.draft_hash!, 'Michael', nextMorning), /exact saved draft/);
});

test('preview evidence must remain the exact original snapshot and preparation stops after Day Zero', async t => {
  const directory = fixture(t, false);
  git(directory, 'init'); commit(directory);
  await assert.rejects(prepareNarration(directory, config, 'preview/1', nextMorning, { previewDayZero: true }), /actual calendar date/);
  await prepareNarration(directory, config, 'preview/1', new Date('2026-12-17T22:00:00Z'), { previewDayZero: true });
  const data = await readNarrationFiles(directory);
  data.state.attempts[0].packet.complete = true;
  writeFileSync(join(directory, STATE_PATH), JSON.stringify(data.state));
  await assert.rejects(readNarrationFiles(directory), /source conflict/);
});

test('API failures expose only a controlled status and retain the preview budget without a public loss notice', async t => {
  const directory = fixture(t, false);
  git(directory, 'init'); commit(directory);
  const before = technicalBytes(directory);
  const prepared = await prepareNarration(directory, config, 'preview/1', new Date('2026-12-17T22:00:00Z'), { previewDayZero: true });
  commit(directory);
  const result = await generateReserved(directory, prepared.reservation!, 'preview/1', config, async (packet, skill, settings, _fetcher, mode) =>
    requestNarration(packet, skill, settings, async () => new Response('sensitive body must not be logged', { status: 403 }), mode), { canonical: true });
  assert.equal(result.draft, false);
  assert.match(result.warning, /HTTP 403/);
  assert.ok(!result.warning.includes('sensitive'));
  assert.deepEqual(technicalBytes(directory), before);
  assert.deepEqual(await publicNarrationStatus(directory), { conflict: false, days: [] });
  assert.equal((await readNarrationFiles(directory)).state.attempts[0].status, 'failed');
});

test('one explicit diagnostic retry preserves a failed preview and cannot become an automatic retry loop', async t => {
  const directory = fixture(t, false);
  git(directory, 'init'); commit(directory);
  const today = new Date('2026-12-17T22:00:00Z');
  const options = { canonical: true, previewDayZero: true };
  const before = technicalBytes(directory);
  const first = await prepareNarration(directory, config, 'preview/1', today, options);
  commit(directory);
  await generateReserved(directory, first.reservation!, 'preview/1', config, async () => { throw new Error('fixture failure'); }, { canonical: true });
  commit(directory);
  const failed = (await readNarrationFiles(directory)).state.attempts[0];
  assert.equal((await prepareNarration(directory, config, 'preview/2', today, options)).reservation, null);
  const second = await prepareNarration(directory, config, 'preview/2', today, { ...options, retryPreviewId: first.reservation! });
  assert.ok(second.reservation);
  commit(directory);
  await generateReserved(directory, second.reservation!, 'preview/2', config, async () => { throw new Error('fixture failure'); }, { canonical: true });
  commit(directory);
  const saved = await readNarrationFiles(directory, { canonical: true });
  assert.deepEqual(saved.state.attempts[0], failed);
  assert.equal(saved.state.attempts[1].retry_of, first.reservation);
  assert.deepEqual(technicalBytes(directory), before);
  await assert.rejects(prepareNarration(directory, config, 'preview/3', today, { ...options, retryPreviewId: second.reservation! }), /one explicit diagnostic retry/);
  await assert.rejects(prepareNarration(directory, config, 'preview/3', today, { ...options, retryPreviewId: first.reservation! }), /one explicit diagnostic retry/);
});

test('rejected prose is retained as bounded evidence, never a draft, and remains immutable', async t => {
  const directory = fixture(t, false);
  git(directory, 'init'); commit(directory);
  const prepared = await prepareNarration(directory, config, 'preview/1', new Date('2026-12-17T22:00:00Z'), { previewDayZero: true });
  commit(directory);
  const data = await readNarrationFiles(directory);
  const candidate = { ...prose(data.packets[0]), prose: 'Winds stirred the First Forest.' };
  const client: typeof fetch = async () => new Response(JSON.stringify({ status: 'completed', output: [
    { type: 'reasoning', summary: [], encrypted_content: 'not-to-be-saved'.repeat(3000) },
    { type: 'message', content: [{ type: 'output_text', text: JSON.stringify(candidate) }] },
  ] }));
  await assert.rejects(requestNarration(data.packets[0], data.skill, config, client, 'preview'), NarratorDraftError);
  const result = await generateReserved(directory, prepared.reservation!, 'preview/1', config, async (packet, skill, settings, _fetcher, mode) => requestNarration(packet, skill, settings, client, mode), { canonical: true });
  assert.equal(result.draft, false);
  assert.match(result.warning, /factual check/);
  commit(directory);
  const saved = await readNarrationFiles(directory, { canonical: true });
  assert.equal(saved.state.attempts[0].status, 'failed');
  assert.equal(saved.state.attempts[0].draft, null);
  assert.deepEqual(saved.state.attempts[0].rejected_draft, candidate);
  assert.ok(!saved.stateText.includes('not-to-be-saved'));
  assert.deepEqual(await publicNarrationStatus(directory), { conflict: false, days: [] });
  saved.state.attempts[0].rejected_draft!.prose = 'Rain stirred the First Forest.';
  writeFileSync(join(directory, STATE_PATH), JSON.stringify(saved.state));
  await assert.rejects(readNarrationFiles(directory, { canonical: true }), /saved draft changed/);
});

test('dry-run and Day Zero HTML preview use fixtures without API calls or canonical writes', async t => {
  const directory = fixture(t, false);
  const before = technicalBytes(directory);
  assert.equal((await dryRun(directory)).packets.length, 0);
  const preview = await dryRun(directory, true);
  assert.equal(preview.paid_api_calls, 0);
  assert.equal(preview.canonical_writes, 0);
  assert.equal(preview.packets[0].complete, false);
  const output = await previewDayZero(directory);
  assert.match(readFileSync(output, 'utf8'), /Noncanonical preview/);
  assert.match(readFileSync(output, 'utf8'), /The Making of a World/);
  assert.deepEqual(technicalBytes(directory), before);
  assert.equal(readFileSync(join(directory, LITERARY_PATH), 'utf8'), LITERARY_HEADER);
});

test('a literary save failure cannot undo a secured simulation turn', async t => {
  const directory = fixture(t);
  advanceFiles(directory, { mode: 'automatic' }, nextMorning);
  advanceFiles(directory, { mode: 'chronicle' }, new Date('2026-12-20T15:00:00Z'));
  const before = technicalBytes(directory);
  const rename = fs.renameSync;
  const failing = t.mock.method(fs, 'renameSync', (from: fs.PathLike, to: fs.PathLike) => {
    if (String(from).endsWith('LITERARY_CHRONICLE.md.tmp')) throw new Error('Injected literary save failure');
    return rename(from, to);
  });
  syncBuiltinESMExports();
  try { await assert.rejects(prepareNarration(directory, narratorConfig({}), 'fixture/1', new Date('2026-12-20T15:00:00Z')), /Injected literary/); }
  finally { failing.mock.restore(); syncBuiltinESMExports(); }
  assert.deepEqual(technicalBytes(directory), before);
  assert.equal(readWorldFiles(directory).world.turn, 2);
  assert.ok(!existsSync(join(directory, '.clio-narrate.lock')));
});

test('Git requires a committed reservation and preserves accepted prose against edits', async t => {
  const directory = fixture(t);
  git(directory, 'init'); commit(directory);
  const prepared = await prepareNarration(directory, config, 'fixture/1', nextMorning, { canonical: true });
  await assert.rejects(generateReserved(directory, prepared.reservation!, 'fixture/1', config, async packet => prose(packet), { canonical: true }), /Commit and push/);
  commit(directory);
  await generateReserved(directory, prepared.reservation!, 'fixture/1', config, async packet => prose(packet), { canonical: true });
  const attempt = (await readNarrationFiles(directory, { canonical: true })).state.attempts[0];
  await assert.rejects(acceptDraft(directory, attempt.packet.day_id, attempt.draft_hash!, 'Michael', nextMorning, { canonical: true }), /Commit the saved draft/);
  commit(directory);
  await acceptDraft(directory, attempt.packet.day_id, attempt.draft_hash!, 'Michael', nextMorning, { canonical: true });
  commit(directory);
  const path = join(directory, LITERARY_PATH);
  writeFileSync(path, readFileSync(path, 'utf8').replace('remained unchanged', 'kept their bounds'));
  await assert.rejects(readNarrationFiles(directory, { canonical: true }), /checksum conflict|Accepted literary history changed/);
});

test('committed spending reservations cannot disappear from the ledger', async t => {
  const directory = fixture(t);
  git(directory, 'init'); commit(directory);
  await prepareNarration(directory, config, 'fixture/1', nextMorning, { canonical: true });
  commit(directory);
  writeFileSync(join(directory, STATE_PATH), '{"version":1,"attempts":[]}\n');
  commit(directory);
  await assert.rejects(readNarrationFiles(directory, { canonical: true }), /spending reservation/);
});

test('quiet formulations distinguish no turns from elapsed turns without inventing activity', () => {
  const packet = { complete: true, day_id: 'quiet', events: [], start_turn: 0, end_turn: 0, forest_after: 0 } as unknown as FactPacket;
  assert.match(quietNarration(packet).prose, /without recorded life/);
  assert.match(quietNarration({ ...packet, start_turn: 1, end_turn: 2, forest_after: 1 }).prose, /Turns passed/);
  assert.throws(() => quietNarration({ ...packet, complete: false }), /completed/);
});

test('five recent rows retain the open day even when it has no literary entry', async t => {
  const directory = fixture(t);
  advanceFiles(directory, { mode: 'chronicle' }, new Date('2026-12-25T15:00:00Z'));
  const data = await readNarrationFiles(directory);
  const rows = pairedDays(data.world, data.chronicle, []);
  assert.equal(rows.length, 5);
  assert.equal(rows[0].day_id, '2026-12-25@America/New_York');
  assert.equal(rows[0].complete, false);
  assert.equal(rows[0].literary, undefined);
});

test('failed narration renders the requested lost notice beside the unchanged technical record', async t => {
  const directory = fixture(t);
  const before = technicalBytes(directory);
  const prepared = await prepareNarration(directory, config, 'fixture/1', nextMorning);
  await generateReserved(directory, prepared.reservation!, 'fixture/1', config, async () => { throw new Error('API unavailable'); });
  const data = await readNarrationFiles(directory);
  const status = await publicNarrationStatus(directory);
  assert.deepEqual(status, { conflict: false, days: [{ day_id: data.packets[0].day_id, status: 'lost' }] });
  const html = renderChroniclePairs(data.world, data.chronicle, data.accepted, undefined, status.days);
  assert.match(html, /The Chronicle for this day was lost\./);
  assert.match(html, /The technical record remains intact\./);
  assert.match(html, /Turns: 0 → 1 \(1 manual, 0 automatic\)\./);
  assert.match(html, /Event: creator intervention; turn 1; cell \(3, 3\)/);
  assert.deepEqual(technicalBytes(directory), before);
  assert.equal(readFileSync(join(directory, LITERARY_PATH), 'utf8'), LITERARY_HEADER);
});

test('a missing key records a zero-cost fallback without consuming the daily paid allowance', async t => {
  const directory = fixture(t);
  const before = technicalBytes(directory);
  const unavailable = { ...config, apiKey: undefined };
  await prepareNarration(directory, unavailable, 'fixture/1', nextMorning);
  const stateBytes = readFileSync(join(directory, STATE_PATH), 'utf8');
  await prepareNarration(directory, unavailable, 'fixture/2', nextMorning);
  assert.equal(readFileSync(join(directory, STATE_PATH), 'utf8'), stateBytes);
  assert.equal((await publicNarrationStatus(directory)).days[0].status, 'lost');
  const ready = await prepareNarration(directory, config, 'fixture/3', nextMorning);
  assert.ok(ready.reservation);
  const data = await readNarrationFiles(directory);
  assert.deepEqual(data.state.attempts.map(attempt => attempt.cost_ceiling_usd > 0), [false, true]);
  assert.deepEqual(technicalBytes(directory), before);
});

test('a later draft or accepted passage supersedes the loss notice without exposing the draft', async t => {
  const directory = fixture(t);
  await prepareNarration(directory, { ...config, apiKey: undefined }, 'fixture/1', nextMorning);
  const prepared = await prepareNarration(directory, config, 'fixture/2', nextMorning);
  await generateReserved(directory, prepared.reservation!, 'fixture/2', config, async packet => prose(packet));
  let data = await readNarrationFiles(directory);
  const attempt = data.state.attempts.find(value => value.id === prepared.reservation)!;
  let status = await publicNarrationStatus(directory);
  assert.deepEqual(status.days, [{ day_id: attempt.packet.day_id, status: 'publishing' }]);
  assert.ok(!JSON.stringify(status).includes(attempt.draft!.prose));
  assert.ok(!JSON.stringify(status).includes('skill_hash'));
  assert.ok(!JSON.stringify(status).includes('cost_ceiling_usd'));
  let html = renderChroniclePairs(data.world, data.chronicle, data.accepted, undefined, status.days);
  assert.match(html, /Publication pending/);
  assert.ok(!html.includes('The Chronicle for this day was lost.'));
  assert.ok(!html.includes(attempt.draft!.prose));
  await acceptDraft(directory, attempt.packet.day_id, attempt.draft_hash!, 'Michael', nextMorning);
  data = await readNarrationFiles(directory);
  status = await publicNarrationStatus(directory);
  assert.deepEqual(status.days, []);
  html = renderChroniclePairs(data.world, data.chronicle, data.accepted, undefined, [{ day_id: attempt.packet.day_id, status: 'lost' }]);
  assert.ok(html.includes(attempt.draft!.prose));
  assert.ok(!html.includes('The Chronicle for this day was lost.'));
});

test('unfinished reservations use the fallback while open and unrelated days stay pending', async t => {
  const directory = fixture(t);
  await prepareNarration(directory, config, 'fixture/1', nextMorning);
  const data = await readNarrationFiles(directory);
  const status = await publicNarrationStatus(directory);
  assert.equal(status.days[0].status, 'lost');
  const openOnly = renderChroniclePairs(data.world, data.chronicle, [], undefined,
    [{ day_id: data.packets[1].day_id, status: 'lost' }, { day_id: 'unknown', status: 'lost' }]);
  assert.ok(!openOnly.includes('The Chronicle for this day was lost.'));
  assert.match(openOnly, /This day is still in progress/);
});

test('preparation errors can record a fallback without credentials or any world writes', async t => {
  const directory = fixture(t);
  const before = technicalBytes(directory);
  assert.equal(await recordNarrationFailure(directory, 'fixture/1', nextMorning), true);
  assert.equal((await publicNarrationStatus(directory)).days[0].status, 'lost');
  assert.equal((await readNarrationFiles(directory)).state.attempts[0].cost_ceiling_usd, 0);
  assert.deepEqual(technicalBytes(directory), before);
  const openDirectory = fixture(t, false);
  assert.equal(await recordNarrationFailure(openDirectory, 'fixture/1', nextMorning), false);
});

test('budget exhaustion displays the fallback and a zero-cost record cannot authorize a request', async t => {
  const directory = fixture(t);
  await prepareNarration(directory, { ...config, monthlyUsd: 0.001 }, 'fixture/1', nextMorning);
  assert.equal((await publicNarrationStatus(directory)).days[0].status, 'lost');
  const data = await readNarrationFiles(directory);
  data.state.attempts[0].status = 'reserved';
  writeFileSync(join(directory, STATE_PATH), JSON.stringify(data.state));
  await assert.rejects(readNarrationFiles(directory), /Invalid narration reservation/);
});

test('malformed literary status data reports a conflict without breaking the technical page', async t => {
  const directory = fixture(t);
  const before = technicalBytes(directory);
  writeFileSync(join(directory, STATE_PATH), 'not valid JSON');
  assert.deepEqual(await publicNarrationStatus(directory), { conflict: true, days: [] });
  const data = readWorldFiles(directory);
  assert.match(renderChroniclePairs(data.world, data.chronicle, []), /Technical Chronicle/);
  assert.deepEqual(technicalBytes(directory), before);
});
