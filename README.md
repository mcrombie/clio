# Clio

**The universe begins with three islands and silence.**

Clio is a persistent world simulation and a personal computer science learning project. Its creator establishes the initial conditions and laws, then lets time pass. Complexity should grow alongside the creator's understanding of the code.

On Day Zero, December 17, 2026, the **First God** created a lifeless ocean world with three small islands. At Turn 1, the First God planted the **First Forest**. Later turns can expand it onto neighboring land. Simple tectonics lets rigid plates carry islands and seafloor. The creator's December 25 enlargement joins the original plates into a Western Plate and adds a barren island on an Eastern Plate. There is no weather, death, animal life, economy, civilization or autonomous agent.

The approved launch recorded **Turn 1, with one forest tile**, on December 17, 2026. The first automatic run recorded **Turn 2 on December 18**, with no forest expansion. The creator's title is a correction to founding lore, not an additional simulated event.

Chronicle days follow **America/New_York**: December 18 is Day 1, regardless of how many turns ran on December 17. One entry collects each day's recorded turns, including days with zero turns.

The literary Day Zero is the creator's published prologue, with no fixed fictional duration. It gives creation its own space before a short planting passage. The creator's *Cradle of the Empire* prologue is an ongoing influence on the Chronicler's material description, historical scale and pacing. Day Zero is excluded from API narration; later completed days publish automatically after validation, using **GPT-6.3 Astra at maximum reasoning** for eligible eventful days and free deterministic wording for quiet days. No daily approval is required. See [the Chronicler guide](docs/CHRONICLER.md) for publication, authorship and spending limits.

The [Day Zero summary report](docs/DAY_ZERO_REPORT_2026-12-17.md) records the December 17 development work, deployment evidence, literary decisions and checks still pending before the first overnight run.

This replaces the old desktop game. The public name remains **Clio**. `main` is the canonical published timeline; develop changes on a feature branch and review them before merging. The First Planting, live publication and one automatic turn per New York day were explicitly approved for this launch.

## The Iron Man principle

Clio has one continuous canonical timeline. The First God may establish laws or intervene, but valid consequences belong to the world. Unfavorable outcomes, future disasters or extinction are not reasons to restore a save or reroll randomness. If a future epoch needs a new founding, preserve the old history and record the transition explicitly. There is no reset or reroll command.

Experiments explore copies and never become canonical history. A failed write or interrupted Action is a technical failure, not a simulated disaster. Recovery must preserve the last successfully committed canonical state and any successfully saved outcomes; it must never silently select an older, more favorable world. If recovery would change committed events, stop for explicit review.

The CLI checks continuity against Git, verifies forward outcomes with the saved RNG, requires an expected current turn for manual batches, and requires a successful world save to be committed before another canonical command. It also checks its committed parent, including explicit plate activation, expansion and elevation activation. These are safeguards against accidents, not a claim that Git or editable files are immutable. Deliberately rewriting Git history or bypassing the CLI is outside their protection.

## Read the code in this order

