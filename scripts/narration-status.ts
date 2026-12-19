/*
 * Plain language:
 * Tell the public page which days await the author, were lost or await publication, without
 * exposing unaccepted drafts or making a failed narrator block the world view.
 *
 * Technical role:
 * Project validated, saved narration records into minimal build-time statuses.
 * The Vite virtual module includes only day IDs and status labels, never the
 * server ledger, draft prose, credentials, API responses or generation code.
 */
import { readNarrationFiles } from './narration-store.ts';
import type { NarrationDayStatus } from '../src/literary-chronicle.ts';

/**
 * Return only the day/status labels needed by the website, keeping drafts out of
 * the public snapshot. Report a conflict when the saved narration cannot be validated.
 */
export async function publicNarrationStatus(directory: string): Promise<{ conflict: boolean; days: NarrationDayStatus[] }> {
  try {
    const data = await readNarrationFiles(directory);
    const days: NarrationDayStatus[] = [];
    for (const packet of data.packets) {
      if (data.accepted.some(entry => entry.day_id === packet.day_id)) continue;
      if (data.manualDays.has(packet.day_id)) {
        days.push({ day_id: packet.day_id, status: 'manual' });
        continue;
      }
      if (!packet.complete) continue;
      const attempts = data.state.attempts.filter(attempt => !attempt.preview_source && attempt.packet.day_id === packet.day_id);
      if (attempts.some(attempt => attempt.draft !== null)) days.push({ day_id: packet.day_id, status: 'publishing' });
      // A committed reservation without a saved outcome also covers interrupted
      // requests or a failed draft commit. It cannot claim a published passage.
      else if (attempts.length) days.push({ day_id: packet.day_id, status: 'lost' });
    }
    return { conflict: false, days };
  } catch {
    return { conflict: true, days: [] };
  }
}
