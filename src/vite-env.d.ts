/*
 * Plain language:
 * Describe the small narration-status snapshot available to the webpage.
 *
 * Technical role:
 * Type Vite's generated module without importing server code into the client.
 */
declare module 'virtual:clio-narration-status' {
  const status: { conflict: boolean; days: import('./literary-chronicle.ts').NarrationDayStatus[] };
  export default status;
}
