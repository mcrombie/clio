/*
 * Plain language:
 * Let the built webpage load its assets when hosted under a project URL.
 *
 * Technical role:
 * Use relative assets for Pages and Cromblog. A server-only loader projects
 * saved narration into a small status module; no API client or draft is bundled.
 */
import { defineConfig } from 'vite';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { publicNarrationStatus } from './scripts/narration-status.ts';

const root = dirname(fileURLToPath(import.meta.url));
const statusModule = 'virtual:clio-narration-status';

export default defineConfig({ base: './', plugins: [{
  name: 'clio-narration-status',
  /** Recognize the generated status import so Vite treats it as a module without a source file. */
  resolveId(id) { if (id === statusModule) return '\0' + statusModule; },
  /** Watch the listed records and supply the website's small narration-status module. */
  async load(id) {
    if (id !== '\0' + statusModule) return;
    for (const file of ['data/world.json', 'CHRONICLE.md', 'LITERARY_CHRONICLE.md', 'data/narration-state.json']) this.addWatchFile(join(root, file));
    return `export default ${JSON.stringify(await publicNarrationStatus(root))};`;
  },
}] });
