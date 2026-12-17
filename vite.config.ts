/*
 * Plain language:
 * Let the built webpage load its assets when hosted under a project URL.
 *
 * Technical role:
 * Set Vite's base to './' so generated asset URLs are relative, supporting
 * GitHub Pages' /clio/ path as well as the local production preview.
 */
import { defineConfig } from 'vite';

// Relative assets work at /clio/ on GitHub Pages and in a local preview.
export default defineConfig({ base: './' });
