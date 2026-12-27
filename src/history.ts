/*
 * Plain language:
 * Capture just the map needed to look back at a recorded turn or intervention.
 * These pictures are for viewing; they cannot advance or replace the saved world.
 *
 * Technical role:
 * Project the Chronicle's verified replay into independent map frames. Leave
 * out RNG, persistence and nested predecessor worlds to keep the slider small.
 */
import type { Cell, Coordinate, World } from './world.ts';
import type { Height } from './elevation.ts';
import type { Plate, PlateEvent } from './tectonics.ts';
import { cycleStatus } from './plate-cycle.ts';
import type { CycleStatus } from './plate-cycle.ts';
import { globeStatus } from './globe.ts';
import type { GlobeStatus } from './globe.ts';

export interface MapSnapshot {
  turn: number;
  grid: Cell[][];
  forest: Coordinate[];
  heights?: Height[][];
  cycle?: CycleStatus;
  globe?: GlobeStatus;
  tectonics?: { plates: Plate[]; owners: number[][]; progress: number; lastStep: PlateEvent[]; establishedTurn: number };
}
export type HistoryKind = 'founding' | 'turn' | 'tectonics' | 'expansion' | 'elevation' | 'cycle' | 'globe';
export interface HistoryFrame { day: number; kind: HistoryKind; label: string; map: MapSnapshot }

/** Copy visible terrain at this moment without exposing or drawing from the saved RNG. */
export function historyFrame(world: World, day: number, kind: HistoryKind, platesActive: boolean): HistoryFrame {
  const names: Record<HistoryKind, string> = { founding: 'The lifeless world', turn: `Turn ${world.turn}`,
    tectonics: 'Plate movement begins', expansion: 'The world enlarged', elevation: 'Elevation begins', cycle: 'Plate collision cycle begins', globe: 'The world wraps around' };
  const state = world.tectonics;
  return { day, kind, label: names[kind], map: {
    turn: world.turn, grid: structuredClone(world.grid), forest: structuredClone(world.forest),
    ...(world.elevation ? { heights: structuredClone(world.elevation.heights) } : {}),
    ...(world.cycle ? { cycle: cycleStatus(world) } : {}),
    ...(world.globe ? { globe: globeStatus(world) } : {}),
    ...(platesActive && state ? { tectonics: {
      plates: structuredClone(state.plates), owners: structuredClone(state.owners), progress: state.progress,
      lastStep: structuredClone(state.lastStep), establishedTurn: world.expansion?.before.turn ?? state.origin.turn,
    } } : {}),
  } };
}