| File | Responsibility |
| --- | --- |
| [data/world.json](data/world.json) | Authoritative geography, forest coordinates, RNG, counters and calendar/activation settings. |
| [src/world.ts](src/world.ts) | World/event types, input validation, chosen planting tile, and explicit Day Zero migration. |
| [src/worldcraft.ts](src/worldcraft.ts) | `countIslands(world)`, using recursive DFS and a visited `Set`. |
| [src/random.ts](src/random.ts) | Deterministic xorshift32 draws from persisted state. |
| [src/forest.ts](src/forest.ts) | Cardinal growth frontier, 10% growth chance and candidate selection. |
| [src/tectonics.ts](src/tectonics.ts) | Plate activation, seafloor ownership, slow simultaneous movement and collision rules. |
| [src/world-expansion.ts](src/world-expansion.ts) | One-time creator intervention: double both dimensions, consolidate the western plates and add a separate barren eastern island. |
| [src/surface.ts](src/surface.ts), [src/globe.ts](src/globe.ts) | Shared longitude/pole geometry, prospective globe activation and collision-driven reversals. |
| [src/plate-cycle.ts](src/plate-cycle.ts) | Prospective collision cycle, encounter/step counts and recorded direction changes. |
| [src/elevation.ts](src/elevation.ts) | Prospective height activation and collision-boundary uplift. |
| [src/history.ts](src/history.ts), [src/history-view.ts](src/history-view.ts) | Read-only map projections, history slider and elevation rendering. |
| [src/simulation.ts](src/simulation.ts) | Copied per-turn advancement, separate biological/plate events and scheduled catch-up. |
| [src/technical-chronicle.ts](src/technical-chronicle.ts) | Daily totals, forest and plate records, historical map replay and preserved authored text. |
| [scripts/canonical.ts](scripts/canonical.ts) | Compare committed history and verify continued outcomes without accepting rewinds or rerolls. |
| [scripts/advance.ts](scripts/advance.ts) | Intentional canonical commands, lock, validation and paired saving. |
| [scripts/experiment.ts](scripts/experiment.ts) | Read a copy, optionally use an independent seed, and print results without saving. |
| [src/main.ts](src/main.ts) | Read the published pair; show calendar day, islands, forest coverage and five daily entries. |
| [src/plate-view.ts](src/plate-view.ts) | Read-only plate boundaries, direction arrows and movement progress. |
| [index.html](index.html), [style.css](style.css) | Plain page structure and responsive styling. |
| [CHRONICLE.md](CHRONICLE.md) | The history of the simulated world. Git separately records software development. |
| [.github/workflows/advance.yml](.github/workflows/advance.yml) | Development checks; main-only history/Pages publication after review, with separate opt-in automatic turns. |
| [tests/world.test.ts](tests/world.test.ts), [tests/forest.test.ts](tests/forest.test.ts), [tests/persistence.test.ts](tests/persistence.test.ts) | Node tests for DFS, life, RNG, calendar boundaries, experiments, files, committed history and CLI behavior. |
| [tests/tectonics.test.ts](tests/tectonics.test.ts) | Simultaneous movement, collisions, activation, daily retries and literary source compatibility. |
| [tests/expansion.test.ts](tests/expansion.test.ts) | Expansion conservation, historical sources, new plate movement, canonical saves and daily retries. |
| [tests/globe.test.ts](tests/globe.test.ts) | Seam and polar neighbors, preserved terrain, repeated far-side collisions, historical sources and daily retries. |
| [tests/plate-cycle.test.ts](tests/plate-cycle.test.ts) | Full-cycle replay, delayed movement, edge return, immutable directions, narration and daily retries. |
| [tests/history-elevation.test.ts](tests/history-elevation.test.ts) | Historical checkpoints, height transport and caps, canonical activation, old prose preservation and the next daily run. |

`vite.config.ts` uses relative asset paths so the output works under GitHub Pages' `/clio/` path. `tsconfig.json` enables strict type checking. `package-lock.json` fixes dependency versions. There are no runtime packages or extra testing frameworks: the development dependencies are Vite, TypeScript and Node's type definitions.

## The saved world

The founding grid is **14 rows × 24 columns**, or 336 cells. Version 4 doubles both dimensions to **28 rows × 48 columns**, or 1,344 cells. `grid[row][column]` is `0` for water and `1` for land. The founding outer edge is ocean. Versions 2 through 6 have closed boundaries. Version 7 joins the east/west edges and supplies separate polar neighbors, while retaining the same finite map and all earlier snapshots.

An array makes indexed cell access and neighbor traversal easy to see. There is no procedural generation, sparse-world abstraction or hidden terrain system.

The other fields are:

| Field | Meaning |
| --- | --- |
| `version` | `2` for fixed geography; `3` after plate activation; `4` after world expansion; `5` after elevation activation; `6` after collision-cycle activation; `7` after globe activation. These interventions add no turns. |
| `createdAt` | Preserved founding timestamp, `2026-12-17T00:00:00.000Z`; it is no longer an automatic-turn anchor. |
| `turn` | Total simulation turns, including manual and automatic advancement. Initially `0`. |
| `scheduledTurns` | Turns applied by the optional `--scheduled` command. Initially `0`; manual batches and Chronicle refreshes leave it alone. |
| `lastAdvancedAt` | UTC timestamp of the last successful saved advancement, or `null` at Day Zero. Chronicle refreshes do not change it. |
| `calendar.dayZero` | Founding calendar date, `2026-12-17`. |
| `calendar.timeZone` | Midnight boundary, `America/New_York`, including daylight-saving changes. |
| `forest` | Array of `[row, column]` land coordinates, in order of occupation. Empty at Turn 0. |
| `rng.seed`, `rng.state` | Original seed and current nonzero 32-bit xorshift state. Both begin at `20261217`; the state continues across saves. |
| `automationStartedAt` | `null` until explicitly activated; one automatic turn is due at each New York midnight after its local date. |
| `tectonics` | Versions 3 through 7: model, original activation time, exact version-2 `origin`, current plates, cell `owners`, movement `progress` and `lastStep` outcomes. |
| `expansion` | Versions 4 through 7: intervention timestamp and complete version-3 `before` snapshot. Past geography, plate definitions and literary sources remain recoverable. |
| `elevation` | Versions 5 through 7: `boundary-uplift-v1`, activation timestamp, exact version-4 `before` snapshot and `heights` grid (0 water, 1 lowland, 2 hills, 3 mountains). |
| `cycle` | Versions 6 and 7: bounded-cycle model, activation timestamp, exact version-5 `before`, phase, counters and last direction change. Frozen as history once globe rules replace it. |
| `globe` | Version 7: surface model, activation timestamp, exact version-6 `before`, collision counter and last heading reversal. |

