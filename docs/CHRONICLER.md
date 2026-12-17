# The Chronicler of Clio

This feature adds literary history beside the exact technical record. It does not change simulation rules, scheduled turns, saved RNG, geography, or `CHRONICLE.md` parsing. The feature branch started at canonical commit `bd5f426278ee304d02528ca1cac3c680496ef70b`, with no commits behind `main`. The creator approved its merge, deployment and subsequent paid narration activation on December 17, 2026. The creator adds the API key directly as a GitHub secret; the assistant only checks whether that secret exists.

The single narrator guide is [skills/clio-chronicler/SKILL.md](../skills/clio-chronicler/SKILL.md), originally copied from the supplied skill. It governs prose; the technical pair governs history. At the creator's request, Day Zero now permits an unresolved fictional duration: a prologue that might be brief or immeasurably long, without claiming literal infinity or inventing intervening events. The guide's SHA-256 uses UTF-8 text with LF line endings and is recorded with every accepted entry and reserved draft.

## Review locally, without payment

```sh
npm test
npm run check
npm run build
npm run narrate -- --check
npm run narrate -- --dry-run
npm run narrate -- --dry-run --include-open
npm run narrate -- --preview
```

Both dry-run variants make **zero API calls and zero file writes**. They validate the saved pair and print fact packets; the normal variant selects only closed days. `--include-open` exposes the current record for inspection, without making it eligible for publication.

`--preview` writes only the ignored `.clio-preview/day-zero.html`. Open that standalone file to compare the actual Day Zero technical record and an explicitly labeled, noncanonical sample. It uses the same paired renderer and CSS as the site. It refuses a Day Zero record whose turn span/events no longer match the verified one-planting example. Tests use temporary fixtures, never the live pair. The ordinary website shows **Awaiting the Chronicler** while a day remains open, even though the separate preview contains sample prose.

The example below is based on the verified Day Zero / Turn 1 record. The prose was authored for this preview; it is not an API result or an accepted entry.

| Technical Chronicle — left | Literary Chronicle — right |
| --- | --- |
| **Day Zero — December 17, 2026**. Status: In progress. Turns: 0 → 1 (1 manual, 0 automatic). Turn: 1. Event: creator intervention; turn 1; cell (3, 3). The First Planting. | **The First Planting — noncanonical preview.** Three small islands stood in the waters of Clio, and at its beginning no life had been established there. In the first turn, the First God planted the First Forest upon a single patch of land. The islands kept their bounds, and the ocean remained unchanged. The forest had not yet spread beyond its first ground. Thus the record of life began with one planting, whose whole extent could still be named. |

On screens wider than 700px, each shared date heads two columns: technical left, literary right. At 700px and below the pair stacks technical first. The most recent five dates include the open date. Matching uses a date/timezone ID such as `2026-12-17@America/New_York`, not file position. The full Markdown records remain linked in the footer. Every interpolated string is HTML-escaped; prose is plain text, never interpreted Markdown HTML.

## Files and boundaries

| File | Responsibility |
| --- | --- |
| `CHRONICLE.md`, `data/world.json` | Unchanged, authoritative technical pair. Narration only reads these. |
| `LITERARY_CHRONICLE.md` | Append-only accepted passages and provenance. Initially contains no accepted days. |
| `data/narration-state.json` | Durable ledger of spending reservations, failed attempts, reviewable completed-day drafts and explicitly noncanonical previews. Not imported by the website. |
| `src/literary.ts` | Stable day/event IDs, source hashes, structured-output and Markdown validation, quiet-day formulations. |
| `src/chronicle-view.ts` | Escaped paired presentation shared by the site and preview. |
| `scripts/openai-narrator.ts` | Server-only Responses API adapter and bounded request configuration. |
| `scripts/narration-store.ts` | Locks, atomic derived-file writes, source/Git continuity, budget reservations and explicit acceptance. |
| `scripts/narration-status.ts` | Project saved failures and review status into a minimal public snapshot; drafts and the server ledger stay out of the browser bundle. |
| `scripts/narrate.ts` | CLI entry points. Local preview never calls the API; paid generation requires an Actions run identity. |
| `examples/day-zero-prose.json` | Noncanonical sample only; never imported into the production page. |
| `tests/literary.test.ts` | Temporary fixtures, mocked API, persistence and presentation checks. |

