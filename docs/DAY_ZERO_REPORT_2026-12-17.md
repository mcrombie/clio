# Clio — Day Zero summary report

**Date:** December 17, 2026, America/New_York.  
**Scope:** Development and editorial work through commit [`b9c0be8`](https://github.com/mcrombie/clio/commit/b9c0be84cbdce033b8b3e080abe7bee62d07d6dc), before the first overnight automatic turn.

Day Zero established a working TypeScript version of Clio, preserved the former C# game, published the new world on Cromblog, planted its first forest tile, and prepared daily simulation and literary narration. The world is live at Turn 1. The first unattended transition into Day One remains to be verified.

This is a report about building the project. The authoritative history of the simulated world remains in [CHRONICLE.md](../CHRONICLE.md), paired with [data/world.json](../data/world.json). Software commits, narration tests and prose revisions did not create additional simulation turns.

The saved state at this checkpoint was:

| Item | Recorded state |
| --- | --- |
| Calendar | Day Zero, December 17, 2026; New York midnight defines the next day |
| Geography | 14 rows × 24 columns; 336 cells, 19 land cells, three islands |
| Simulation | Turn 1; one manual turn and zero automatic turns |
| Life | One forest tile at zero-based row 3, column 3; zero natural expansions |
| Randomness | Seed and saved state both `20261217`; the planting consumed no random draws |
| Daily automation | Activated on December 17; the first turn is due on December 18 |
| Technical Chronicle | Day Zero in progress, covering turns 0 → 1 |
| Literary Chronicle | Zero accepted passages; Day Zero is reserved for manual authorship |

The development work covered the following areas:

1. **Preserved the C# project and established the TypeScript reboot.** The existing C# working game and review were saved before the reboot. The release survives under the tag `legacy-csharp-before-day-zero-2026-12-17`, and the newer working version under `legacy/csharp-working-2026-12-17`. The local C# checkout was renamed to `C:\Users\Michael\Programs\csharp\clio-legacy`, preserving its working files and artifacts. The active project was standardized at `C:\Users\Michael\Programs\typescript\clio`, with Cromblog remaining a separate website project. The reboot retained the original Git ancestry. It established a deliberately small world simulation rather than claiming feature parity with the former desktop game.

2. **Made the implementation readable and suitable for learning.** The new application uses TypeScript, Vite and Node's built-in test runner. World validation, island counting, randomness, forest growth, simulation, persistence and presentation have separate responsibilities. The existing `file-introductions` skill supplied the commenting convention: a plain-language explanation followed by the file's technical role. The README explains the important algorithms, including recursive depth-first search for counting islands, sets for tracking occupied cells, and a frontier of possible forest-growth cells.

3. **Published a browser view of the saved world.** Clio was first made visible without automatic advancement, then updated to show the approved First Planting. The map distinguishes blue water, tan land and green forest, with forest visibly occupying a land tile. The page reports the saved turn, calendar day, islands, forest coverage and recent history. Loading the page does not advance the simulation. The public route is [Clio on Cromblog](https://www.mcrombie.com/clio/index.html), backed by the [GitHub Pages deployment](https://mcrombie.github.io/clio/).

4. **Recorded the First Planting and defined the first natural process.** Turn 1 planted the First Forest on the northwestern island as an explicit creator intervention. Subsequent eligible turns have a 10% chance to add one forest tile on adjacent unoccupied land. Only the four cardinal neighbors count; the forest cannot cross water or grow through diagonal contact. A successful turn adds at most one tile. A turn without growth is a valid outcome. The saved random state continues between runs so results are reproducible without rerolling them.

5. **Separated calendar days, simulation turns and development history.** December 17 is Day Zero and December 18 is Day One in `America/New_York`. A calendar day can contain zero, one or many simulation turns. Turns have no fixed fictional duration. The technical Chronicle groups actual turns and events into one entry per real-world day, closes prior entries after midnight and preserves their recorded events. Git separately records changes to the software.

6. **Implemented the Iron Man principle.** Clio has one continuing canonical timeline. Valid outcomes remain part of its history, including outcomes the creator might dislike. There is no reset or reroll command. Canonical commands validate continuity against Git, check the expected current turn for manual advancement and save the world and its technical history together. Experiments operate on copies and have no path for promoting a favorable result into canon. These safeguards protect normal operation; they do not make editable files or Git history physically immutable.

7. **Configured daily GitHub Actions.** The primary check is scheduled for 12:07 a.m. New York time, with retries at 17 minutes past each UTC hour. The daily accounting owes one automatic turn for each elapsed calendar date after activation and prevents retries from adding a second turn for a date already accounted for. Missed runs can catch up later. Pushes publish software changes without adding manual turns. The workflow validates, saves and commits the technical world before optional narration, then deploys the saved result. GitHub scheduling can be delayed; the configured time is not an exact execution guarantee.

8. **Added an independent literary Chronicle.** Technical and literary entries are paired by date, side by side on wider screens and stacked on smaller screens. The technical record remains authoritative. Narration receives bounded, validated facts and event references rather than permission to change the world. Accepted passages retain their provenance, and free-form drafts require creator review. Quiet completed days can use deterministic wording without an API request. A failed narration can display “The Chronicle for this day was lost.” while preserving the technical record and continuing the simulation.

9. **Enabled and tested paid narration.** The configured narrator is `gpt-6.3-astra` with maximum reasoning effort, through a server-side Responses API call. The API key is held in GitHub Actions secrets. Request-size limits, a conservative $1 per-request estimate, a $31 monthly estimate ceiling and durable reservations constrain spending. The first paid Day Zero preview failed to produce a usable draft; its original cause was not retained. One explicitly bounded diagnostic retry succeeded. Both attempts remain recorded. Their reservations total $1.588576; this is an estimate, not a statement of actual billing. Neither preview changed the world or became accepted literary history. The [failed test](https://github.com/mcrombie/clio/actions/runs/50173199874) and [successful retry](https://github.com/mcrombie/clio/actions/runs/50174636680) remain available for inspection.

10. **Established the literary voice and wrote Day Zero by hand.** After testing the API, we developed manual alternatives and selected an expansive creation account combined with an unmeasured beginning. The prologue of the creator's *Cradle of the Empire: A Big History of Virginia* became an ongoing influence: begin with the wider setting, describe matter and geography clearly, and let life arrive after the world has been established. The First Planting became a short closing paragraph. The creator also requested Hindu philosophical and mythic inspiration for infinity gathered into a moment. That influence was added to the draft and the [Chronicler skill](../skills/clio-chronicler/SKILL.md), while retaining Clio's own names and chronology.

The working literary account is titled **The Making of a World**. Its 153-word draft is stored in [examples/day-zero-prose.json](../examples/day-zero-prose.json). The final time passage at this checkpoint reads:

> This beginning is called Day Zero. Within that single name lay the making of the world and its unmeasured stillness, as though a boundless ocean had been gathered into a drop. Whole ages might pass within the moment and leave its depths unspent. What the Chronicle records as a beginning could hold an infinity, before time was divided into days.

The scale draws on Puranic treatments of cosmic time, described in [McComas Taylor's introduction to the *Vishnu Purana*](https://press-files.anu.edu.au/downloads/press/n8264/html/introduction.xhtml?page=5). The ocean gathered into a drop is original imagery for Clio. It expresses a literary possibility, without assigning a duration to simulation turns. The draft's heat, stone formation and rising islands are proposed founding lore, not newly implemented physical processes.

Day Zero is explicitly listed as manually authored in [data/narration-editorial.json](../data/narration-editorial.json). This blocks further paid Day Zero generation and prevents a missing automatic account from producing a false failure notice. The live page shows **Awaiting the author**. The handwritten passage remains noncanonical and is available in the free local preview generated by `npm run narrate -- --preview`. It has not been inserted into [LITERARY_CHRONICLE.md](../LITERARY_CHRONICLE.md).

Verification through this checkpoint included **84 passing tests**, successful type checking and production builds, literary-record validation, and a successful [main deployment](https://github.com/mcrombie/clio/actions/runs/50183507698). The deployed HTML, CSS and JavaScript on both GitHub Pages and Cromblog matched the tested build. The latest prose and skill changes made no API request and left the world, technical Chronicle, accepted literary file and saved paid-preview attempts unchanged. These results establish the deployed implementation; they do not establish that tomorrow's scheduled run has occurred.

Selected milestones are preserved in Git:

| Commit | Milestone |
| --- | --- |
| `7ead29f` | Preserved the C# working game and review |
| `0fa85df` | Created the TypeScript Day Zero world |
| `45f7167` | Added file explanations and documented the local layout |
| `b4f6780` | Established New York calendar-day Chronicle entries |
| `a18c5ff` | Added the First Forest and canonical-history safeguards |
| `4096495` / `ca17ff0` | Recorded Turn 1 and activated daily turns |
| `af17433` / `39440fb` | Added paired literary history and the lost-account fallback |
| `41663b8` | Recorded the successful flagship API preview |
| `94d62e8` / `b9c0be8` | Adopted the book's voice, reserved manual Day Zero and added the infinity image |

The next checks are:

1. **Verify the first unattended run on December 18.** With no further manual intervention, expect Turn 2, one automatic turn in total, and either one or two forest tiles. Day Zero should close with turns 0 → 1; Day One should record turns 1 → 2. Inspect the Action, saved files and deployed page together. A lack of growth is not a failure.
2. **Verify that retries preserve the result.** A later check on the same date should not add another automatic turn or reroll its outcome. If publication fails after the world is saved, retry publication while preserving that saved history.
3. **Publish the reviewed manual Day Zero account after closure.** The handwritten JSON currently feeds the preview. It still needs a canonical manual-entry path with the completed day's source references and authorship recorded; the existing `--accept` command accepts saved completed-day drafts and does not directly import this JSON. Preserve the paid previews as historical test evidence.
4. **Observe narration of a later completed day.** Day Zero's manual policy intentionally skips its automatic API call. Day One becomes eligible for its literary account after Day One closes, using either quiet-day wording or a reviewable API draft according to its actual events. The ordinary paid narration and failure behavior still need observation in unattended use.

The remaining work is therefore to verify the daily cycle and publish the founding prose. Later simulation features can build on that verified foundation. The current implementation ends with land, ocean and forest growth; more complex life and environmental systems remain future work. Maintained operational details live in the [README](../README.md) and [Chronicler guide](CHRONICLER.md).