Counters must remain nonnegative safe integers. Validation rejects malformed dates, grids, RNG state, duplicate forest cells, forest on water, and inconsistent counters. The preserved founding map must have three islands; the current island count can change when moving land joins or separates. The saved pair must have consecutive Chronicle dates, matching totals and exactly the recorded planting, growth and plate history. Plate movement conserves land: 19 cells before the creator's expansion, 38 afterward.

The explicit `npm run advance -- --migrate` command upgrades an untouched version-1 Day Zero to version 2, preserving its map, founding date and counters. It adds `forest: []`, the fixed seed/state and a null activation anchor. An advanced legacy world or unexpected preexisting life/RNG data requires review; the migration does not invent earlier biology or reset anything. Repeating migration on versions 2 through 7 preserves saved state. Plate activation, expansion, elevation, the collision cycle and globe wrapping have separate activation commands.

## Simple plate tectonics

The original `rigid-plates-v1` layout assigns each founding island to its own plate, then assigns every ocean cell to the nearest island by cardinal distance. Ties go to the lower plate number. Before expansion, Plate 1 carries the northwestern island east, Plate 2 carries the eastern island west, and Plate 3 carries the southern island north. Directions stay fixed until the explicit activation of the collision cycle described below.

Every turn adds one twentieth of a square of movement. On the twentieth turn, all plates propose a one-cell step **before forest growth**. Integer progress survives saves; manual and automatic turns follow the same rule. An ordinary page view, build or Chronicle refresh adds no movement. At one automatic turn per day, twenty days produce one attempted step; additional manual turns can bring it sooner.

All land destinations are checked together. Overlapping land or a direct swap blocks both plates; a land cell leaving the map blocks its entire plate. Blocking is repeated until no cancelled move obstructs another proposal. A blocked attempt consumes that twenty-turn interval and retries after another twenty turns. Land and forests are never erased, merged into one cell or left behind. Adjacent islands can become one connected landmass, allowing the existing growth rule to cross the contact.

The ocean boundary rule is deliberately simple: land wins a land/ocean overlap, ocean/ocean overlaps choose the lower plate ID, and exposed gaps become water belonging to the nearest surviving crust cell (again breaking ties by plate ID). Ocean crust can leave the bounded map. Before globe activation there is no wrapping. Neither model includes subduction or erosion. Version 5 adds the separate collision-uplift rule described below. Plate motion never creates dry land. This is a discrete rigid-plate model, not a physical Earth simulation. Before collision-cycle activation, geography may remain still once collisions or edges block every plate.

The map starts with plate details hidden. “Show plates and movement” toggles colored boundaries, numbered arrows, movement cards and plate tooltips together. The checkbox changes only the view. Technical `Tectonics:` records distinguish moves from blocked attempts; forest transport is never a growth event.

### The December 25 enlargement

The creator authorized a 48-column by 28-row board and two separate 19-cell islands. The existing fully forested island keeps its exact coordinates; its three plates become the east-moving Western Plate. A differently shaped barren island occupies rows 2–8, columns 33–37, on the west-moving Eastern Plate. Ocean belongs to the nearest island, with equal distances assigned to the Western Plate. Both plates follow the same movement and collision rules.

The one-time command is `npm run advance -- --expand-world --expect-turn <current turn>`. It preserves every turn counter, the RNG, the existing forest, the complete preceding snapshot, and progress toward the next 20-turn movement step. New plates have no prior step results. A `World expanded:` record identifies the creator intervention in its actual calendar day. Commit the resulting world and Chronicle together before another canonical command. Normal scheduled runs cannot trigger an expansion, repeat it or reset the movement clock.

Activation uses `npm run advance -- --activate-tectonics --expect-turn <current turn>` against a committed version-2 world. It saves version 3 and a dated `Tectonics activated:` line, retaining the complete prior snapshot as `tectonics.origin`. It adds no turns, changes no RNG or daily schedule, and rejects reactivation. Commit that result before any further advancement. Earlier turns still replay under the fixed-map rules, and earlier published prose retains its original source fingerprints.

## The collision cycle

Version 6 adds the bounded `collision-cycle-v1` for the existing Western and Eastern Plates. Enable it once with `npm run advance -- --activate-plate-cycle --expect-turn <current turn>`, then commit the saved world and Chronicle before any further advancement. Activation preserves the exact version-5 world, movement progress, forest, heights, counters and RNG. It adds no turns and begins with zero counted encounters; old collisions are never reinterpreted.