The extra JSON ledger is intentional: a Markdown-only accepted record cannot remember an API request that failed, or a valid draft awaiting review. Reserving spending in Git before the request prevents hourly retries from repeatedly paying for the same missing passage. The ledger contains no key, credentials, request headers or private reasoning. In a public repository, its drafts and fact packets are public.

A paid Day Zero test is available through **Actions → Clio → Run workflow** on `main`, with `turns: 0`, `check_daily_turn: false`, and **`preview_day_zero: true`**. This explicit input skips both advancement and Chronicle maintenance. It must run while Day Zero is still open on December 17 in New York. Normal scheduled/push runs never request an open-day preview.

The paid preview uses the real API, skill, structured output and shared daily/monthly budget. Its ledger record includes `preview_source`, the exact ancestral Git commit containing the open technical snapshot. The record remains valid after midnight by verifying that original snapshot, rather than pretending the day was complete. Full Git history is required for these checks. Previews cannot be accepted, appear as completed-day failures/review statuses, or suppress the later completed-day request. The resulting `draft` is inspectable in the ledger; it is not displayed as accepted history on the public website. This differs from the local `--preview` command above, which uses a free hand-authored example.

If this paid test fails, an explicit manual dispatch may supply **`preview_retry_of`**, the exact failed preview's ID, for one diagnostic retry. This is the sole exception to the daily request count: it permits at most two paid Day Zero preview reservations in total, preserves both attempts, and charges both against the monthly ceiling. It cannot retry a successful draft, retry the retry, run on a later date, or affect ordinary scheduled requests. The first test [ran on December 17](https://github.com/mcrombie/clio/actions/runs/50173199874) but saved no usable draft; the original generic error did not retain its cause. Its failed reservation remains in the ledger.

