/*
 * Plain language:
 * Scrub through Clio's recorded maps, including changes made between turns.
 * Return to the latest map with one button. Viewing never changes the world.
 *
 * Technical role:
 * Render validated map projections into the existing grid and counters, bind
 * accessible range/navigation controls, and preserve the optional plate toggle.
 * Height color remains visible around the separate forest overlay.
 */
import type { HistoryFrame } from './history.ts';
import { countIslands } from './worldcraft.ts';
import { displayPlates } from './plate-view.ts';

/** Find a required history control or explain the missing page element. */
function element(id: string): HTMLElement {
  const node = document.getElementById(id);
  if (!node) throw new Error(`Missing history element: ${id}`);
  return node;
}

/** Bind read-only history controls and show the latest published frame initially. */
export function displayHistory(frames: HistoryFrame[]): void {
  if (!frames.length) throw new Error('The saved world has no verified history frames.');
  const slider = element('history-slider') as HTMLInputElement;
  const previous = element('history-previous') as HTMLButtonElement;
  const next = element('history-next') as HTMLButtonElement;
  const latest = element('history-latest') as HTMLButtonElement;
  const milestones = element('history-milestones') as HTMLSelectElement;
  const toggle = element('plate-toggle') as HTMLInputElement;
  toggle.checked = false;
  slider.min = '0'; slider.max = String(frames.length - 1); slider.step = '1';
  milestones.replaceChildren(new Option('Jump to a recorded change…', ''));
  const changeLabels = new Map<number, string>();
  for (const [index, frame] of frames.entries()) {
    const prior = frames[index - 1];
    if (frame.kind !== 'turn' || !prior || frame.map.forest.length !== prior.map.forest.length ||
        JSON.stringify(frame.map.grid) !== JSON.stringify(prior.map.grid) ||
        JSON.stringify(frame.map.heights) !== JSON.stringify(prior.map.heights) ||
        JSON.stringify(frame.map.tectonics?.plates) !== JSON.stringify(prior.map.tectonics?.plates)) {
      const changes: string[] = [];
      if (frame.kind !== 'turn') changes.push(frame.label);
      else if (prior) {
        if (countIslands(frame.map) < countIslands(prior.map)) changes.push('Landmasses joined');
        else if (JSON.stringify(frame.map.grid) !== JSON.stringify(prior.map.grid)) changes.push('Plates moved');
        if (frame.map.forest.length > prior.map.forest.length) changes.push(prior.map.forest.length ? 'Forest grew' : 'First Planting');
        if (frame.map.cycle?.phase !== prior.map.cycle?.phase) changes.push(frame.map.cycle?.phase === 'separating' ? 'Plates turned outward' : 'Plates turned inward');
        if (frame.map.globe?.lastChange?.turn === frame.map.turn) changes.push('Plate headings reversed');
        if (frame.map.tectonics?.lastStep.some(event => event.turn === frame.map.turn && event.wrappedLand)) changes.push('Land crossed the map seam');
        if (JSON.stringify(frame.map.heights) !== JSON.stringify(prior.map.heights) && frame.map.heights &&
            JSON.stringify(frame.map.grid) === JSON.stringify(prior.map.grid)) changes.push('Land rose');
      }
      changeLabels.set(index, changes.join(' · '));
      milestones.add(new Option(`Day ${frame.day} · Turn ${frame.map.turn} · ${changes.join(' · ')}`, String(index)));
    }
  }
  /** Replace the displayed picture and its labels while leaving all canonical records alone. */
  const show = (index: number) => {
    const frame = frames[index];
    const world = frame.map;
    const isLatest = index === frames.length - 1;
    slider.value = String(index);
    previous.disabled = index === 0;
    next.disabled = isLatest;
    latest.disabled = isLatest;
    milestones.value = Array.from(milestones.options).some(option => option.value === String(index)) ? String(index) : '';
    const change = changeLabels.get(index);
    const label = `${isLatest ? 'Latest published map' : 'Viewing history'} · Day ${frame.day} · Turn ${world.turn}${change ? ` · ${change}` : ''}`;
    element('history-position').textContent = label;
    slider.setAttribute('aria-valuetext', label);
    element('turn').textContent = world.turn.toLocaleString();
    const islands = countIslands(world);
    const islandLabel = `${islands} ${islands === 1 ? 'island' : 'islands'}`;
    element('islands').textContent = String(islands);
    element('forest').textContent = String(world.forest.length);
    element('world-description').textContent = world.forest.length === 0
      ? `A lifeless ocean. ${islandLabel}. Time to come.`
      : `${islandLabel}. The First Forest covers ${world.forest.length} land tiles.`;
    const hills = world.heights?.flat().filter(height => height === 2).length ?? 0;
    const mountains = world.heights?.flat().filter(height => height === 3).length ?? 0;
    element('elevation-description').textContent = world.heights
      ? `${hills} hill ${hills === 1 ? 'tile' : 'tiles'} · ${mountains} mountain ${mountains === 1 ? 'tile' : 'tiles'}. Forest remains a separate green overlay.`
      : 'Elevation had not yet been introduced at this point in history.';
    element('topology-description').textContent = world.globe
      ? '↔ The left and right edges join. Land shown on both edges can be one island. North and south are separate poles; across either pole, neighbors continue at the opposite longitude.'
      : 'This historical map has closed edges. Globe wrapping had not yet been introduced.';
    const grid = element('world-grid');
    grid.replaceChildren();
    grid.style.gridTemplateColumns = `repeat(${world.grid[0].length}, 1fr)`;
    const forest = new Set(world.forest.map(at => at.join(',')));
    grid.setAttribute('aria-label', `${label}. ${islandLabel}, ${forest.size} forest tiles, ${hills} hills and ${mountains} mountains. ${world.globe ? 'Left and right edges join; north and south are separate poles. ' : ''}Water is blue, lowland tan, hills ochre, mountains gray; forest is green.`);
    for (const [r, row] of world.grid.entries()) for (const [c, cell] of row.entries()) {
      const square = document.createElement('span');
      const height = world.heights?.[r][c] ?? cell;
      const terrain = ['Water', world.heights ? 'Lowland' : 'Land', 'Hills', 'Mountains'][height];
      square.className = cell === 0 ? 'water' : height === 2 ? 'land hills' : height === 3 ? 'land mountains' : 'land';
      if (forest.has(`${r},${c}`)) square.classList.add('forest');
      square.title = `${terrain}${forest.has(`${r},${c}`) ? ' · First Forest' : ''} — row ${r}, column ${c}`;
      if (world.globe && (c === 0 || c === row.length - 1)) square.title += ` · Longitude joins column ${c === 0 ? row.length - 1 : 0}`;
      if (world.globe && (r === 0 || r === world.grid.length - 1)) square.title += ` · ${r === 0 ? 'North' : 'South'} pole: opposite meridian at column ${(c + row.length / 2) % row.length}`;
      square.setAttribute('aria-hidden', 'true');
      if (height >= 2) {
        const marker = document.createElement('b');
        marker.className = 'height-marker'; marker.textContent = height === 2 ? '∧' : '▲';
        square.append(marker);
      }
      grid.append(square);
    }
    element('dimensions').textContent = `${world.grid[0].length} columns × ${world.grid.length} rows`;
    displayPlates(world, grid, element('plate-panel'), toggle, element('plate-details'));
  };
  slider.oninput = () => show(Number(slider.value));
  previous.onclick = () => show(Math.max(0, Number(slider.value) - 1));
  next.onclick = () => show(Math.min(frames.length - 1, Number(slider.value) + 1));
  latest.onclick = () => show(frames.length - 1);
  milestones.onchange = () => { if (milestones.value !== '') show(Number(milestones.value)); };
  show(frames.length - 1);
}
