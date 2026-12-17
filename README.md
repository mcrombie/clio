# Clio

**The universe begins with three islands and silence.**

Clio is a persistent world simulation and a personal computer science learning project. Its creator establishes the initial conditions and laws, then lets time pass. Complexity should grow alongside the creator's understanding of the code.

Day Zero is December 17, 2026. A lifeless ocean surrounds exactly three small islands. The geography is static. There is no weather, biology, economy, civilization or autonomous agent. The only simulated change is the turn counter.

This replaces the old desktop game. The public name remains **Clio**. The reboot is on `clio-v2`, awaiting review; it has not been merged into `main` or activated as an autonomous public world.

## Read the code in this order

| File | Responsibility |
| --- | --- |
| [data/world.json](data/world.json) | The single authoritative world state: geography, counters and operational timestamps. |
| [src/world.ts](src/world.ts) | The small `World` type and validation of JSON input. |
| [src/worldcraft.ts](src/worldcraft.ts) | `countIslands(world)`, using recursive DFS and a visited `Set`. |
| [src/simulation.ts](src/simulation.ts) | Pure turn advancement and calculation of outstanding scheduled turns. |
| [scripts/advance.ts](scripts/advance.ts) | CLI, file validation, local writer lock, saving, and concise Chronicle entries. |
| [src/main.ts](src/main.ts) | Read the published state, count islands, draw squares, and show the five latest Chronicle entries. |
| [index.html](index.html), [style.css](style.css) | Plain page structure and responsive styling. |
| [CHRONICLE.md](CHRONICLE.md) | The history of the simulated world. Git separately records software development. |
| [.github/workflows/advance.yml](.github/workflows/advance.yml) | Tests/builds on the development branch; advancement and Pages publication on `main` after review. |
| [tests/world.test.ts](tests/world.test.ts), [tests/persistence.test.ts](tests/persistence.test.ts) | Algorithm, simulation, scheduling, file and CLI checks using Node's built-in test runner. |

`vite.config.ts` uses relative asset paths so the output works under GitHub Pages' `/clio/` path. `tsconfig.json` enables strict type checking. `package-lock.json` fixes dependency versions. There are no runtime packages or extra testing frameworks: the development dependencies are Vite, TypeScript and Node's type definitions.

## The saved world

The grid is an explicitly written 2D array: **14 rows × 24 columns**, or 336 cells. `grid[row][column]` is `0` for water and `1` for land. The outer edge is ocean. The grid is finite and does not wrap around.

An array makes indexed cell access and neighbor traversal easy to see. There is no procedural generation, sparse-world abstraction or hidden terrain system.

The other fields are:

| Field | Meaning |
| --- | --- |
| `version` | The JSON format version, currently `1`. |
| `createdAt` | Real-world founding timestamp and fixed daily schedule anchor: `2026-12-17T00:00:00.000Z`. |
| `turn` | Total simulation turns, including manual and automatic advancement. Initially `0`. |
| `scheduledTurns` | How many daily scheduled turns have already been applied. Initially `0`; manual batches leave it alone. |
| `lastAdvancedAt` | UTC timestamp of the last successful saved advancement, or `null` at Day Zero. A no-op schedule check does not change it. |

Counters must remain nonnegative safe integers. Input validation rejects malformed dates, ragged grids, unknown cell values and a scheduled count larger than the total. The CLI/build also checks that there are still three islands and the Chronicle ends at the saved turn.

## How DFS counts islands

Treat every land cell as a graph vertex. A vertex connects to land directly above, below, left and right. Diagonal cells are not connected.

`countIslands` scans the grid row by row. On finding land whose coordinate is absent from `visited`, it increments the island count and calls the nested `dfs` function. For example, the starting world's first land cell is `grid[2][3]`.

