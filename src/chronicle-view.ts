/*
 * Plain language:
 * Put each day's factual record beside its accepted literary history. Failed
 * narration shows a lost-chronicle notice; the technical record stays visible.
 * Manually authored days wait for their author, including while the day is open.
 *
 * Technical role:
 * Join by stable day ID and produce escaped, read-only HTML for the browser and
 * an isolated preview. No Markdown HTML is interpreted and no API is imported.
 */
import { readChronicle } from './technical-chronicle.ts';
import { dayId } from './literary-chronicle.ts';
import type { LiteraryEntry, Narration, NarrationDayStatus } from './literary-chronicle.ts';
import type { World } from './world.ts';

/** Escape special characters so supplied text is displayed instead of run as HTML. */
export function escapeHtml(text: string): string {
  return text.replace(/[&<>"']/g, character => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[character]!);
}

/**
 * Match recent technical days with their accepted prose by date, newest first.
 * Keep open days visible; they do not receive accepted prose until they close.
 */
export function pairedDays(world: World, technical: string, literary: LiteraryEntry[], limit = 5) {
  const byId = new Map(literary.map(entry => [entry.day_id, entry]));
  return readChronicle(world, technical).days.slice(-limit).reverse().map(day => ({
    day_id: dayId(world, day.day), heading: day.text.split('\n')[0],
    technical: day.text.split('\n').slice(1).join('\n').trim(),
    complete: /^Status: Complete\.$/m.test(day.text),
    literary: /^Status: Complete\.$/m.test(day.text) ? byId.get(dayId(world, day.day)) : undefined,
  }));
}

/**
 * Build the paired Chronicle HTML, using published prose or the appropriate
 * pending/lost notice. An explicitly supplied preview is labeled as a preview.
 */
export function renderChroniclePairs(world: World, technical: string, literary: LiteraryEntry[], preview?: Narration, statuses: NarrationDayStatus[] = []): string {
  const byId = new Map(statuses.map(status => [status.day_id, status.status]));
  return pairedDays(world, technical, literary).map(day => {
    const sample = preview?.day_id === day.day_id ? preview : undefined;
    const passage = day.literary ?? sample;
    const savedStatus = byId.get(day.day_id);
    const status = day.complete || savedStatus === 'manual' ? savedStatus : undefined;
    const narrative = passage
      ? `${sample ? '<p class="preview-label">Noncanonical preview — awaiting day closure and review</p>' : ''}<h4>${escapeHtml(passage.title)}</h4><p class="literary-prose">${escapeHtml(passage.prose)}</p>`
      : status === 'lost' ? '<p class="pending">The Chronicle for this day was lost.</p><p>The technical record remains intact.</p>'
      : status === 'publishing' ? '<p class="pending">Publication pending</p><p>The Chronicler’s account is saved. Publication will retry automatically.</p>'
      : status === 'manual' ? '<p class="pending">Awaiting the author</p><p>This day’s literary account is being written by hand.</p>'
      : `<p class="pending">Awaiting the Chronicler</p><p>${day.complete ? 'This completed day is awaiting automatic narration.' : 'This day is still in progress. Its literary account will publish automatically after the day closes.'}</p>`;
    return `<article class="chronicle-day" data-day-id="${escapeHtml(day.day_id)}"><h3>${escapeHtml(day.heading)}</h3><div class="chronicle-pair"><section class="technical-chronicle" aria-label="Technical Chronicle"><h4>Technical Chronicle</h4><p class="entry-body">${escapeHtml(day.technical)}</p></section><section class="literary-chronicle" aria-label="Literary Chronicle"><h4>Literary Chronicle</h4>${narrative}</section></div></article>`;
  }).join('\n');
}
