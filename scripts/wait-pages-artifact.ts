/*
 * Plain language:
 * Give GitHub time to expose a newly uploaded website before Pages tries to
 * deploy it. A missing upload stops publication without touching world history.
 *
 * Technical role:
 * After a short propagation window, poll the current run's REST artifact list
 * for the exact upload ID and name. Retry missing metadata and transient HTTP
 * failures within a fixed deadline. Never print tokens or response bodies.
 */
import { setTimeout as delay } from 'node:timers/promises';
import { pathToFileURL } from 'node:url';
import { resolve } from 'node:path';

interface ArtifactRequest { repository: string; runId: string; artifactId: string; token: string }
interface WaitOptions {
  fetcher?: typeof fetch;
  pause?: (milliseconds: number, signal: AbortSignal) => Promise<void>;
  log?: (message: string) => void;
}

/** Wait for this upload's metadata; never accept an old or ambiguous artifact. */
export async function waitForPagesArtifact(request: ArtifactRequest, options: WaitOptions = {}): Promise<void> {
  if (!/^[\w.-]+\/[\w.-]+$/.test(request.repository) ||
      !/^[1-9]\d*$/.test(request.runId) || !/^[1-9]\d*$/.test(request.artifactId) || !request.token) {
    throw new Error('Pages artifact wait requires the repository, run ID, exact uploaded artifact ID and token.');
  }
  const fetcher = options.fetcher ?? fetch;
  const pause = options.pause ?? ((milliseconds, signal) => delay(milliseconds, undefined, { signal }));
  const log = options.log ?? console.log;
  const deadline = AbortSignal.timeout(70_000);
  const url = `https://api.github.com/repos/${request.repository}/actions/runs/${request.runId}/artifacts?per_page=100`;
  log('Allowing the uploaded Pages artifact to propagate before deployment.');
  await pause(10_000, deadline);
  for (let attempt = 1; attempt <= 12; attempt++) {
    let response: Response | undefined;
    try {
      response = await fetcher(url, { headers: { Authorization: `Bearer ${request.token}`, Accept: 'application/vnd.github+json' },
        signal: AbortSignal.any([deadline, AbortSignal.timeout(5000)]) });
    } catch {
      if (deadline.aborted) throw new Error('Timed out waiting for the uploaded Pages artifact; retry publication without adding turns.');
    }
    if (response?.ok) {
      const data = await response.json() as { artifacts?: { id: number; name: string; expired: boolean; size_in_bytes: number }[] };
      if (!Array.isArray(data.artifacts)) throw new Error('GitHub returned malformed Pages artifact metadata.');
      const matches = data.artifacts.filter(artifact => artifact.name === 'github-pages');
      if (matches.length > 1) throw new Error('Multiple Pages artifacts were found; refusing an ambiguous deployment.');
      const artifact = matches[0];
      if (artifact && String(artifact.id) === request.artifactId && !artifact.expired && artifact.size_in_bytes > 0) {
        log(`Pages artifact ${request.artifactId} is available for this workflow run.`);
        return;
      }
    } else if (response && response.status !== 429 && response.status < 500) {
      throw new Error(`Pages artifact lookup failed with HTTP ${response.status}; check Actions read permissions.`);
    }
    if (attempt < 12) {
      log(`Pages artifact metadata is not ready (check ${attempt}/12); retrying shortly.`);
      await pause(5000, deadline);
    }
  }
  throw new Error('Uploaded Pages artifact did not become available; retry publication without adding turns.');
}

if (process.argv[1] && import.meta.url === pathToFileURL(resolve(process.argv[1])).href) {
  try {
    await waitForPagesArtifact({ repository: process.env.GITHUB_REPOSITORY ?? '', runId: process.env.GITHUB_RUN_ID ?? '',
      artifactId: process.env.PAGES_ARTIFACT_ID ?? '', token: process.env.GITHUB_TOKEN ?? '' });
  } catch (error) {
    console.error(error instanceof Error ? error.message : 'Pages artifact availability check failed.');
    process.exitCode = 1;
  }
}