DFS first stops if the coordinate is outside the grid, water, or already visited. Otherwise it adds a string such as `"2,3"` to the `Set`, then recursively explores four neighbors. Marking a cell **before** exploring its neighbors prevents cycles from revisiting it forever. When those calls return, the whole connected island is marked. The outer scan can then find the next island.

The `Set` remembers visited coordinates without changing the geography. Its keys include a comma so `(1, 23)` and `(12, 3)` are distinct. A new set is created for each analysis.

For a grid of R rows and C columns, time is **O(R × C)** with average constant-time set operations: each cell is scanned once and each land cell explores four neighbors. Extra space is **O(R × C)** in the worst case for the set and recursive call stack. Recursion is appropriate for this tiny grid; a much larger connected landmass could overflow JavaScript's stack and would need a later, explicitly reviewed change.

## Three different kinds of time

1. **Real-world time** is measured in UTC timestamps. It determines when the operational scheduler owes a turn.
2. **Simulation time** is the abstract `turn` counter. A turn does not mean a fictional day or year.
3. **Development history** is the repository's Git history. A code commit is not automatically an event in the universe.

`advanceWorld(world, 1)` or `advanceWorld(world, 1000)` returns a new world object with an increased counter. It does not mutate its input, change the grid, or run a process for each turn. With no active processes, even a large batch is O(1). Future per-turn processes would belong in this function; none are implemented now.

The CLI adds operational bookkeeping and one Chronicle entry per nonempty batch. Entries say **Manual advancement** or **Automatic advancement**, give the range of turns, and state that the geography did not change. The Day Zero entry records the founding. A later creator intervention would need its own truthful entry; there is no intervention command in this phase.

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

After activation, **Actions → Clio → Run workflow** on `main` is the simpler option: enter a positive integer in `turns`. The workflow validates, advances, commits and deploys. Dispatch on another branch only checks the proposed code and cannot change or publish the shared world.

## Scheduled advancement and catch-up

The workflow checks at **00:17, 06:17, 12:17 and 18:17 UTC**. One turn is due for each complete real-world 24-hour interval since the fixed founding timestamp. The first is due December 18, 2026 at 00:00 UTC.

```text
expected scheduled turns = floor((now - createdAt) / 24 hours)
pending turns = max(0, expected scheduled turns - scheduledTurns)
```

Only an automatic batch increments `scheduledTurns`. For example, a manual advance to turn 1,000 still leaves `scheduledTurns = 0`. If the first scheduled check happens three days after founding, it adds three turns: total 1,003 and scheduled 3. Another check the same day adds nothing and leaves both files byte-for-byte unchanged.

You can invoke the same catch-up locally with `npm run advance -- --scheduled`. This is a real state-changing command if turns are due. The schedule is anchored to founding, so approval several days later intentionally catches up that elapsed time; it does not restart the clock at deployment.

## Publish after review

For a static preview on Cromblog, copy the production `dist/` contents into its
`public/clio/` directory and publish Cromblog. The page is then available at
`https://www.mcrombie.com/clio/index.html`. This publishes only the saved snapshot;
it does not run the CLI, advance any turns, or activate Clio's scheduled workflow.
Later saved-world changes need another build and publication to appear there.

The scheduled and deployment mechanism is **prepared, not active on `clio-v2`**. GitHub runs scheduled workflows only from the default branch. Do not change the default branch or merge until the Day Zero code has been reviewed.

After approving the merge into `main`:

1. In **Settings → Pages**, choose **GitHub Actions** as the build/deployment source.
2. Ensure Actions is enabled and the repository permits the official actions used in the workflow. The publishing job requests `contents: write`, `pages: write` and `id-token: write`. No personal access token is needed.
3. Ensure any branch rules permit the Actions bot to commit the two state files to `main`. If direct bot pushes are prohibited, the current workflow will fail safely; review a different persistence approach rather than bypassing protection or force-pushing.
4. Allow `main` in the `github-pages` environment's deployment rules. Required environment approvals would pause each automatic run, so configure these deliberately if unattended operation is wanted.
5. Inspect the **Clio** workflow run after the merge. A push publishes the current world without advancing it. Check the deployment URL shown by the workflow; the expected default URL is `https://mcrombie.github.io/clio/`.
6. Run one manual turn through Actions, confirm a single commit contains the JSON and Chronicle changes, and refresh the site. Then observe an actual scheduled run before considering autonomous operation verified.

