# Clio

**The universe begins with three islands and silence.**

Clio is a persistent world simulation and a personal computer science learning project. Its creator establishes the initial conditions and laws, then lets time pass. Complexity should grow alongside the creator's understanding of the code.

On Day Zero, December 17, 2026, the god Cromb created a lifeless ocean world with three small islands. The geography is static. There is no weather, biology, economy, civilization or autonomous agent. The only simulated change is the turn counter.

Chronicle days follow **America/New_York**: December 18 is Day 1, regardless of how many turns ran on December 17. One entry collects each day's recorded turns, including days with zero turns.

This replaces the old desktop game. The public name remains **Clio**. The reboot is on `clio-v2`, awaiting review; it has not been merged into `main` or activated as an autonomous public world.

## Read the code in this order

| File | Responsibility |
| --- | --- |
| [data/world.json](data/world.json) | The single authoritative world state: geography, counters, calendar settings and operational timestamps. |
| [src/world.ts](src/world.ts) | The small `World` type and validation of JSON input. |
| [src/worldcraft.ts](src/worldcraft.ts) | `countIslands(world)`, using recursive DFS and a visited `Set`. |
| [src/simulation.ts](src/simulation.ts) | Pure turn advancement and calculation of outstanding scheduled turns. |
| [src/chronicle.ts](src/chronicle.ts) | New York calendar dates, daily turn totals, validation and preservation of authored story paragraphs. |
| [scripts/advance.ts](scripts/advance.ts) | CLI, file validation, local writer lock, and saving the world and daily history. |
| [src/main.ts](src/main.ts) | Show the current calendar day, published state, islands and five latest daily entries. |
| [index.html](index.html), [style.css](style.css) | Plain page structure and responsive styling. |
| [CHRONICLE.md](CHRONICLE.md) | The history of the simulated world. Git separately records software development. |
| [.github/workflows/advance.yml](.github/workflows/advance.yml) | Tests/builds on the development branch; daily history and Pages publication on `main` after review. Turns are added only by explicit manual requests. |
| [tests/world.test.ts](tests/world.test.ts), [tests/persistence.test.ts](tests/persistence.test.ts) | Algorithms, simulation, midnight/DST boundaries, quiet-day catch-up, file and CLI checks using Node's built-in test runner. |

`vite.config.ts` uses relative asset paths so the output works under GitHub Pages' `/clio/` path. `tsconfig.json` enables strict type checking. `package-lock.json` fixes dependency versions. There are no runtime packages or extra testing frameworks: the development dependencies are Vite, TypeScript and Node's type definitions.

## The saved world

The grid is an explicitly written 2D array: **14 rows × 24 columns**, or 336 cells. `grid[row][column]` is `0` for water and `1` for land. The outer edge is ocean. The grid is finite and does not wrap around.

An array makes indexed cell access and neighbor traversal easy to see. There is no procedural generation, sparse-world abstraction or hidden terrain system.

The other fields are:

| Field | Meaning |
| --- | --- |
| `version` | The JSON format version, currently `1`. |
| `createdAt` | Original UTC operational anchor: `2026-12-17T00:00:00.000Z`. The optional `--scheduled` command uses this; Chronicle dates use `calendar` instead. |
| `turn` | Total simulation turns, including manual and automatic advancement. Initially `0`. |
| `scheduledTurns` | Turns applied by the optional `--scheduled` command. Initially `0`; manual batches and Chronicle refreshes leave it alone. |
| `lastAdvancedAt` | UTC timestamp of the last successful saved advancement, or `null` at Day Zero. Chronicle refreshes do not change it. |
| `calendar.dayZero` | Founding calendar date, `2026-12-17`. |
| `calendar.timeZone` | Midnight boundary, `America/New_York`, including daylight-saving changes. |

Counters must remain nonnegative safe integers. Input validation rejects malformed dates, invalid timezones, ragged grids, unknown cell values and a scheduled count larger than the total. The CLI/build also checks that there are still three islands, Chronicle dates are consecutive, and daily turn ranges and automatic totals match the saved world.

## How DFS counts islands

Treat every land cell as a graph vertex. A vertex connects to land directly above, below, left and right. Diagonal cells are not connected.

`countIslands` scans the grid row by row. On finding land whose coordinate is absent from `visited`, it increments the island count and calls the nested `dfs` function. For example, the starting world's first land cell is `grid[2][3]`.

DFS first stops if the coordinate is outside the grid, water, or already visited. Otherwise it adds a string such as `"2,3"` to the `Set`, then recursively explores four neighbors. Marking a cell **before** exploring its neighbors prevents cycles from revisiting it forever. When those calls return, the whole connected island is marked. The outer scan can then find the next island.

The `Set` remembers visited coordinates without changing the geography. Its keys include a comma so `(1, 23)` and `(12, 3)` are distinct. A new set is created for each analysis.

