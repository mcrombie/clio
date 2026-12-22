/*
 * Plain language:
 * Explain which plate carries each part of the map and when it next tries to
 * move. The checkbox changes only the display; it never advances the world.
 *
 * Technical role:
 * Decorate existing grid cells with ownership boundaries and direction labels,
 * then build accessible status cards from validated saved tectonic state.
 */
import type { World } from './world.ts';
import { PLATE_PERIOD, plateDirection } from './tectonics.ts';

const colors = ['#f4c56b', '#c3a5ff', '#68ded0'];

/** Add an optional plate overlay and readable movement progress to the saved map. */
export function displayPlates(world: World, grid: HTMLElement, panel: HTMLElement, toggle: HTMLInputElement): void {
  const state = world.tectonics;
  if (!state) { panel.hidden = true; return; }
  panel.hidden = false;
  const cells = Array.from(grid.children) as HTMLElement[];
  const width = world.grid[0].length;
  const nextTurn = world.turn + PLATE_PERIOD - state.progress;
  const summary = document.createElement('p');
  summary.className = 'plate-summary';
  summary.textContent = `Active since turn ${state.origin.turn}. ${state.progress} of ${PLATE_PERIOD} turns toward the next step; next attempt at turn ${nextTurn}. Forests travel with their land.`;
  panel.append(summary);
  const cards = document.createElement('div');
  cards.className = 'plate-cards';
  panel.append(cards);
  for (const plate of state.plates) {
    const card = document.createElement('div');
    card.className = 'plate-card';
    card.style.setProperty('--plate-color', colors[plate.id]);
    const heading = document.createElement('strong');
    heading.textContent = `${plate.name} · ${plateDirection(plate.direction)}`;
    const progress = document.createElement('progress');
    progress.max = PLATE_PERIOD; progress.value = state.progress;
    progress.setAttribute('aria-label', `${plate.name}: ${state.progress} of ${PLATE_PERIOD} turns toward next attempt`);
    const detail = document.createElement('span');
    const last = state.lastStep.find(event => event.plate === plate.id);
    detail.textContent = !last ? 'First step pending'
      : `Turn ${last.turn}: ${last.outcome === 'moved' ? 'moved one square' : last.outcome === 'blocked-edge' ? 'blocked by map edge' : 'blocked by land collision'}`;
    card.append(heading, progress, detail);
    cards.append(card);
    const owned: { r: number; c: number }[] = [];
    state.owners.forEach((row, r) => row.forEach((owner, c) => { if (owner === plate.id) owned.push({ r, c }); }));
    const centerR = owned.reduce((sum, cell) => sum + cell.r, 0) / owned.length;
    const centerC = owned.reduce((sum, cell) => sum + cell.c, 0) / owned.length;
    const label = owned.filter(cell => world.grid[cell.r][cell.c] === 0).sort((a, b) =>
      Math.abs(a.r - centerR) + Math.abs(a.c - centerC) - Math.abs(b.r - centerR) - Math.abs(b.c - centerC))[0] ?? owned[0];
    const marker = document.createElement('b');
    marker.className = 'plate-marker';
    marker.textContent = `${plate.id + 1}${plateDirection(plate.direction).split(' ')[1]}`;
    cells[label.r * width + label.c].append(marker);
  }
  state.owners.forEach((row, r) => row.forEach((owner, c) => {
    const cell = cells[r * width + c];
    const plate = state.plates.find(plate => plate.id === owner)!;
    cell.style.setProperty('--plate-color', colors[owner]);
    cell.title += ` · ${plate.name}, ${plateDirection(plate.direction)}`;
    for (const [side, nr, nc] of [['top', r - 1, c], ['bottom', r + 1, c], ['left', r, c - 1], ['right', r, c + 1]] as const) {
      if (state.owners[nr]?.[nc] !== owner) cell.classList.add(`plate-${side}`);
    }
  }));
  /** Show or hide boundaries while leaving the saved world untouched. */
  const show = () => grid.classList.toggle('show-plates', toggle.checked);
  toggle.addEventListener('change', show);
  show();
}