The pair starts converging. Each real movement step blocked by collision on both plates counts once, provided their land touches cardinally. Three consecutive qualifying steps reverse both directions. Ordinary turns leave that count alone; a different movement-step result resets it. The pair then moves outward for ten successful steps before turning inward. If either landmass reaches its outward map edge, the pair turns inward sooner. A map-edge block also ends the outward phase. The current map is large enough for the full ten-step excursion.

Direction changes happen after movement and uplift, before forest growth. They do not move land again on that turn: new directions apply at the next 20-turn plate step. The same two plates and all their land, forest and elevation remain present throughout separation and reunion. Mountains remain mountains; no internal plate splitting, erosion or new random process is introduced. With one automatic turn per day, this cycle takes many real days; manual advancement is a separate explicit action.

`Plate cycle activated:` records the new law. `Plate directions:` records every reversal, reason and old/new direction. Cycle-era plate outcomes also retain the direction actually attempted, even if that step ends in a reversal. Historical frames and literary sources therefore remain stable through later changes. Turning on the plate overlay reveals the phase, encounter/step count, next movement turn and last reversal; the overlay remains off by default. The history menu includes direction changes even when the map does not move.

## Globe wrapping

Version 7 enables `globe-wrap-v1` once with `npm run advance -- --activate-globe --expect-turn <current turn>`. Commit the world and Chronicle together before another canonical command. Activation saves the exact version-6 predecessor and preserves all existing fields, land, forests, heights, headings, movement progress, scheduling and RNG. The old `cycle` state remains frozen as historical evidence. The new collision counter begins at zero; no simulation turns are added.

Longitude repeats: a western step from column 0 arrives at column 47, and an eastern step from column 47 arrives at column 0. Forest and heights travel with their land. One island can appear on both edges of the flat map. Island counting, forest growth, uplift, ownership distances and displayed plate boundaries all use the same surface neighbors.

North and south are distinct poles, not paired opposite edges. The grid represents cell centers. A neighbor beyond the northernmost row folds onto that same row half a circumference away; the southernmost row behaves independently. On the 48-column board, that is a 24-column longitude shift. This is a coarse globe-connectivity model: it does not model latitude-dependent distances, equal-area cells, Earth's flattening, or general rigid rotations over a pole. The current plates keep their east/west axes; unsupported meridional plate motion is rejected rather than losing or folding land into itself.

The pair now travels until three consecutive actual collision-blocked pair steps reverse both headings. Successful steps reset that counter; ordinary turns leave it alone. There is no edge or ten-step reversal. A simultaneous shared-target conflict counts even when the land is separated by the last water square, preventing a grid-induced stalemate. Uplift still requires actual cardinal land contact, including surface seams and polar neighbors. Reversing headings adds no movement; the new headings apply at the next 20-turn plate step.

`Globe activated:` records the new law. `Globe directions:` records each later reversal. Movement records say how many land cells crossed the longitude seam when it happens. The viewer explains the joined edges, retains the optional plate overlay, and includes activation, seam crossings and reversals in recorded history. Earlier turns replay with their original bounded geometry. Literary source packets retain each day's own surface and heading history.

## History and elevation

The history slider shows every recorded turn, starting at Turn 0. Same-turn creator interventions have separate positions: plate activation, world expansion, elevation activation, collision-cycle activation and globe activation. Previous/Next controls, keyboard arrow keys, a recorded-change menu and Latest navigate the verified pictures. The map, viewed turn, island count and forest count follow the selection; the calendar and daily-run status remain current. Plate details stay hidden until toggled on and retain that choice while scrubbing.

`readChronicle(world, text, true)` builds display projections during its existing replay and returns them only after the complete record validates. Frames contain terrain, forest and visible plate state, without RNG or save metadata. No browsing action simulates a future turn, writes files or calls the narrator. Old maps retain their original dimensions and rules. Memory grows with the recorded turn count and board area; this suits the current small history, with on-demand snapshots a possible later optimization.

Enable the new law once with `npm run advance -- --activate-elevation --expect-turn <current turn>`, against a committed version-4 world. Save and commit its world/Chronicle pair before advancing again. Every existing land cell starts as lowland, water stays at zero, and the exact preceding world is retained. Activation changes no turn, forest, RNG, schedule or movement progress, and does not reinterpret earlier collisions.

After an actual blocked plate step, each land cell that touches land on a different collision-blocked plate rises one level: lowland → hills → mountains. Cardinal contact is required; diagonal contact, an ocean gap, a map-edge block, a successful move or a turn without a plate step adds no elevation. A cell rises at most once per step even if several neighbors touch it. Heights cap at mountains and travel with land. They do not change coastlines, create land, suppress forest growth or delete forest. This is a deliberately simple ordinal model, with no physical height units, erosion, volcanism or climate.