For a grid of R rows and C columns, time is **O(R × C)** with average constant-time set operations: each cell is scanned once and each land cell explores four neighbors. Extra space is **O(R × C)** in the worst case for the set and recursive call stack. Recursion is appropriate for this tiny grid; a much larger connected landmass could overflow JavaScript's stack and would need a later, explicitly reviewed change.

## Three different kinds of time

1. **Real-world calendar days** follow New York midnight. December 17, 2026 is Day Zero; December 18 is Day 1. Operational timestamps are stored in UTC. A daylight-saving day can be 23 or 25 hours long.
2. **Simulation time** is the abstract `turn` counter. A turn does not mean a fictional day or year.
3. **Development history** is the repository's Git history. A code commit is not automatically an event in the universe.

`advanceWorld(world, 1)` or `advanceWorld(world, 1000)` returns a new world object with an increased counter. It does not mutate its input, change the grid, or run a process for each turn. With no active processes, even a large batch is O(1). Future per-turn processes would belong in this function; none are implemented now.

The CLI adds operational bookkeeping to **one Chronicle entry per calendar day**. Multiple batches add to the same entry's manual/automatic totals and overall turn range. For example, 1,000 turns and then 20 more on Day Zero produce one entry covering turns 0 → 1,020. A batch belongs to the date when it is actually saved. No turns are moved into earlier quiet days.

Today's entry is **In progress**. The first refresh after midnight marks it **Complete** and creates the new day's entry, even if no turns ran. Missed dates are filled with zero turns. The summary describes the actual static simulation: its turn total and unchanged land and ocean. Authored story paragraphs, including Cromb's creation, are preserved. The updater owns only the `Status:`, `Turns:`, `Summary:` and `Turn:` lines; keep exactly one of each per entry. Future world events will need explicit recording when those processes exist. There is no invented history or intervention command in this phase.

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

`npm run build` first type-checks the code and validates the saved world/Chronicle, then creates `dist/`. `npm run check` runs only those checks. Tests use disposable temporary worlds; they do not advance the authoritative Day Zero file.

## Advance manually

```sh
npm run advance -- 1
npm run advance -- 1000
```

These commands update **both** `data/world.json` and `CHRONICLE.md`. They use the same `advanceWorld` function as scheduled runs. The browser never modifies shared state; there is no public write button.

Before making a local advancement of the published world, pull the current `main` with `git pull --ff-only` and make sure neither saved file has unrelated edits. Inspect the result, run the checks, and commit/push the pair together:

```sh
npm test
npm run build
git diff -- data/world.json CHRONICLE.md
git add data/world.json CHRONICLE.md
git commit -m "Advance Clio manually"
git push
```

After activation, **Actions → Clio → Run workflow** on `main` is the simpler option: enter a positive integer in `turns`, or leave `0` to refresh history without advancing. The workflow validates, saves and deploys. Dispatch on another branch only checks the proposed code and cannot change or publish the shared world.

## Daily Chronicle refreshes

```sh
npm run chronicle
```

This updates daily entries without adding turns or rewriting `world.json`. Repeating it within the same day leaves both saved files byte-for-byte unchanged. Advancing turns also refreshes the daily entry, so manual work is included immediately when saved and published.

After activation, GitHub checks at **17 minutes past every UTC hour**. The schedule runs this Chronicle-only command; **automatic turn iteration is off**. New York midnight controls the date regardless of when a job starts. An hourly check normally creates the next entry shortly after midnight, but GitHub can delay or miss jobs. The next successful check fills missing dates and retries publication. This is a daily record with catch-up, not an exact-midnight service guarantee.

## Optional elapsed-time advancement

The original `npm run advance -- --scheduled` command remains available for explicit use. **The workflow does not call it.** It adds one turn for each complete 24-hour interval since `createdAt`, separately from the Chronicle's local calendar:

```text
expected scheduled turns = floor((now - createdAt) / 24 hours)
pending turns = max(0, expected scheduled turns - scheduledTurns)
```

Only this optional automatic batch increments `scheduledTurns`. A manual advance to turn 1,000 leaves `scheduledTurns = 0`. Running the command three elapsed days after founding adds three turns: total 1,003 and scheduled 3. Those three turns are recorded on the calendar date the command actually runs. Another invocation before the next interval adds no turns. This command changes the world when turns are due; it is not needed for daily Chronicle updates.

## Publish after review

For a static preview on Cromblog, copy the production `dist/` contents into its
`public/clio/` directory and publish Cromblog. The page is then available at
`https://www.mcrombie.com/clio/index.html`. This publishes only the saved snapshot;
it does not run the CLI, advance any turns, or activate Clio's scheduled workflow.
Later saved-world changes need another build and publication to appear there.
The displayed calendar-day number uses the visitor's current clock with New York
calendar rules; it does not imply that a newer Chronicle snapshot was published.

The scheduled and deployment mechanism is **prepared, not active on `clio-v2`**. GitHub runs scheduled workflows only from the default branch. Do not change the default branch or merge until the Day Zero code has been reviewed.

