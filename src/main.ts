/*
 * Plain language:
 * Show the current calendar day alongside the published world's squares, turn
 * count, islands and history. Viewing the page does not advance Clio.
 *
 * Technical role:
 * Vite bundles world.json and the raw Chronicle into this browser entry point.
 * Validate the saved pair, calculate the local day, and count islands. Fill
 * index.html's named elements with DOM nodes and textContent; show five entries.
 * A new deployment and page refresh are needed to display a newer saved state.
 */
import '../style.css';
import worldData from '../data/world.json';
import chronicle from '../CHRONICLE.md?raw';
import { validateWorld } from './world.ts';
import { countIslands } from './worldcraft.ts';
import { calendarDay, readChronicle } from './chronicle.ts';

function element(id: string): HTMLElement {
  const node = document.getElementById(id);
  if (!node) throw new Error(`Missing page element: ${id}`);
  return node;
}

try {
  const savedWorld: unknown = worldData;
  validateWorld(savedWorld);
  readChronicle(savedWorld, chronicle);
  const today = calendarDay(savedWorld, new Date());
  element('day').textContent = `Day ${today === 0 ? 'Zero' : today}`;
  element('calendar-label').textContent = `Real-world day (${savedWorld.calendar.timeZone})`;
  const islands = countIslands(savedWorld);
  element('turn').textContent = savedWorld.turn.toLocaleString();
  element('islands').textContent = String(islands);
  element('last-advanced').textContent = savedWorld.lastAdvancedAt === null
    ? 'Not yet advanced'
    : savedWorld.lastAdvancedAt.replace('T', ' ').replace('Z', ' UTC');

  const grid = element('world-grid');
  grid.style.gridTemplateColumns = `repeat(${savedWorld.grid[0].length}, 1fr)`;
  grid.setAttribute('aria-label', `An ocean world with ${islands} islands. Blue squares are water; green squares are land.`);
  for (const row of savedWorld.grid) {
    for (const cell of row) {
      const square = document.createElement('span');
      square.className = cell === 0 ? 'water' : 'land';
      square.setAttribute('aria-hidden', 'true');
      grid.append(square);
    }
  }
  element('dimensions').textContent = `${savedWorld.grid[0].length} columns × ${savedWorld.grid.length} rows`;

  // Our Chronicle uses headings and plain paragraphs. Rendering text directly
  // needs no Markdown library and never interprets Chronicle text as HTML.
  for (const entry of chronicle.split(/^## /m).slice(1).reverse().slice(0, 5)) {
    const [title, ...body] = entry.trim().split('\n');
    const article = document.createElement('article');
    const heading = document.createElement('h3');
    heading.textContent = title;
    const text = document.createElement('p');
    text.className = 'entry-body';
    text.textContent = body.join('\n').trim();
    article.append(heading, text);
    element('chronicle').append(article);
  }
} catch (error) {
  element('error').hidden = false;
  element('error').textContent = 'Clio could not display its saved world. Please try again later.';
  console.error(error);
}
