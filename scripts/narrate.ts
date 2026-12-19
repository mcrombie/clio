/*
 * Plain language:
 * Preview the Chronicler without spending money, or let an approved Actions run
 * reserve, generate and publish completed-day prose. A separate command records
 * the creator's authored text; open-day previews remain noncanonical.
 *
 * Technical role:
 * Expose dry-run, isolated HTML preview, validation, reservation, generation and
 * automatic publication and authored-entry commands. Writes stay in literary artifacts;
 * paid generation requires an Actions run identity and a committed reservation.
 */
import { appendFileSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { readWorldFiles } from './advance.ts';
import { acceptDraft, generateReserved, prepareNarration, publishAutomatic, publishManual, readNarrationFiles, recordNarrationFailure } from './narration-store.ts';
import { narratorConfig } from './openai-narrator.ts';
import { factPackets, validateNarration } from '../src/literary-chronicle.ts';
import type { Narration } from '../src/literary-chronicle.ts';
import { escapeHtml, renderChroniclePairs } from '../src/chronicle-view.ts';

const directory = dirname(dirname(fileURLToPath(import.meta.url)));

/** Collect verified facts for inspection, optionally including open days, without saving or spending. */
export async function dryRun(root: string, includeOpen = false) {
  const { world, chronicle } = readWorldFiles(root);
  return { paid_api_calls: 0, canonical_writes: 0,
    packets: (await factPackets(world, chronicle)).filter(packet => packet.complete || includeOpen) };
}

/**
 * Write an isolated HTML preview pairing Day Zero's technical history with the
 * authored prose source. Only the preview file is written; no narration is purchased.
 */
export async function previewDayZero(root: string): Promise<string> {
  const output = join(root, '.clio-preview/day-zero.html');
  const { world, chronicle } = readWorldFiles(root);
  const packets = await factPackets(world, chronicle);
  const packet = packets[0];
  if (packet.start_turn !== 0 || packet.end_turn !== 1 || packet.events.length !== 1 || packet.events[0].kind !== 'planting') {
    throw new Error('This preview only demonstrates the verified Day Zero / Turn 1 record. Use a saved fixture if canonical Day Zero has changed.');
  }
  const sample = JSON.parse(readFileSync(join(directory, 'examples/day-zero-prose.json'), 'utf8')) as { title: string; prose: string };
  const narration: Narration = { day_id: packet.day_id, ...sample, cited_event_ids: packet.events.map(event => event.id) };
  validateNarration(narration, packet);
  const occupied = new Set(world.forest.map(at => at.join(',')));
  const cells = world.grid.flatMap((row, r) => row.map((cell, c) => `<span class="${cell ? 'land' : 'water'}${occupied.has(`${r},${c}`) ? ' forest' : ''}"></span>`)).join('');
  const html = `<!doctype html><html lang="en"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>Clio — Chronicler preview</title><style>${readFileSync(join(directory, 'style.css'), 'utf8')}</style><body><main><p class="preview-label">Isolated preview · no API call · no canonical publication</p><h1>Clio</h1><p>Turn ${world.turn} · ${world.forest.length} forest tile</p><div id="world-grid" style="grid-template-columns:repeat(${world.grid[0].length},1fr)">${cells}</div>${renderChroniclePairs(world, chronicle, [], narration)}<p>Source fingerprint: ${escapeHtml(packet.source_hash)}</p></main></body></html>`;
  mkdirSync(dirname(output), { recursive: true });
  writeFileSync(output, html);
  return output;
}

/** Dispatch the requested narration command, checking the Actions identity before paid work. */
async function main(): Promise<void> {
  const args = process.argv.slice(2);
  if (args[0] === '--dry-run' && args.slice(1).every(arg => arg === '--include-open')) {
    console.log(JSON.stringify(await dryRun(directory, args.includes('--include-open')), null, 2));
  } else if (args.length === 1 && args[0] === '--preview') {
    const output = await previewDayZero(directory);
    console.log(`Noncanonical fixture preview: ${output}. Zero API calls; world and Chronicle unchanged.`);
  } else if (args.length === 1 && args[0] === '--check') {
    const data = await readNarrationFiles(directory, { canonical: true });
    console.log(`Literary records valid: ${data.accepted.length} accepted passages; ${data.state.attempts.filter(attempt => !attempt.preview_source && attempt.status === 'draft').length} drafts awaiting publication; ${data.state.attempts.filter(attempt => attempt.preview_source && attempt.status === 'draft').length} noncanonical previews.`);
  } else if (args.length === 1 && args[0] === '--record-failure') {
    if (process.env.GITHUB_ACTIONS !== 'true' || !process.env.GITHUB_RUN_ID || !process.env.GITHUB_RUN_ATTEMPT) throw new Error('Failure recording is Actions-only.');
    const recorded = await recordNarrationFailure(directory, `${process.env.GITHUB_RUN_ID}/${process.env.GITHUB_RUN_ATTEMPT}`, new Date(), { canonical: true });
    console.log(recorded ? 'The lost-chronicle fallback is recorded. No technical file changed and no API request was made.' : 'No completed missing day needs a failure marker.');
  } else if ((args.length === 1 && ['--prepare', '--prepare-preview'].includes(args[0])) ||
      (args.length === 3 && args[0] === '--prepare-preview' && args[1] === '--retry-of' && /^[a-f0-9-]{36}$/.test(args[2]))) {
    if (process.env.GITHUB_ACTIONS !== 'true' || !process.env.GITHUB_RUN_ID || !process.env.GITHUB_RUN_ATTEMPT) throw new Error('Preparation writes are Actions-only. Use --dry-run locally.');
    const scope = `${process.env.GITHUB_RUN_ID}/${process.env.GITHUB_RUN_ATTEMPT}`;
    const result = await prepareNarration(directory, narratorConfig(process.env), scope, new Date(), { canonical: true, previewDayZero: args[0] === '--prepare-preview', retryPreviewId: args[2] });
    for (const warning of result.warnings) console.warn(`Chronicler: ${warning}`);
    if (process.env.GITHUB_OUTPUT) appendFileSync(process.env.GITHUB_OUTPUT, `reservation=${result.reservation ?? ''}\n`);
    console.log(`Accepted ${result.quietCount} deterministic quiet-day passages. ${result.reservation ? 'One paid draft request reserved; commit it before generation.' : 'No API request reserved.'}`);
  } else if (args.length === 2 && args[0] === '--generate') {
    if (process.env.GITHUB_ACTIONS !== 'true' || !process.env.GITHUB_RUN_ID || !process.env.GITHUB_RUN_ATTEMPT) throw new Error('Paid generation is Actions-only; local dry-runs never call the API.');
    const result = await generateReserved(directory, args[1], `${process.env.GITHUB_RUN_ID}/${process.env.GITHUB_RUN_ATTEMPT}`, narratorConfig(process.env), undefined, { canonical: true });
    console.warn(`Chronicler: ${result.warning}`);
    if (!result.draft) process.exitCode = 1;
  } else if (args.length === 1 && args[0] === '--publish') {
    const count = await publishAutomatic(directory, new Date(), { canonical: true });
    console.log(`Published ${count} validated completed-day passages. Zero API calls; technical history unchanged.`);
  } else if (args.length === 6 && args[0] === '--publish-manual' && args[2] === '--file' && args[4] === '--author') {
    const published = await publishManual(directory, args[1], args[3], args[5], new Date(), { canonical: true });
    console.log(published ? 'Authored passage published locally with source and author attribution. Commit the literary file; no API request or technical change occurred.' : 'This authored passage is already published; nothing changed.');
  } else if (args.length === 6 && args[0] === '--accept' && args[2] === '--sha256' && args[4] === '--reviewer') {
    const accepted = await acceptDraft(directory, args[1], args[3], args[5], new Date(), { canonical: true });
    console.log(accepted ? 'Exact reviewed draft accepted locally. Review and commit the literary files; no world files changed.' : 'This exact passage was already accepted; nothing changed.');
  } else throw new Error('Usage: --dry-run [--include-open] | --preview | --check | --prepare | --prepare-preview [--retry-of <failed-preview-id>] | --record-failure | --generate <reservation> | --publish | --publish-manual <day-id> --file <path> --author <name> | --accept <day-id> --sha256 <draft-hash> --reviewer <name>');
}

if (process.argv[1] && import.meta.url === pathToFileURL(resolve(process.argv[1])).href) {
  try { await main(); }
  catch (error) {
    console.error('Chronicler could not complete this command. Narration remains pending; the technical world was not changed.');
    // Report controlled validation categories, never arbitrary API/parse bodies.
    const message = error instanceof Error ? error.message : '';
    if (/source conflict|checksum|history changed|saved draft changed/i.test(message)) console.error('Source/history conflict: preserve the saved passage and inspect its source, skill and draft fingerprints. No automatic repair was attempted.');
    else if (/Commit|committed/i.test(message)) console.error('The required source, budget reservation or saved draft must be secured in Git first.');
    else if (/Usage:/.test(message)) console.error(message);
    else console.error('Inspect the saved narrative files, exact review hash, enabled flag, model prices, budget and Actions run identity.');
    process.exitCode = 1;
  }
}