After approving the merge into `main`:

1. In **Settings → Pages**, choose **GitHub Actions** as the build/deployment source.
2. Ensure Actions is enabled and the repository permits the official actions used in the workflow. The publishing job requests `contents: write`, `pages: write` and `id-token: write`. No personal access token is needed.
3. Ensure any branch rules permit the Actions bot to commit the two state files to `main`. If direct bot pushes are prohibited, the current workflow will fail safely; review a different persistence approach rather than bypassing protection or force-pushing.
4. Allow `main` in the `github-pages` environment's deployment rules. Required environment approvals would pause each automatic run, so configure these deliberately if unattended operation is wanted.
5. Inspect the **Clio** workflow run after the merge. A push refreshes the Chronicle and publishes without advancing turns. Check the deployment URL shown by the workflow; the expected default URL is `https://mcrombie.github.io/clio/`.
6. Dispatch with `turns: 0` and confirm successful publication with unchanged world counters. Observe an actual scheduled run, and a date rollover, before considering daily autonomous operation verified.
7. To show these automatic publications on Cromblog, connect its Clio page to the verified Pages URL (for example, a full-page embed). Its current static copy does not update from Clio's workflow. This connection is still pending activation; no cross-repository publishing credentials are configured.

The website embeds the authoritative JSON and Markdown during each build. Every visitor sees that published snapshot, not a browser-local simulation. A successful run commits any history/state changes **before** publishing its build. Deployment runs explicitly in the same workflow because a `GITHUB_TOKEN` push does not start another push workflow. Even when history is current, the scheduled job rebuilds and republishes, allowing recovery from a previous deployment failure. Activating this workflow does not enable automatic turns.

Relevant platform references: [Vite static deployment](https://vite.dev/guide/static-deploy), [GitHub schedule behavior](https://docs.github.com/en/actions/reference/workflows-and-actions/events-that-trigger-workflows#schedule), [token-triggered workflow behavior](https://docs.github.com/en/actions/how-tos/write-workflows/choose-when-workflows-run/trigger-a-workflow), and [custom Pages workflows](https://docs.github.com/en/pages/getting-started-with-github-pages/using-custom-workflows-with-github-pages).

## Reliability boundaries

- GitHub serializes runs for each branch, including state commits and deployment. A queued writer checks out the latest `main`. A concurrent human push can still cause a normal non-fast-forward rejection; the workflow stops and does not force-push or deploy its uncommitted candidate.
- Chronicle checks are idempotent and fill quiet dates after delays or missed runs. GitHub can disable public-repository schedules after 60 days without activity. Service availability, Actions settings and environment approvals still matter.
- Manual requests deliberately add the requested turns each time. Before retrying a failed manual workflow, inspect the remote state: the commit may have succeeded while deployment failed. Rerunning a manual request could add another batch.
- `.clio-advance.lock` prevents concurrent CLI writers in one checkout. It is not a lock across different computers or clones; use fresh pulls and ordinary Git conflict checks.
- Temporary files are prepared before replacement, and normal replacement failure attempts to restore the original world. Two local files cannot be replaced as one filesystem transaction. A killed process may leave a stale lock or inconsistent pair. Stop, inspect the files and Git diff, preserve anything needed, then restore **both** from one known successful commit before removing a stale lock or temporary files. The next check rejects mismatched turn records. Abrupt power loss and disk-full recovery have not been verified.
- The public snapshot can lag behind saved Git state if deployment fails. Check the workflow and the latest Chronicle date. `lastAdvancedAt` tracks turns, so it intentionally stays unchanged during quiet days. A later scheduled run retries Pages publication. Refresh an already open page after publication.
- The Chronicle grows by one short entry per calendar day. At this scale it is deliberately a plain Markdown file. The page displays only the latest five entries, though the full file is included in the build.

## Preserved legacy implementation

The reboot branch descends from the existing GitHub `main` history; it is not an orphan branch. The old files are removed only from the new branch's current tree.

- [Annotated tag `legacy-csharp-before-day-zero-2026-12-17`](https://github.com/mcrombie/clio/tree/legacy-csharp-before-day-zero-2026-12-17) preserves GitHub's C# release at `732bff55b85dd7f4ce94d9484f01f54ea1e340c3`.
- [Branch `legacy/csharp-working-2026-12-17`](https://github.com/mcrombie/clio/tree/legacy/csharp-working-2026-12-17) preserves the newer local C# working game, including the December review, at `7ead29fb159a527a52045cad587efa6451d41d58`, with its original commit ancestry.

The original local C# checkout is now `C:\Users\Michael\Programs\csharp\clio-legacy`; its uncommitted work and ignored builds/review artifacts are preserved. The reboot worktree is `C:\Users\Michael\Programs\typescript\clio`. Nothing was force-pushed or merged into `main`.

Day Zero ends here. Any natural process, life, expansion or additional worldcraft algorithm should be a separate discussion and a small, understandable change.
