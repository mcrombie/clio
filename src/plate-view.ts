/*
 * Plain language:
 * Explain which plate carries each part of the map and when it next tries to
 * move. The checkbox changes only the display; it never advances the world.
 *
 * Technical role:
 * Decorate existing grid cells and build accessible status cards. Boundaries,
 * arrows, movement details and plate tooltips appear only while toggled on.
 */
import type { MapSnapshot } from './history.ts';
import { PLATE_PERIOD, plateDirection } from './tectonics.ts';
import { COLLISION_STEPS, OUTWARD_STEPS } from './plate-cycle.ts';
import { surfaceCoordinate } from './surface.ts';

const colors = ['#f4c56b', '#c3a5ff', '#68ded0'];

/** Add an optional plate overlay and readable movement progress to the saved map. */
export function displayPlates(world: MapSnapshot, grid: HTMLElement, panel: HTMLElement, toggle: HTMLInputElement, details: HTMLElement): void {
  details.replaceChildren();
  toggle.onchange = null;
  grid.classList.remove('show-plates');
  const state = world.tectonics;
  if (!state) { panel.hidden = true; return; }
  panel.hidden = false;
  const cells = Array.from(grid.children) as HTMLElement[];
  const originalTitles = cells.map(cell => cell.title);
  const plateTitles: string[] = [];
  const width = world.grid[0].length;
  const nextTurn = world.turn + PLATE_PERIOD - state.progress;
  const summary = document.createElement('p');
  summary.className = 'plate-summary';
  summary.textContent = `These plates were established after turn ${state.establishedTurn}. ${state.progress} of ${PLATE_PERIOD} turns toward the next step; next attempt at turn ${nextTurn}. Forests travel with their land.`;
  details.append(summary);
  if (world.globe) {
    const globe = document.createElement('p');
    globe.className = 'plate-summary';
    globe.textContent = `Globe movement: ${world.globe.collisionSteps} of ${COLLISION_STEPS} consecutive collision-blocked attempts counted toward reversal. Plates continue across the longitude seam; there is no edge or ten-step turnaround.`;
    if (world.globe.lastChange) globe.textContent += ` Last reversal: turn ${world.globe.lastChange.turn}. New headings take effect on the following movement step.`;
    details.append(globe);
  } else if (world.cycle) {
    const cycle = document.createElement('p');
    cycle.className = 'plate-summary';
    cycle.textContent = world.cycle.phase === 'converging'
      ? `Movement cycle: converging. ${world.cycle.collisionSteps} of ${COLLISION_STEPS} consecutive blocked encounters counted toward turning outward.`
      : `Movement cycle: separating. ${world.cycle.outwardSteps} of ${OUTWARD_STEPS} successful outward steps counted toward turning inward. Reaching the map edge turns the pair inward sooner.`;
    if (world.cycle.lastChange) cycle.textContent += ` Last direction change: turn ${world.cycle.lastChange.turn}. A direction change takes effect on the following movement step.`;
    details.append(cycle);
  }
  const cards = document.createElement('div');
  cards.className = 'plate-cards';
  details.append(cards);
  for (const plate of state.plates) {
    const card = document.createElement('div');
    card.className = 'plate-card';
    card.style.setProperty('--plate-color', colors[plate.id % colors.length]);
    const heading = document.createElement('strong');
    heading.textContent = `${plate.name} · ${plateDirection(plate.direction)}`;
    const progress = document.createElement('progress');
    progress.max = PLATE_PERIOD; progress.value = state.progress;
    progress.setAttribute('aria-label', `${plate.name}: ${state.progress} of ${PLATE_PERIOD} turns toward next attempt`);
    const detail = document.createElement('span');
    const last = state.lastStep.find(event => event.plate === plate.id);
    detail.textContent = !last ? 'First step pending'
      : `Turn ${last.turn}: ${last.outcome === 'moved' ? 'moved one square' : last.outcome === 'blocked-edge' ? 'blocked by map edge' : 'blocked by land collision'}`;
    if (last?.direction) detail.textContent += ` (attempted ${plateDirection(last.direction)})`;
    if (last?.wrappedLand) detail.textContent += ` · ${last.wrappedLand} land cells crossed the longitude seam`;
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
    cell.style.setProperty('--plate-color', colors[owner % colors.length]);
    plateTitles[r * width + c] = ` · ${plate.name}, ${plateDirection(plate.direction)}`;
    for (const [side, nr, nc] of [['top', r - 1, c], ['bottom', r + 1, c], ['left', r, c - 1], ['right', r, c + 1]] as const) {
      const neighbor = surfaceCoordinate(world, [nr, nc]);
      if (!neighbor || state.owners[neighbor[0]][neighbor[1]] !== owner) cell.classList.add(`plate-${side}`);
    }
  }));
  /** Toggle every plate detail together while leaving terrain and history untouched. */
  const show = () => {
    grid.classList.toggle('show-plates', toggle.checked);
    details.hidden = !toggle.checked;
    cells.forEach((cell, index) => { cell.title = originalTitles[index] + (toggle.checked ? plateTitles[index] : ''); });
  };
  toggle.onchange = show;
  show();
}