The technical record stores the activation and every raised coordinate with its old/new height. A turn runs plate movement, uplift, any enabled cycle update, then normal forest growth. Literary packets can describe only supported elevation. The map uses tan lowlands, ochre hills and gray mountains, with symbols and a separate green forest overlay so both terrain and forest remain visible.

## How DFS counts islands

Treat every land cell as a graph vertex. A vertex connects to land directly above, below, left and right. Diagonal cells are not connected. After globe activation, cardinal neighbors also include the longitude seam and the separate polar folds described above.

`countIslands` scans the grid row by row. On finding land whose coordinate is absent from `visited`, it increments the island count and calls the nested `dfs` function. For example, the starting world's first land cell is `grid[2][3]`.

DFS first stops if the coordinate is outside the grid, water, or already visited. Otherwise it adds a string such as `"2,3"` to the `Set`, then recursively explores four neighbors. Marking a cell **before** exploring its neighbors prevents cycles from revisiting it forever. When those calls return, the whole connected island is marked. The outer scan can then find the next island.

The `Set` remembers visited coordinates without changing the geography. Its keys include a comma so `(1, 23)` and `(12, 3)` are distinct. A new set is created for each analysis.

For a grid of R rows and C columns, time is **O(R × C)** with average constant-time set operations: each cell is scanned once and each land cell explores four neighbors. Extra space is **O(R × C)** in the worst case for the set and recursive call stack. Recursion is appropriate for this tiny grid; a much larger connected landmass could overflow JavaScript's stack and would need a later, explicitly reviewed change.

## The First Forest and its frontier

The deliberate planting tile is **row 3, column 3**, zero-based: the fourth row and fourth column, inside the northwestern island. It is land with four land neighbors. Turn 1 occupies only that tile and draws no random numbers. Because the turn advances monotonically, restarting or continuing a batch cannot plant it again.

For each subsequent turn, `forestFrontier()` builds a set of occupied coordinates, then examines the four neighbors of each forest tile. A neighbor becomes a candidate only when it is land and has not already been seen. Adding its coordinate key immediately prevents two forest tiles from offering the same candidate twice. Candidates have stable discovery order: forest insertion order, then up, down, left, right. The saved coordinate array preserves this order between runs.

If the frontier is nonempty, one random draw gives a **10% chance** of expansion. On success, a second draw selects one frontier cell, which is appended to the forest and recorded as a natural event. On failure, only RNG state changes. A full frontier-free island draws no randomness. No cell dies, and water or diagonal-only contact cannot connect the forest to another island. The founding northwestern island has eight cells and filled at Turn 102. Plate movement can later bring other land into contact, creating a new growth frontier.

The frontier is the boundary of an occupied graph region. DFS explores an entire connected region; this process instead adds one randomly chosen boundary vertex. It needs neither a DFS call nor a BFS queue. For F occupied cells, constructing the frontier uses **O(F) time and O(F) temporary space** with average constant-time Set operations. A plate step also compares land destinations and fills gaps from the surviving grid; its worst-case work is quadratic in grid cells. The expanded board has 1,344 cells. Every intermediate turn is processed, even after saturation; extremely large experiments can take a long time.

## Reproducible randomness

