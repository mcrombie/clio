/*
 * Plain language:
 * Show the current calendar day alongside the published world's squares, turn
 * count, islands, forest and history. Viewing the page does not advance Clio.
 *
 * Technical role:
 * Vite bundles world.json and the raw Chronicle into this browser entry point.
 * Validate the saved pair, calculate the local day, and count islands. Fill
 * index.html's named elements with DOM nodes and escaped paired Chronicle HTML.
 * A new deployment and page refresh are needed to display a newer saved state.
 */
import '../style.css';
import worldData from '../data/world.json';
import chronicle from '../CHRONICLE.md?raw';
import literary from '../LITERARY_CHRONICLE.md?raw';
import narrationStatus from 'virtual:clio-narration-status';
import { validateWorld } from './world.ts';
import { countIslands } from './worldcraft.ts';
import { calendarDay, dayHeading, readChronicle } from './technical-chronicle.ts';
import { pendingScheduledTurns } from './simulation.ts';
import { factPackets, validatedLiterary } from './literary-chronicle.ts';
import type { LiteraryEntry } from './literary-chronicle.ts';
import { renderChroniclePairs } from './chronicle-view.ts';
import { displayPlates } from './plate-view.ts';

/** Find a required page element, or stop with its ID if the HTML is missing it. */
function element(id: string): HTMLElement {
  const node = document.getElementById(id);
  if (!node) throw new Error(`Missing page element: ${id}`);
  return node;
}

/**
 * Read the bundled snapshot and fill the map, counters and paired Chronicles.
 * Report invalid data on the page; displaying it never advances or saves a turn.
 */
async function displayWorld(): Promise<void> {
  try {
    const savedWorld: unknown = worldData;
    validateWorld(savedWorld);
    readChronicle(savedWorld, chronicle);
    const today = calendarDay(savedWorld, new Date());
    element('day').textContent = `Day ${today === 0 ? 'Zero' : today}`;
    element('calendar-label').textContent = `Real-world day (${savedWorld.calendar.timeZone})`;
    const islands = countIslands(savedWorld);
    const islandLabel = `${islands} ${islands === 1 ? 'island' : 'islands'}`;
    element('turn').textContent = savedWorld.turn.toLocaleString();
    element('islands').textContent = String(islands);
    element('forest').textContent = String(savedWorld.forest.length);
    const pending = pendingScheduledTurns(savedWorld, new Date());
    element('daily-turn').textContent = savedWorld.automationStartedAt === null ? 'Not enabled'
      : pending > 0 ? `${pending} daily ${pending === 1 ? 'turn pending' : 'turns pending'} — check run status`
      : savedWorld.scheduledTurns === 0
        ? `First daily turn: ${dayHeading(savedWorld, calendarDay(savedWorld, new Date(savedWorld.automationStartedAt)) + 1)}`
        : 'Today’s automatic turn is recorded';
    element('world-description').textContent = savedWorld.forest.length === 0
      ? `A lifeless ocean. ${islandLabel}. Time to come.`
      : `${islandLabel}. The First Forest covers ${savedWorld.forest.length} land ${savedWorld.forest.length === 1 ? 'tile' : 'tiles'}.`;
    element('last-advanced').textContent = savedWorld.lastAdvancedAt === null
      ? 'Not yet advanced'
      : savedWorld.lastAdvancedAt.replace('T', ' ').replace('Z', ' UTC');

    const grid = element('world-grid');
    grid.style.gridTemplateColumns = `repeat(${savedWorld.grid[0].length}, 1fr)`;
    const forest = new Set(savedWorld.forest.map(at => at.join(',')));
    grid.setAttribute('aria-label', `An ocean world with ${islandLabel} and ${forest.size} forest tiles. Blue is water, tan is bare land, green is forest.`);
    for (const [rowIndex, row] of savedWorld.grid.entries()) {
      for (const [column, cell] of row.entries()) {
        const square = document.createElement('span');
        square.className = cell === 0 ? 'water' : 'land';
        if (forest.has(`${rowIndex},${column}`)) square.classList.add('forest');
        square.title = `${forest.has(`${rowIndex},${column}`) ? 'First Forest' : cell === 0 ? 'Water' : 'Bare land'} — row ${rowIndex}, column ${column}`;
        square.setAttribute('aria-hidden', 'true');
        grid.append(square);
      }
    }
    element('dimensions').textContent = `${savedWorld.grid[0].length} columns × ${savedWorld.grid.length} rows`;
    displayPlates(savedWorld, grid, element('plate-panel'), element('plate-toggle') as HTMLInputElement, element('plate-details'));
    element('geography-description').textContent = savedWorld.tectonics
      ? `${savedWorld.tectonics.plates.length} plates carry land and seafloor. Each attempts one square every 20 turns. Land collisions and map edges block movement; land and forest are preserved.`
      : 'The geography is still.';

    let accepted: LiteraryEntry[] = [];
    try {
      accepted = await validatedLiterary(literary, await factPackets(savedWorld, chronicle));
      if (narrationStatus.conflict) throw new Error('Narration status needs source review.');
    } catch {
      element('literary-warning').hidden = false;
      element('literary-warning').textContent = 'The Literary Chronicle needs source review. The technical record remains available below.';
    }
    // The renderer escapes every source string. No Markdown or model HTML runs.
    element('chronicle').innerHTML = renderChroniclePairs(savedWorld, chronicle, accepted, undefined, narrationStatus.days);
  } catch (error) {
    element('error').hidden = false;
    element('error').textContent = 'Clio could not display its saved world. Please try again later.';
    console.error(error);
  }
}

void displayWorld();
