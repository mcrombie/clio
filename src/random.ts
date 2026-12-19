/*
 * Plain language:
 * Produce repeatable random choices from a saved number. Keeping the next number
 * in the world lets a later run continue instead of rerolling earlier outcomes.
 *
 * Technical role:
 * Implement xorshift32 (13, 17, 5) with a nonzero unsigned 32-bit state. Each call
 * returns the next state and a value in [0, 1); no globals, I/O or Math.random.
 * This small simulation generator is not suitable for security or cryptography.
 */
/** Check that the saved random state is a whole number in the allowed range. */
export function isRandomState(value: unknown): value is number {
  return Number.isInteger(value) && (value as number) > 0 && (value as number) <= 0xffff_ffff;
}

/**
 * Produce the next random choice and the state to save for the following draw.
 * The same input state always produces the same result; this function saves nothing.
 */
export function nextRandom(state: number): { state: number; value: number } {
  if (!isRandomState(state)) throw new Error('Random seed/state must be an integer from 1 to 4294967295.');
  state ^= state << 13;
  state ^= state >>> 17;
  state ^= state << 5;
  state >>>= 0; // JavaScript bitwise operations use signed words; store unsigned.
  return { state, value: state / 0x1_0000_0000 };
}
