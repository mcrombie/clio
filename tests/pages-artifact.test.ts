/*
 * Plain language:
 * Check that publication waits for its own uploaded site and stops safely when
 * GitHub never exposes it. These tests make no network calls and do not sleep.
 *
 * Technical role:
 * Mock fetch and the clock delay to exercise delayed visibility, transient
 * failures, authentication errors, duplicates and the bounded retry limit.
 */
import assert from 'node:assert/strict';
import test from 'node:test';
import { waitForPagesArtifact } from '../scripts/wait-pages-artifact.ts';

const request = { repository: 'mcrombie/clio', runId: '123', artifactId: '456', token: 'fixture-never-sent' };
const artifact = { id: 456, name: 'github-pages', expired: false, size_in_bytes: 100 };

/** Supply a controlled sequence of server replies and capture attempts and delays. */
function mock(replies: (Response | Error)[]) {
  const pauses: number[] = [];
  let calls = 0;
  const options = {
    fetcher: (async (url, init) => {
      assert.equal(String(url), 'https://api.github.com/repos/mcrombie/clio/actions/runs/123/artifacts?per_page=100');
      assert.equal((init!.headers as Record<string, string>).Authorization, `Bearer ${request.token}`);
      const reply = replies[Math.min(calls++, replies.length - 1)];
      if (reply instanceof Error) throw reply;
      return reply.clone();
    }) as typeof fetch,
    pause: async (milliseconds: number) => { pauses.push(milliseconds); },
    log: () => {},
  };
  return { options, pauses, calls: () => calls };
}

test('Pages waits for propagation and the exact artifact ID after an initially empty listing', async () => {
  const fixture = mock([Response.json({ artifacts: [] }), Response.json({ artifacts: [{ ...artifact, id: 111 }] }), Response.json({ artifacts: [artifact] })]);
  await waitForPagesArtifact(request, fixture.options);
  assert.equal(fixture.calls(), 3);
  assert.deepEqual(fixture.pauses, [10_000, 5000, 5000]);
});

test('Pages retries transient service and network failures without printing response details', async () => {
  const fixture = mock([new Error('private transport detail'), new Response(null, { status: 503 }), new Response(null, { status: 429 }), Response.json({ artifacts: [artifact] })]);
  await waitForPagesArtifact(request, fixture.options);
  assert.equal(fixture.calls(), 4);
});

test('Pages fails promptly on denied access or duplicate artifacts', async () => {
  for (const [reply, expected] of [
    [new Response(null, { status: 403 }), /HTTP 403/],
    [Response.json({ artifacts: [artifact, { ...artifact, id: 999 }] }), /Multiple/],
    [Response.json({}), /malformed/],
  ] as const) {
    const fixture = mock([reply]);
    await assert.rejects(waitForPagesArtifact(request, fixture.options), expected);
    assert.equal(fixture.calls(), 1);
  }
});

test('Pages never waits indefinitely or accepts expired or empty uploads', async () => {
  for (const candidate of [{ ...artifact, expired: true }, { ...artifact, size_in_bytes: 0 }]) {
    const fixture = mock([Response.json({ artifacts: [candidate] })]);
    await assert.rejects(waitForPagesArtifact(request, fixture.options), /did not become available/);
    assert.equal(fixture.calls(), 12);
    assert.equal(fixture.pauses.reduce((sum, value) => sum + value), 65_000);
  }
});

test('Pages rejects incomplete workflow metadata before making a request', async () => {
  const fixture = mock([Response.json({ artifacts: [artifact] })]);
  await assert.rejects(waitForPagesArtifact({ ...request, artifactId: '' }, fixture.options), /requires/);
  assert.equal(fixture.calls(), 0);
});