The website embeds the authoritative JSON and Markdown during each build. Every visitor sees that published snapshot, not a browser-local simulation. A successful scheduled or dispatched batch commits both files **before** publishing its build. Deployment runs explicitly in the same workflow because a `GITHUB_TOKEN` push does not start another push workflow. Even when no turns are due, the scheduled job rebuilds and republishes, allowing recovery from a previous deployment failure.

Relevant platform references: [Vite static deployment](https://vite.dev/guide/static-deploy), [GitHub schedule behavior](https://docs.github.com/en/actions/reference/workflows-and-actions/events-that-trigger-workflows#schedule), [token-triggered workflow behavior](https://docs.github.com/en/actions/how-tos/write-workflows/choose-when-workflows-run/trigger-a-workflow), and [custom Pages workflows](https://docs.github.com/en/pages/getting-started-with-github-pages/using-custom-workflows-with-github-pages).

## Reliability boundaries

- GitHub serializes runs for each branch, including state commits and deployment. A queued writer checks out the latest `main`. A concurrent human push can still cause a normal non-fast-forward rejection; the workflow stops and does not force-push or deploy its uncommitted candidate.
- Scheduled checks are idempotent and catch up after delays or missed runs. GitHub can disable public-repository schedules after 60 days without activity. Service availability, Actions settings and environment approvals still matter.
- Manual requests deliberately add the requested turns each time. Before retrying a failed manual workflow, inspect the remote state: the commit may have succeeded while deployment failed. Rerunning a manual request could add another batch.
- `.clio-advance.lock` prevents concurrent CLI writers in one checkout. It is not a lock across different computers or clones; use fresh pulls and ordinary Git conflict checks.
- Temporary files are prepared before replacement, and normal replacement failure attempts to restore the original world. Two local files cannot be replaced as one filesystem transaction. A killed process may leave a stale lock or inconsistent pair. Stop, inspect the files and Git diff, preserve anything needed, then restore **both** from one known successful commit before removing a stale lock or temporary files. The next check rejects mismatched turn records. Abrupt power loss and disk-full recovery have not been verified.
- The public snapshot can lag behind saved Git state if deployment fails. Check the workflow and the displayed last-advancement timestamp; a later scheduled run retries publication. Refresh an already open page after publication.
- The Chronicle grows by one short entry per batch. At this scale it is deliberately a plain Markdown file. The page displays only the latest five entries, though the full file is included in the build.

## Preserved legacy implementation

The reboot branch descends from the existing GitHub `main` history; it is not an orphan branch. The old files are removed only from the new branch's current tree.

- [Annotated tag `legacy-csharp-before-day-zero-2026-12-17`](https://github.com/mcrombie/clio/tree/legacy-csharp-before-day-zero-2026-12-17) preserves GitHub's C# release at `732bff55b85dd7f4ce94d9484f01f54ea1e340c3`.
- [Branch `legacy/csharp-working-2026-12-17`](https://github.com/mcrombie/clio/tree/legacy/csharp-working-2026-12-17) preserves the newer local C# working game, including the December review, at `7ead29fb159a527a52045cad587efa6451d41d58`, with its original commit ancestry.

The original local C# checkout is now `C:\Users\Michael\Programs\csharp\clio-legacy`; its uncommitted work and ignored builds/review artifacts are preserved. The reboot worktree is `C:\Users\Michael\Programs\typescript\clio`. Nothing was force-pushed or merged into `main`.

Day Zero ends here. Any natural process, life, expansion or additional worldcraft algorithm should be a separate discussion and a small, understandable change.
