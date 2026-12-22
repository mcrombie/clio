/*
 * Plain language:
 * Check that islands are counted correctly and that time can advance while the
 * geography stays still. These checks read, but never rewrite, the saved world.
 *
 * Technical role:
 * Node's built-in test runner exercises DFS connectivity and boundaries, JSON
 * validation, pure turn advancement and daily catch-up calculations. Small grid
 * fixtures and fixed timestamps make expectations explicit and repeatable.
 */
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import test from 'node:test';
import { advanceWorld, pendingScheduledTurns } from '../src/simulation.ts';
import { validateWorld } from '../src/world.ts';
import type { Cell, World } from '../src/world.ts';
import { countIslands } from '../src/worldcraft.ts';

const saved: unknown = JSON.parse(readFileSync(new URL('../data/world.json', import.meta.url), 'utf8'));
validateWorld(saved);
const founding = saved.tectonics?.origin ?? saved;
const initial: World = { ...founding, turn: 0, scheduledTurns: 0, lastAdvancedAt: null,
  forest: [], rng: { seed: saved.rng.seed, state: saved.rng.seed }, automationStartedAt: null };

const cases: [string, Cell[][], number][] = [
  ['three separate islands', [[1, 0, 1], [1, 0, 0], [0, 0, 1]], 3],
  ['only water', [[0, 0], [0, 0]], 0],
  ['one connected island with cycles', [[1, 1], [1, 1]], 1],
  ['diagonal land stays separate', [[1, 0], [0, 1]], 2],
  ['land on every edge', [[1, 1, 1], [1, 0, 1], [1, 1, 1]], 1],
  ['separate opposite edges do not wrap', [[1, 0, 1]], 2],
  ['a single land cell', [[1]], 1],
  ['an empty analysis grid', [], 0],
];
for (const [name, grid, expected] of cases) {
  test(`DFS: ${name}`, () => {
    const before = structuredClone(grid);
    assert.equal(countIslands({ grid }), expected);
    assert.equal(countIslands({ grid }), expected); // Visits are local to a call.
    assert.deepEqual(grid, before);
  });
}

test('the preserved founding geography is a 24 × 14 ocean with exactly three islands', () => {
  assert.equal(founding.grid.length, 14);
  assert.equal(founding.grid[0].length, 24);
  assert.equal(countIslands(founding), 3);
  assert.ok(founding.grid[0].every(cell => cell === 0));
  assert.ok(founding.grid.at(-1)!.every(cell => cell === 0));
  assert.ok(founding.grid.every(row => row[0] === 0 && row.at(-1) === 0));
});

for (const turns of [1, 1000]) {
  test(`advancing ${turns} turns preserves geography and the input`, () => {
    const before = structuredClone(initial);
    const { world: next } = advanceWorld(initial, turns);
    assert.equal(next.turn, turns);
    assert.deepEqual(next.grid, before.grid);
    assert.deepEqual(initial, before);
    assert.equal(countIslands(next), 3);
  });
}

test('turn counts reject fractions, negatives, nonfinite values and overflow', () => {
  for (const turns of [-1, 0.5, NaN, Infinity, Number.MAX_SAFE_INTEGER + 1]) {
    assert.throws(() => advanceWorld(initial, turns), /safe integer/);
  }
  assert.throws(() => advanceWorld({ ...initial, turn: Number.MAX_SAFE_INTEGER }, 1), /overflow/);
  assert.deepEqual(advanceWorld(initial, 0), { world: initial, events: [] });
});

test('schedule counts New York date changes after activation, never development or manual turns', () => {
  const activated = { ...initial, automationStartedAt: '2026-12-17T20:00:00.000Z' };
  assert.equal(pendingScheduledTurns(initial, new Date('2030-01-01T00:00:00Z')), 0);
  assert.equal(pendingScheduledTurns(activated, new Date('2026-12-18T04:59:59Z')), 0);
  assert.equal(pendingScheduledTurns(activated, new Date('2026-12-18T05:00:00Z')), 1);
  assert.equal(pendingScheduledTurns(activated, new Date('2026-12-20T05:00:00Z')), 3);
  assert.equal(pendingScheduledTurns({ ...activated, turn: 1002, scheduledTurns: 2 }, new Date('2026-12-20T05:00:00Z')), 1);
  assert.equal(pendingScheduledTurns({ ...activated, turn: 3, scheduledTurns: 3 }, new Date('2026-12-20T23:00:00Z')), 0);
  assert.equal(pendingScheduledTurns(activated, new Date('2026-12-17T00:00:00Z')), 0);
  assert.throws(() => pendingScheduledTurns(initial, new Date('invalid')), /timestamp/);
});

test('automatic daily turns follow both 23-hour and 25-hour New York dates', () => {
  for (const [activation, midnight] of [
    ['2027-03-14T05:00:00.000Z', '2027-03-15T04:00:00Z'],
    ['2027-11-07T04:00:00.000Z', '2027-11-08T05:00:00Z'],
  ]) {
    const activated = { ...initial, automationStartedAt: activation };
    assert.equal(pendingScheduledTurns(activated, new Date(Date.parse(midnight) - 1)), 0);
    assert.equal(pendingScheduledTurns(activated, new Date(midnight)), 1);
  }
});

test('saved state rejects malformed geography, counters, timestamps and calendars', () => {
  const invalid: unknown[] = [
    null, {}, { ...initial, version: 1 }, { ...initial, grid: [] },
    { ...initial, grid: [[0, 1], [1]] }, { ...initial, grid: [[2]] },
    { ...initial, grid: [['0']] }, { ...initial, turn: -1 },
    { ...initial, turn: 0.5 }, { ...initial, turn: Number.MAX_SAFE_INTEGER + 1 },
    { ...initial, scheduledTurns: 1 }, { ...initial, scheduledTurns: -1 },
    { ...initial, createdAt: 'not a date' }, { ...initial, lastAdvancedAt: '2026-12-18' },
    { ...initial, lastAdvancedAt: '2026-12-16T00:00:00.000Z' },
    { ...initial, calendar: null }, { ...initial, calendar: {} },
    { ...initial, calendar: { dayZero: '2026-02-30', timeZone: 'America/New_York' } },
    { ...initial, calendar: { dayZero: '2026-12-17', timeZone: 'not/a/timezone' } },
  ];
  for (const world of invalid) assert.throws(() => validateWorld(world));
});