`random.ts` uses **xorshift32**: XOR the saved 32-bit word with shifts left 13, unsigned right 17 and left 5; store the unsigned result and divide it by 2³² for a value in `[0, 1)`. Zero is excluded because it would remain zero forever. This small noncryptographic generator follows the standard [13/17/5 construction](https://excamera.com/sphinx/article-xorshift.html).

The founding seed **20261217** is fixed once, before any biological outcome. Each eligible growth turn consumes one draw for its chance and, only on success, a second draw for selection, even when just one candidate exists. Planting and saturated turns consume none. The precise draw order and stable frontier order make one 1,000-turn batch identical to 1,000 one-turn calls. Saves retain `rng.state`; loading never reseeds it. Changing the generator, probability or traversal order changes future rules and requires review, not a reroll of existing history.

## Three different kinds of time

1. **Real-world calendar days** follow New York midnight. December 17, 2026 is Day Zero; December 18 is Day 1. Operational timestamps are stored in UTC. A daylight-saving day can be 23 or 25 hours long.
2. **Simulation time** is the abstract `turn` counter. A turn does not mean a fictional day or year.
3. **Development history** is the repository's Git history. A code commit is not automatically an event in the universe.

`advanceWorld(world, turns)` copies the input and processes each intermediate turn. Version 2 returns `{ world, events }`; versions 3 through 7 also return `plateEvents`, versions 5 through 7 return `elevationEvents`, versions 6 and 7 return `cycleEvents`, and version 7 returns `globeEvents` (with the retired cycle stream empty). Movement, uplift and the cycle update precede growth. It never writes files or mutates its input. The CLI adds operational timestamps and scheduling counters; experiments use the same simulation without canonical saving.

The CLI adds operational bookkeeping to **one Chronicle entry per calendar day**. Multiple batches add to the same entry's manual/automatic totals and overall turn range. For example, 1,000 turns and then 20 more on Day Zero produce one entry covering turns 0 → 1,020. A batch belongs to the date when it is actually saved. No turns are moved into earlier quiet days.

Today's entry is **In progress**. The first refresh after midnight marks it **Complete** and creates the new day's entry, even if no turns ran. Missed dates are filled with zero turns. The updater owns the `Status:`, `Turns:`, `Summary:` and `Turn:` lines and appends actual `Event:` records. Once a past entry is complete it is not regenerated. Authored paragraphs and existing event wording are preserved; append new lore instead of replacing committed history.

The First Planting is labeled **creator intervention**; expansion is **natural growth**; ordinary turns appear in the daily totals. Each successful event stores its exact turn and coordinate in one readable line, for example the predetermined planting:

```text
Event: creator intervention; turn 1; cell (3, 3). The First Planting: the First God planted the First Forest. Life entered the world for the first time.
```

Growth turns are recorded only when produced by the RNG, never assigned in advance. Daily summaries count expansions and plate outcomes. Validation replays the original map, plate movements and biological events in turn order, checking that every growth cell was eligible on that turn's map. Plate motion and growth can share a turn. No AI-written text controls this replay.

## Run locally

Use **Node.js 24.12 or newer**; Node 24 is selected by `.nvmrc` and the workflow. Node runs this small subset of TypeScript directly; TypeScript's compiler separately checks types.

```sh
npm ci
npm test
npm run dev
```

Open the URL printed by Vite. For the production build:

```sh
npm run build
npm run preview
```

`npm run build` type-checks and validates the saved pair and its committed continuity, then creates `dist/`. `npm run check` runs only those checks. Canonical checks require a Git checkout; tests use disposable worlds and temporary Git repositories. Neither tests nor builds advance the authoritative world. The page reads persisted data only: blue water, tan bare land, green forest, with the turn, island/forest counts, New York day, last advancement and recent history.

## Run an isolated experiment

```sh
npm run experiment -- 1000 --seed 42
```

This reads the canonical pair, copies the world, replaces only the copy's seed/state when `--seed` is supplied, and prints JSON: starting/resulting turn, seed, forest tiles, total land, coverage percentage and actual events. Without `--seed`, it continues a copy of the current canonical random sequence. Identical input and seed produce identical results. The script has no save, commit or deployment path. It cannot write either canonical file and offers no command to promote a favorable experiment into the world.

## Review and approve Turn 1

The First Planting has been approved and recorded. The following documents that one-time procedure; do not repeat it or reset the world to replay it. For future changes, review `clio-v2`, run tests/builds and try isolated experiments before intentional canonical advancement.

The approved planting used a clean development checkout before launch. Future canonical operations must use a clean, current `main` checkout to include the latest scheduled history:

```sh
git pull --ff-only
npm run check
npm run advance -- 1 --expect-turn 0
npm test
npm run build
git diff -- data/world.json CHRONICLE.md
git add data/world.json CHRONICLE.md
git commit -m "Record the First Planting at Turn 1"
git push origin clio-v2
```

Verify turn `1`, forest `[[3,3]]`, unchanged RNG state, and exactly one creator-intervention event in the day's Chronicle. No spread occurs on that turn. If anything fails, inspect the files and latest remote commit before retrying; preserve any saved result. Repeating `--expect-turn 0` after success is rejected. Later intentional batches must supply the actual current turn, for example `npm run advance -- 1000 --expect-turn 1` after a committed Turn 1. Commit each successful world/Chronicle pair before starting another canonical batch.

**Actions → Clio → Run workflow** on `main` accepts an intentional turn count and the actual `expected_turn`, or `turns: 0` for history-only maintenance. The old `turns: 1`, `expected_turn: 0` planting request is now stale and will be rejected. Dispatch on `clio-v2` only tests/builds and cannot advance or publish the world.

## Daily Chronicle refreshes

```sh
npm run chronicle
```

This updates daily entries without adding turns or rewriting `world.json`. Repeating it within the same day leaves both saved files byte-for-byte unchanged. Advancing turns also refreshes the daily entry, so manual work is included immediately when saved and published.

The primary GitHub check is scheduled for **12:07 a.m. America/New_York**, with retries at **17 minutes past every UTC hour**. With automatic turns enabled, a check runs the daily turn if one is owed and updates its Chronicle entry. Once that day's turn is recorded, further checks only maintain history and retry publication. New York midnight controls the date, including daylight-saving changes. GitHub can delay or miss jobs; this is a daily record with catch-up, not an exact-midnight service guarantee.

## Automatic daily advancement

`npm run advance -- --scheduled` uses the same forest process. The committed activation anchor is on December 17, 2026 and **`CLIO_AUTOMATIC_TURNS=enabled`** authorizes scheduled execution. Development time before activation does not accumulate a backlog. No automatic turn is owed on the activation date itself.

The approved one-time setup used `npm run advance -- --activate-schedule --expect-turn 1`, committed its current UTC timestamp, and enabled the GitHub repository variable. It added no turns, changed no founding date and did not reseed. Do not backdate or reset the anchor; the command rejects reactivation.

```text
expected scheduled turns = max(0, New York calendar date(now) - New York calendar date(automationStartedAt))
pending turns = max(0, expected scheduled turns - scheduledTurns)
```

Only an automatic batch increments `scheduledTurns`. Manual turns leave it alone. Three missed calendar dates after activation owe three simulated turns, processed in order with the saved RNG and recorded on the actual catch-up date. A duplicate execution owes none, so it repeats neither planting nor growth outcomes. Chronicle maintenance remains separate: with the variable unset, the hourly workflow only refreshes daily entries. Removing the variable pauses execution but retains its anchor, so re-enabling it catches up the pause; changing that policy needs explicit review.

For this launch, Turn 1 is the approved manual planting on December 17 (Day Zero). Activating on that date makes Turn 2 due at New York midnight on December 18 (Day 1), even though fewer than 24 hours have elapsed. Only that one automatic iteration is owed on December 18. It may grow the forest or leave coverage unchanged; either outcome is valid. The date, turn counter and Chronicle establish whether the iteration ran.

To check tomorrow morning, refresh the live page and look for **Day 1, Turn 2**, and a December 18 Chronicle entry with one automatic turn. Forest coverage need not increase. The page's **Daily turn** field warns when the published snapshot still owes a turn. Follow **Check daily run status** for the workflow result, step logs and summary. A failed publication can be retried with `turns: 0`; selecting `check_daily_turn: true` runs the same idempotent due-turn check. Neither retry adds another turn after the day's turn is saved.

## Publish after review

The **Chronicler enhancement and paid narration were approved on December 17, 2026**, followed by **automatic literary publication on December 18**. Paid requests require the `OPENAI_API_KEY` repository secret and enabled narrator flag, within the documented spending limits. Failed narration displays “The Chronicle for this day was lost.” beside the unchanged technical record. The existing daily simulation remains independent. See [the Chronicler guide](docs/CHRONICLER.md) for publication, record format, author attribution, cost controls and activation steps.

Clio's main-branch workflow publishes `dist/` to GitHub Pages. Cromblog proxies
`/clio/:path*` to that publication, keeping the live address
`https://www.mcrombie.com/clio/index.html`. Its entry HTML is not cached by
Cromblog; hashed assets keep their normal cache policy. Do not copy a static
snapshot into Cromblog's `public/clio/`, where it would shadow the live route.
Each successful Clio deployment appears there without another Cromblog build.
The displayed calendar-day number uses the visitor's current clock with New York
calendar rules; it does not imply that a newer Chronicle snapshot was published.

Publication and the daily schedule are approved on `main`. `clio-v2` remains unable to advance or publish through Actions. GitHub runs scheduled workflows only from the default branch. The first actual midnight rollover still needs observation on December 18; fixture tests do not prove a future scheduled run occurred.

Deployment configuration and checks:

1. In **Settings → Pages**, choose **GitHub Actions** as the build/deployment source.
2. Ensure Actions is enabled and the repository permits the official actions used in the workflow. The publishing job requests `contents: write`, `pages: write` and `id-token: write`. No personal access token is needed.
3. Ensure any branch rules permit the Actions bot to commit the two state files to `main`. If direct bot pushes are prohibited, the current workflow will fail safely; review a different persistence approach rather than bypassing protection or force-pushing.
4. Allow `main` in the `github-pages` environment's deployment rules. Required environment approvals would pause each automatic run, so configure these deliberately if unattended operation is wanted.
5. Inspect the **Clio** workflow run after the merge. A push refreshes the Chronicle and publishes without advancing turns. Check the deployment URL shown by the workflow; the expected default URL is `https://mcrombie.github.io/clio/`.
6. Dispatch with `turns: 0` and confirm successful publication with unchanged world counters. Observe an actual scheduled run, and a date rollover, before considering daily autonomous operation verified.
7. Cromblog's external rewrite must point to `https://mcrombie.github.io/clio/`. Check its HTML and asset responses after publication. No cross-repository publishing credentials are needed.

The website embeds the authoritative JSON and Markdown during each build. Every visitor sees that published snapshot, not a browser-local simulation. A successful run commits any history/state changes **before** publishing its build. Deployment runs explicitly in the same workflow because a `GITHUB_TOKEN` push does not start another push workflow. Even when history is current, the scheduled job rebuilds and republishes, allowing recovery from a previous deployment failure. Enabling publication alone does not enable automatic turns.

Relevant platform references: [Vite static deployment](https://vite.dev/guide/static-deploy), [GitHub schedule behavior](https://docs.github.com/en/actions/reference/workflows-and-actions/events-that-trigger-workflows#schedule), [token-triggered workflow behavior](https://docs.github.com/en/actions/how-tos/write-workflows/choose-when-workflows-run/trigger-a-workflow), and [custom Pages workflows](https://docs.github.com/en/pages/getting-started-with-github-pages/using-custom-workflows-with-github-pages).

## Reliability boundaries

- GitHub serializes runs for each branch, including state commits and deployment. A queued writer checks out the latest `main`. A concurrent human push can still cause a normal non-fast-forward rejection; the workflow stops and does not force-push or deploy its uncommitted candidate.
- Chronicle checks are idempotent and fill quiet dates after delays or missed runs. GitHub can disable public-repository schedules after 60 days without activity. Service availability, Actions settings and environment approvals still matter.
- Manual requests carry `expected_turn`. A repeated request after a successful commit is rejected. If deployment alone failed, retry publication with `turns: 0`; do not supply a new expected turn just to bypass the guard. Scheduled counts and saved RNG prevent duplicate catch-up outcomes.
- `.clio-advance.lock` prevents concurrent CLI writers in one checkout. It is not a lock across different computers or clones; use fresh pulls and ordinary Git conflict checks.
- Temporary files are prepared before replacement. A normal replacement failure attempts to restore the pre-operation bytes; this undoes an unsuccessful technical write, not an accepted simulation outcome. A failed rollback retains the lock. Two files cannot be replaced as one filesystem transaction, and power-loss/disk-full recovery is unverified. Pending locks or temporary files block reads/publication. Preserve the evidence, inspect the latest local and remote canonical commit, and review recovery before removing anything. Never choose an earlier successful commit because its outcome was preferable; changes to committed events require explicit review.
- Canonical checks compare the working state with `HEAD` and its available parent. Use a full, current Git checkout; shallow history limits the parent check. They cannot detect a deliberate rewind of the entire repository and remote history. Deterministic verification uses the current rules, so future law changes must be reviewed carefully without reinterpreting committed events under new laws.
- The public snapshot can lag behind saved Git state if deployment fails. After uploading, the workflow gives GitHub's artifact index ten seconds to propagate, then checks the exact upload ID with bounded retries before the Pages action's own lookup. This addresses the observed immediate “no artifacts” failure; it does not guarantee availability of GitHub's separate artifact and Pages services. `lastAdvancedAt` tracks turns, so it intentionally stays unchanged during quiet days. A later scheduled run retries publication. Refresh an already open page after publication.
- The Chronicle grows by one entry per calendar day plus biological events, plate moves and blocked attempts. It is deliberately plain Markdown. Validation replays geography and forest history; the page shows five recent days, while the full file is included in the build.

## Preserved legacy implementation

The reboot branch descends from the existing GitHub `main` history; it is not an orphan branch. The old files are removed only from the new branch's current tree.

- [Annotated tag `legacy-csharp-before-day-zero-2026-12-17`](https://github.com/mcrombie/clio/tree/legacy-csharp-before-day-zero-2026-12-17) preserves GitHub's C# release at `732bff55b85dd7f4ce94d9484f01f54ea1e340c3`.
- [Branch `legacy/csharp-working-2026-12-17`](https://github.com/mcrombie/clio/tree/legacy/csharp-working-2026-12-17) preserves the newer local C# working game, including the December review, at `7ead29fb159a527a52045cad587efa6451d41d58`, with its original commit ancestry.

The original local C# checkout is now `C:\Users\Michael\Programs\csharp\clio-legacy`; its uncommitted work and ignored builds/review artifacts are preserved. The reboot worktree is `C:\Users\Michael\Programs\typescript\clio`. The approved launch fast-forwards `main` along the preserved history; it does not force-push or erase the legacy references.

The current rules include the First Forest and simple rigid plates. Death, species, climate, ecosystems and detailed geology remain separate future discussions. The First God may create laws and intervene, but once history happens, it belongs to the world.