The [single diagnostic retry](https://github.com/mcrombie/clio/actions/runs/50174636680) succeeded on December 17 at 22:38 UTC using `gpt-6.3-astra` with maximum reasoning. Its validated preview is saved in `data/narration-state.json` with draft SHA-256 `df0f6f756be632aa0ab1f0fb7ca6c49d3299874ee10562c947a027b1f7ae821e`. The prose leaves the duration before the First Planting unresolved. Both reservations were $0.794288 each, conservative estimates rather than actual charges. All 80 tests and publication passed. World state, the technical Chronicle and accepted literary Markdown remained byte-for-byte unchanged: Turn 1, zero automatic turns, one forest tile. No preview was accepted as completed history, and no further Day Zero retry is permitted.

Tonight's ordinary run closes Day Zero's Turn 1 record, performs the first automatic iteration as Turn 2 on Day 1, and can request the final Day Zero draft using December 18's separate budget allowance. Day 1's completed literary account becomes eligible after that day closes. A preview failure changes none of this accounting.

## Accepted Markdown format and fidelity

The file starts with a fixed explanatory header. Each entry contains:

1. `## <date>@<timezone>`, an unambiguous day ID.
2. A fenced JSON metadata block: day ID, start/end turn, cited event IDs, source hash, skill hash, model, acceptance timestamp/type, reviewer, and draft checksum.
3. `### <short literary title>` and plain prose paragraphs.

The parser rejects unknown fields, duplicate days, open dates, invalid citations, changed source hashes and mismatched turn spans. Backfilled days append without moving earlier paragraphs; presentation sorts by the technical days. Git comparisons preserve already accepted text and saved drafts. A normal retry cannot replace an accepted entry.

The source SHA-256 covers the versioned packet format, stable day ID, calendar, fixed grid and that day's exact technical section with LF line endings and trailing section whitespace removed. A new later day does not change an old fingerprint. Event IDs hash the stable day ID and the verified event kind, turn and cell. Packets include before/after forest counts, actual turn accounting, fixed geography and event identities. They omit RNG state, credentials, repository contents, speculative future plans and raw authored instructions. Neither packet generation nor reading the page advances the simulation.

Free-form prose requires **creator review**. Type checks, exact event citations and rejection of obvious unsupported weather, motives, speech, prophecy and unrecorded growth catch some errors; they do not prove semantic truth. A saved API draft never appears as accepted prose until its exact checksum is approved. There is no secondary model pretending to guarantee factuality. Event-free closed dates instead use tested deterministic wording and spend nothing.

If an accepted entry or stored draft no longer matches its technical source, generation reports a conflict and stops. The page continues to display technical history and reports that literary history needs review. Never clear a conflict by deleting or regenerating a passage. A deliberate editorial correction needs a separately approved branch, retained old Git version, explanation of the exact correction, and explicit review of continuity checks. Ordinary narrator commands contain no correction/overwrite mode.

## Generation, review and retry

The existing serialized main-branch workflow remains the only automatic writer:

1. Validate/advance the technical pair, build it, and commit/push it together as before.
2. When the narrator flag is enabled, accept at most five quiet completed dates and reserve at most one eventful-day request. Missing credentials leave eventful dates pending.
3. Validate and commit/push the quiet entries and budget reservation **before** sending the request. A reservation is scoped to the GitHub run ID and attempt number.
4. Call Responses once. Validate completed/non-refusal output, types, length, exact day/event IDs and basic factual restrictions. Save a draft for creator review, or mark the attempt failed. Report controlled HTTP/format/validation categories, never an API response or arbitrary client exception. If a candidate passes structural bounds but fails the factual check, retain only its structured prose as `rejected_draft` for diagnosis. A rejected candidate cannot be accepted or displayed as a reviewable draft. Raw response envelopes and reasoning are never persisted.
5. Commit the draft/attempt separately. Failures do not undo the secured technical turn or stop publication. The website builds from the literary file and narration ledger on the last successfully pushed `origin/main`, so an unsuccessful literary push cannot publish uncommitted prose or claim a draft was saved.

For a completed day with failed or interrupted narration, the literary column says **“The Chronicle for this day was lost.”**, followed by **“The technical record remains intact.”** This is an operational placeholder, not an accepted literary passage or a fictional disaster. It never changes `CHRONICLE.md` or the world. A later valid draft changes the label to **Awaiting review**; only an explicitly accepted passage replaces it with prose. Open days remain **Awaiting the Chronicler**. Unknown or conflicting source data reports a review warning rather than fabricating a loss.

Missing credentials, request bounds, budget exhaustion and preparation failures can record zero-cost failed attempts. Those markers are idempotent per source/date and consume no paid daily or monthly allowance. Actual reserved requests retain their full charge even on failure. After an interrupted request or failed draft commit, a saved reservation without a saved outcome supplies the fallback until a later retry succeeds. The public snapshot contains only stable day IDs and status labels, never draft text, API errors or credentials.

A missing passage can retry on a later New York date with the same canonical packet. An hourly retry, job rerun, API quota failure or crash after reservation does not refund that day's allowance. Already saved drafts await review without another paid request; accepted dates are never selected again. A request that was reserved but never sent still consumes its allowance. This conservative policy bounds spending rather than optimizing retries. Technical advancement is unaffected even if the narrator stays offline indefinitely.

To accept a passage **after reading its packet and checking the skill's final editorial checklist**, start from fresh canonical history on a review branch. Inspect the relevant `draft`, `packet`, `skill_hash` and `draft_hash` in `data/narration-state.json`. The draft must already be committed. Then use its actual values:

```sh
npm run narrate -- --accept '2026-12-17@America/New_York' --sha256 '<exact draft_hash>' --reviewer 'Michael'
npm run narrate -- --check
git diff -- LITERARY_CHRONICLE.md data/narration-state.json
```

Commit and review those two derived files. Merge only after approval, preserving any newer technical commits from `main`; do not copy an old world snapshot over them. The checksum binds the exact prose, citations, source, skill and model. Repeating the same acceptance is a no-op; a different checksum cannot replace an accepted passage. Current Day Zero remains a preview until its technical record is complete.

## API, privacy and spending controls

The adapter uses `POST https://api.openai.com/v1/responses`, the repository skill as `instructions`, and documented strict structured output at `text.format`. It requests `{day_id, title, prose, cited_event_ids}`. There are no tools, browser calls, external data retrieval or agent runtime. `store: false` disables Responses storage; this does not promise zero retention under all provider abuse-monitoring policies. Only the skill and bounded public fact packet are transmitted. [Responses reference](https://developers.openai.com/api/reference/resources/responses/methods/create), [structured outputs](https://developers.openai.com/api/docs/guides/structured-outputs).

At the creator's request for the strongest available API model, the default verified on December 17, 2026 is **`gpt-6.3-astra`**, OpenAI's current flagship, with Responses and structured-output support. Requests use reasoning effort **`max`** and the standard service tier. There is no automatic downgrade on access failure. Published standard text rates are **$8 input / $40 output per million tokens**; account access and output quality are established only by an actual request, not offline checks. [Model documentation and prices](https://developers.openai.com/api/docs/models/gpt-6.3-astra).

| Control | Default / hard bound |
| --- | --- |
| `CLIO_NARRATION_ENABLED` | Unset/disabled. Only exact `enabled` allows paid reservations. |
| `OPENAI_API_KEY` | Actions secret, read only in narrator steps. Never use a `VITE_` variable. |
| `CLIO_NARRATOR_MODEL` | `gpt-6.3-astra`. |
| `CLIO_NARRATOR_MONTHLY_USD` | $31 estimated monthly ceiling and hard maximum. |
| `CLIO_NARRATOR_INPUT_USD_PER_MILLION` / `CLIO_NARRATOR_OUTPUT_USD_PER_MILLION` | Default verified rates above. Both required when selecting another model; verify current prices and request compatibility first. |
| Requests | Normally 1 per New York date; 31 per month and 1 per run. The explicit failed Day Zero preview retry above is the only daily-count exception. |
| Input | At most 24,576 UTF-8 request-body bytes and 32 events. Oversized dates stay pending for review. |
| Output | 16,384 tokens including internal reasoning; visible title ≤90 characters and prose ≤1,800 characters / ≤180 words. Only the structured final prose is saved. |
| Request estimate | At most $1, using UTF-8 bytes plus 1,024 framing tokens as a conservative input estimate and the full output cap. |
| Timeout/retries | 5 minutes, no automatic HTTP retries, redirects rejected. |

The ledger charges the full conservative reservation even after failure, without relying on actual-usage reporting. Limits are application estimates at configured prices, **not a provider-enforced billing cap**. They deliberately overestimate typical short requests. The verified flagship's rate floors prevent stale mini-model price variables from understating its estimate. Price changes, manual invocations outside this workflow, or deliberate ledger/history edits are outside that guarantee. Configure a dedicated OpenAI project and its billing controls as well. No API call occurs in `npm test`, `npm run check`, `npm run build`, dry-runs, the local fixture preview, or a visitor's browser.

## Approval and activation

The original prompt required approval before merging, deploying or activating paid API calls. **Merge, deployment and paid narration were subsequently approved on December 17, 2026.** Activation still requires the creator's `OPENAI_API_KEY` repository secret. The existing daily simulation remains enabled; this is a separate literary feature gate. Successful generated prose continues to require creator review before publication.

The enabled flag and budget can be configured before the key is added. In that state, no paid request is sent: completed eventful dates receive a zero-cost fallback, and adding the secret later permits the next eligible run to retry. The secret's presence can be checked through GitHub metadata without reading or logging its value. A metadata check does not prove the key is valid or that its API project has credit.

Rollout and optional paid activation:

1. Fetch current `main`, incorporate any newer canonical history without rewinding it, and rerun the tests/check/build and narrator check. Review and merge the feature.
2. The main workflow publishes the site to **https://mcrombie.github.io/clio/**. Verify technical-left/literary-right, the narrow layout, pending states and footer links there. With the narrator flag unset, publication spends nothing.
3. Cromblog's existing `/clio/:path*` external rewrite automatically serves this publication at **https://www.mcrombie.com/clio/index.html**. No Cromblog change, embed or static copy is needed. Do not restore the old `public/clio/` snapshot, which would shadow the live route.
4. For paid narration, add `OPENAI_API_KEY` under **mcrombie/clio → Settings → Secrets and variables → Actions → Secrets → New repository secret**. Enter the key directly there, never in chat, code, logs, a `VITE_` setting or the public ledger.
5. Set the model and budget repository variables above, then set **`CLIO_NARRATION_ENABLED=enabled`** only after approving spending. Leave `CLIO_AUTOMATIC_TURNS` and hosting settings unchanged.
6. Dispatch the existing Clio workflow with **`turns: 0`**, **`check_daily_turn: false`**, and **`preview_day_zero: false`** to maintain the Chronicle and exercise normal narration without intentionally adding a simulation turn. An eventful completed day must exist before a normal request can be reserved. The explicitly requested Day Zero test described above is the sole open-day exception and never becomes accepted prose. Review completed-day drafts before accepting them.
7. Inspect the optional Chronicler steps and summary, the separate technical/reservation/draft commits, and both public URLs. Confirm no API secret is present in `dist/`. The first real paid preview verified that narration failure still allows publication with unchanged technical history; the diagnostic retry separately verified a usable flagship-model result. A successful overall workflow alone does not prove the narrator succeeded. Desktop/mobile visual layout still requires browser evidence.

Disable `CLIO_NARRATION_ENABLED` to pause further narrator work without changing simulation scheduling or erasing accepted prose, drafts or charged reservations.
