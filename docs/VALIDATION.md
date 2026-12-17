# Validation record

## December 17, 2026 — code review and persistence refactor

The review concentrated on save/replay, command dispatch, guided autoplay and movement integration, and build/test reliability in the existing working checkout. The checkout already contained substantial uncommitted gameplay work. No simulation source or gameplay rule changed in this review. Candidate binaries are in `build/review-refactor-20261217`; the stable launcher still selects `autoplay-51`.

### Findings and changes

| Priority | Finding | Result |
| --- | --- | --- |
| P2 | `ReadStory` stopped autoplay before opening, parsing or replaying a save. A rejected load left the original story in place but prevented the load dialog from resuming its autoplay. | Timer shutdown now follows successful replay and metadata validation. Regression checks cover invalid headers and metadata, failed replay after a valid command, size/count limits, missing files, and a pending decision preview. The regression failed against the untouched baseline and passed after the fix. |
| P2 | Combining focused build switches used an `elseif` chain, silently skipping some requested suites. | Every selected focused suite now runs; `-Test` still runs the complete suite once. A combined journey/agriculture/harvest run exercised all three. |
| P2 | Five previously documented desktop harnesses fail on the baseline. Some assume old save headers; others fail while preparing or interacting with their gameplay fixtures. | Reproduced before editing production code. These remain open, as detailed below; this review does not claim an entirely green desktop suite. |
| P3 | File handling and the full recorded-command parser lived in the main window class, making persistence checks depend on Forms. File limits were repeated at read and write sites. | [`StoryFile`](../src/Clio.Desktop/StoryFile.cs) owns bounded reading and atomic replacement; [`StoryCommands`](../src/Clio.Desktop/StoryCommands.cs) owns dispatch, with [`GatheringCommands`](../src/Clio.Desktop/GatheringCommands.cs) supplying syntax validation. The existing window entry points delegate to these classes, preserving the command vocabulary and replay behavior. |
| P3 | Isolated builds required editing the script's output path, and rendering assumed the ignored artifacts directory already existed. | `build.ps1 -Build <folder-name>` selects a sibling output directory, and `-Render` creates its artifact directory. `-NoPublish` keeps the launcher unchanged. |

The redundant guided presentation reset after a successful load was removed. File size checking and reading now use the same open handle. The architecture guide now describes the actual V23 writer and guided autoplay behavior.

### Verification

The complete **unchanged simulation source passed 485,166 assertions across 29 suites** in the baseline build (290.90 seconds). The candidate compiled without warnings and passed the requested focused simulation suites: journeys/promises **205**, agriculture **47**, harvest legacy **57**. Because simulation source was unchanged, the full core suite was not repeated after the desktop refactor.

Candidate desktop and persistence checks:

| Suite | Checks |
| --- | ---: |
| Story file handling, replacement, limits, V1–V23 headers and command replay | 48 |
| Autoplay policy | 523 |
| Autoplay UI, including rejected-load isolation | 194 |
| Journey autoplay | 45 |
| Fantasy diplomacy | 61 |
| Guided journeys | 51 |
| Guided journey replay | 73 |
| Guided journey path | 10 |
| Agriculture replay | 184 |
| Fantasy story replay | 490 |
| Harvest legacy UI | 104 |
| Farming UI | 64 |
| **Total** | **1,847** |

The native smoke run also passed: six pages and event renders, map picking, exact-pixel fog/privacy checks, save replay, save replacement and invalid-load isolation. These were offscreen checks; no live foreground game or Unity build was exercised. New file tests verify preservation of an existing save when validation or replacement fails, including a locked destination. Interrupted writes and disk-full behavior remain untested.

The baseline files, source hashes, logs, isolated saves and offscreen renders are under `artifacts/refactor-review-20261217/`. Reproduce the main checks with:

```powershell
.\build.ps1 -Build review-local -Test -NoPublish
.\tools\test-story-persistence.ps1 -Build review-local
.\tools\test-guided-autoplay.ps1 -Build review-local
```

Run the other desktop scripts with the same explicit `-Build review-local`; their historical defaults do not necessarily test the current source.

### Remaining baseline failures

These are the first failures observed in the five runners already listed in the September 16 record. Their later assertions are therefore not verified by this review.

| Runner | First failing assertion |
| --- | --- |
| `tools/test-guided-desktop.ps1` | `Save uses V18.` (`GuidedDesktopChecks.cs`, current writer is V23) |
| `tools/test-fantasy-opening.ps1` | `WriteStory emits the V19 header.` (`FantasyOpeningDesktopChecks.cs`) |
| `tools/test-fantasy-commitment-ui.ps1` | `Accept dispatches the exact multi-colon command and spends one influence.` |
| `tools/test-guided-agriculture-intro-ui.ps1` | `The harvest report offers a route or growing-ground link.` |
| `tools/test-counsel-desktop.ps1` | `Fixture reaches a later ecological report.` (`GuidedPointerChecks.cs`; preceding adviser-expression checks pass) |

The header assertions need to distinguish the current writer from deliberately constructed legacy fixtures. The other three failures need fixture and interaction investigation before making a broader desktop-release claim. The separate passing replay suites above cover actual recorded commands and compatibility boundaries, but do not replace those missing checks.

## September 16, 2026 — autoplay-51

Auto governance is replaced by an **Autoplay** toggle with five playstyles, and every band now enters one hex per movement point each turn. The launcher selects `build/autoplay-51`.

The full simulation suite passes **485,166 assertions** in all 29 suites. The new movement-points suite passes 654 of them. It covers the band rules, independent peoples, redirecting and repeating a walk, adjacent arrival, same-turn refusal, a displaced band replanning, two movement points, a multi-turn report journey and exact replay. It also runs the older band autoplay for 40 turns on three seeds and confirms every order makes progress and no band enters two hexes in a turn. Map-dependent fixtures print which ones found a suitable place; all did in this run.

Desktop checks on the final build:

| Suite | Checks |
| --- | --- |
| Autoplay policy, five styles through turn 16 | 523 |
| Autoplay UI: toggle, style list, preview, waiting, first evening, hex travel, save/load | 173 |
| Journey autoplay | 45 |
| Fantasy diplomacy | 61 |
| Guided journeys | 51 |
| Guided journey replay | 73 |
| Guided journey path | 10 |
| Agriculture replay | 184 |
| Fantasy story replay | 490 |
| Harvest legacy UI | 104 |
| Farming UI | 64 |

Five recorded 30-turn campaigns, one per style, ran on the default seed with no interaction beyond one scripted promise acceptance. All survived to turn 31 with no stalled or ineffective orders. Each won its one battle and met one to three peoples. Four completed a promise; Defensive accepted none. All ended with 34–44 influence unspent, a tuning question recorded in [Future development](FUTURE_DEVELOPMENT.md). Results are in `artifacts/autoplay-campaign-audit/summary.md`.

Tests changed with the feature: five governor harnesses and three tools were replaced by `tools/test-guided-autoplay.ps1`, `tools/test-journey-autoplay.ps1` and `tools/audit-autoplay-campaigns.ps1`. Existing fixtures that assumed instant regional travel now walk the route, and four stale save-header assertions now read the current header.

Known gaps. Five desktop harnesses (agriculture intro UI, fantasy commitment UI, fantasy opening, guided desktop, counsel desktop) still fail; the same failures occur on the untouched learning-50 build and were not investigated here. Closing a finished battle's result no longer turns autoplay off; that last change was compiled and the autoplay suites rerun, but no focused battle test covers it. Stories saved by autoplay-51 record `enable-movement-points` and cannot be opened by learning-50. No live foreground window was driven.

## September 14, 2026 — learning-50

The V23 harvest-learning release compiles with **57 focused core assertions passing**. Coverage includes an actually observed positive harvest, explicit optional opening/postponement, one-time resolution, pure fixed-price quotes, stale or unavailable choices, exact local/carried costs, habitat-specific future seed savings and collection windows, a site-local capacity upgrade, real gift conservation and skill exchange, and peace/proximity guards on reciprocal aid. The final cost-display checks distinguish the next sowing forecast from food already paid for an existing crop. The optional discussion's reused three-turn cooldown was removed after minor choices kept renewing it; an existing mandatory decision still prevents opening.

The focused UI harness passes **104 checks** with **eight reviewed offscreen renders**, including the natural harvest entry, three direct-choice cards, ideology/tooltips, free postponement and reopening, exact open-quote save/load, receipts and a controlled nearby-sharing case. The sharing fixture explicitly supplies a peaceful adjacent recipient with food capacity and unequal plant knowledge; it verifies a real 45-food transfer and one-influence payment through the card. It is not a claim that this contact occurred naturally in the campaign comparisons. [UI harness](../tools/test-guided-harvest-legacy-ui.ps1), [sharing render](../artifacts/guided-harvest-legacy-ui/08-nearby-sharing.png).

Two real recorded mixed-plot paths supplied the first available checkpoints at turns **16** and **20** after the cooldown correction. Deferral, teaching and storage produced **six actual short continuations**, each using the same policy for sixteen ordinary commands and resolving any already pending outcome. All survived, conserved measured crop food and reloaded to the same measured state and command record. Teaching nearly repaid its meal over two later sowings in the returned context. Extra storage prevented no overflow in this short window; its wood cost caused an additional fuel-driven Gather there. Sharing was naturally unavailable: the resident's known goblin band was dead, and the returned path's goblins were remote and at war. No contact or resource fixture was inserted into these campaigns. [Comparison and attribution limits](HARVEST_LEARNING_EXPERIMENTS.md).

A separate **unchanged V22 compatibility pair** loaded one actual final cultivation save in separate harvest-49 and learning-50 processes without inserting an opt-in or changing its header. Turn 41, population 91, influence, every band's resources/positions/population, crop-site timing/resources/capacity/costs, and the recorded commands matched exactly using round-trip numeric snapshots. Harvest learning remained disabled. This complements, rather than conflates with, the new V23 founding comparisons. [Exact compatibility record](../artifacts/harvest-legacy-audit/legacy-compatibility.txt).

Reproduce with `build.ps1 -HarvestLegacyTest -NoPublish`, `tools/test-guided-harvest-legacy-ui.ps1`, and `tools/audit-harvest-legacy.ps1` (`-LegacyOnly` for just the old-save pair). This iteration did **not** rerun a broad simulation or legacy suite. The two contexts do not establish long-run balance, storage's lifetime value or naturally available sharing in other campaigns. Files and muted preferences are isolated under `artifacts/`; no live player save was overwritten. Earlier dated sections below retain their original release evidence and scope.

## September 14, 2026 — harvest-49

The optional cultivation module compiles with the desktop. Focused simulation checks pass **47 assertions** for delayed local harvests, attendance, bounded stores, absence, automatic household withdrawals, exact food/wood accounting, standing planting, local seed funding, pure forecasts and woodland promises. A dedicated replay harness passes **180 checks** through legitimate turn-30 play, including six identical continuation turns after loading. V21 and agriculture-free V22 stories retain the old economy.

The Farming sheet passes **64 focused UI checks** with ten offscreen renders. An additional **90 checks** cover the real four-choice opening at normal and minimum window sizes, ideology preview, number-4 deferral, the governor's ten-second override, a first harvest queued behind a simultaneous hunt, the actual map marker, direct map and ledger links, and the final full-pack/expiring-crop governor boundaries. Review exposed clipped four-card text; larger compact cards, shorter costs and full tooltips corrected it. A suspected turn-18/turn-16 replay mismatch was a misread small screenshot; exact saved/restored snapshots and the independent command count agreed on turn 16.

The comparative audit used 16 initial real 40-turn campaigns plus 11 focused reruns after evidence-driven governor fixes. All **27 recorded campaigns** survived, conserved measured crop transfers and reloaded to the same measured state. The comparisons exposed paid gathering before free collection, repeated returns without collection, and departure before standing resow. Those were corrected without increasing crop yields. The last full-pack return guard is covered by a focused policy fixture rather than claiming another campaign sweep. These are two-seed comparisons, not proof of universal long-run balance. [Results and limits](AGRICULTURE_EXPERIMENTS.md).

Reproduce with `build.ps1 -AgricultureTest -NoPublish`, `tools/test-guided-agriculture-ui.ps1`, `tools/test-guided-agriculture-intro-ui.ps1`, `tools/test-guided-agriculture-replay.ps1`, and `tools/audit-agriculture-campaigns.ps1`. Screenshots, command logs, synthetic fixtures, saves and muted voice preferences remain under `artifacts/`. No live save or running game was changed. The stable desktop launcher selects the tested `harvest-49` build; subsequent experiments use `-NoPublish` until ready.

## September 14, 2026 — journeys-48

The simulation and desktop compile with V21 journey and promise opt-ins. The two focused simulation suites pass 205 assertions (128 journeys, 77 promises), covering all four seeds' real contact routes, partial and completed obligations, exact resource use, protected woodland, deadlines, and older-story isolation. `build.ps1 -JourneyTest` runs only these two suites; no broad legacy suite was rerun for this iteration.

The final promise checks also cover full dwarven stores at the deadline: partial delivery or arrival with the entire unpaid balance permits a cancellation without reward or penalty. Existing transfers remain delivered. An absent untouched promise, empty-handed arrival, or a recipient with room still incurs the ordinary failure penalty.

`tools/test-guided-journeys.ps1` passes 51 interface checks with five reviewed renders. `tools/test-guided-journey-path.ps1` passes 10 targeted graph checks for the known-detour/unknown-shortcut case and a visit across a regional border. Previews now share the actual movement path, expose only its known prefix and distinguish a known arrival from a fully known route.

`tools/test-guided-journey-replay.ps1` passes 67 checks using 36 ordinary recorded commands through turn 12: nearby promise acceptance, partial delivery, completion, exact state/report archive replay, V20 opt-out preservation and zero-influence delivery/cancellation. The replay campaign does not force resources or NPC positions. Separate UI admission fixtures are explicitly controlled.

`tools/test-fantasy-commitment-ui.ps1` passes 71 checks with ten reviewed renders, covering offers, progress, meal accounting, adviser links that do not spend influence, the protected-woodland Gather warning, full dwarven stores, and a ledger that stays open after delivery. `tools/test-journey-governors.ps1` passes 45 focused policy checks for food reserves, promise priorities, route intervals and legacy behavior.

Three 30-turn recorded campaign audits survived without stalled orders or unfinished battles. The first audit exposed a goblin salt-capacity trap. After the provision-use fix, the two affected runs were repeated: Pathfinder completed a goblin promise and met all three peoples; Envoy completed a dwarven supply promise. The original Steward run retained its valid cancellation when the partner died. These are bounded default-seed play audits, not comprehensive long-run balance or a rendering benchmark. Results are in `artifacts/governor-campaign-audit/summary.md` and `artifacts/governor-campaign-audit-tribute-fix/summary.md`.

All screenshots, synthetic saves and muted voice preferences are isolated under `artifacts/`. The latest completed desktop build is selected through the existing stable launcher. No live player save was overwritten and no OS input automation was used.

## September 14, 2026 — kindreds-47

Simulation and desktop compile. Focused relationship checks pass 44 assertions covering all six pairs, real proposal costs, temporary and lasting peace, alliances and broken pacts, actual adjacent NPC trade/combat/elimination, hidden-news filtering, bounded histories, legacy-rule isolation and real allied tactical support with population conservation. Focused story checks pass 809 assertions covering all 27 chapters and 81 choices, exact costs/ideology previews, meaningful war/peace effects, dead/unmet guards, opening priorities, cooldowns, knowledge benefits, affordability and duplicate-choice protection.

`tools/test-fantasy-diplomacy.ps1` passes 61 offscreen checks and produces eight reviewed images: met-only relationship sheets, all proposal pages, disabled actions, an actual goblin truce, contextual details, and the dwarf knowledge chapter with ideology and a ten-second governor preview. The previewed multi-colon command is the command recorded at expiry. Injected relationship fixtures are explicitly isolated and do not claim replay coverage.

`tools/test-fantasy-story-replay.ps1` passes 446 checks using actual recorded play through turn 36 (46 surviving people). The Envoy encountered goblin parley, demands, internal division, friendship and fall. Exact V20 roundtrips cover pending chapters, combat and ongoing state; a derived V19 opening retains the old rules without injecting the new feature. Saves, preferences and images stay under `artifacts/fantasy-story-replay` and `artifacts/fantasy-diplomacy-review`. No broad legacy suite or OS input automation was run. These checks establish the implemented branches and deterministic opening, not comprehensive long-run balance.

## September 14, 2026 — woodland-46

Simulation and desktop compile. Focused new-mechanic checks passed: 266 forest assertions and 146 fantasy-peoples assertions. Coverage includes shared density/yield behavior, legacy yield preservation, three distinct starting bands, preferred habitats, adjacent NPC movement, contact distance, real goblin battle entry and beginner survival across seeds 713, 714, 715 and 73421.

The offscreen desktop integration harness passed 75 checks: three visible species cards, guided/battle input priority, blocked world orders during combat, A auto-resolution, Space returning to the same world turn, and exact V19 replay at deployment, battle result and after combat. A derived V18 opening retains the original human roster and ecology. Seven actual renders cover opening, dense forest, the three species cards, first deployment/help and result. The default-seed raid arrived on turn 8; automatic defense lost three people. This is a focused opening check, not a long-run balance or OS input-automation claim.

Reproduce with `tools/test-fantasy-opening.ps1 -Build woodland-46`; screenshots and isolated save/preferences fixtures are in `artifacts/fantasy-opening-review`. The woodland density comparison is `artifacts/forest-checks/forest-density.png`. Visual inspection prompted a quiet paper wash behind the bottom status text so trees do not obscure the current order result. No broad legacy suite was rerun.

## September 14, 2026 — sketch-45

Replaced the detailed terrain atlas with a newly generated, sparse sepia outline set. All sixteen embedded sprites load successfully with clear source gutters. Simulation and desktop compile; the stable launcher selects `build/sketch-45`. Two offscreen views (guided opening and close mountain/river relief) were inspected for the simpler line style and correct compositing. No broad gameplay suite was rerun. This changes artwork and source guides only, with no simulation or save-format change.

Evidence: `artifacts/sketch-terrain-review/map.png` and `relief.png`; reproduce with `artifacts/sketch-terrain-review/render.ps1 -Build sketch-45`. The original detailed atlas is retained. Sources and the final built-in generation prompt: `src/Clio.Desktop/Assets/Terrain/ATLAS_V2.md`.

## September 14, 2026 — atlas-44

New terrain art was generated with the built-in image tool using Michael's original mountain, fir and grove sketches as style references. The selected sixteen-sprite sheet is embedded in the desktop build; its source and prompts are recorded in `src/Clio.Desktop/Assets/Terrain/README.md`. The simulation and desktop compile, and the stable launcher selects `build/atlas-44`.

The actual embedded atlas loads all sixteen cached sprites with no error. A focused offscreen harness renders the turn-three opening and a close mountain/river scene at 1920×1080, without opening a window, playing narration or changing a player save. Initial review prompted a wider native white color key to reduce matte fringes and a stronger paper halo behind region names. The two views were rendered again after those presentation changes. No broad gameplay suite was rerun; simulation rules and save format are unchanged.

Evidence and reproduction: `artifacts/terrain-atlas-review/map.png`, `relief.png`, and `render.ps1`.

## September 14, 2026 — reports-43

The desktop compiles and the launcher selects `build/reports-43`. Single-clicking a report expands one summary within the stack; double-clicking opens the original report even after card reflow or before repaint. A governor now displays its exact planned option with a monotonic ten-second countdown, allowing manual override. Known cultural region names appear directly on the map.

Nine focused report interaction checks passed, including reflow double-click targeting, expand/collapse, action-bar bounds and no simulation commands while reading. Thirty-two focused governor checks passed for immediate planning, deadline boundaries, unchanged deadlines during rendering, exact displayed choices on expiry, invalid-plan replacement and pointer/keyboard override. A separate region-label check confirmed known names, unchanged simulation/place knowledge, and no labels with empty exploration even when fog is disabled. Report, countdown and region-label renders were inspected. No broad suite was rerun.

Evidence: `artifacts/report-expansion-review`, `artifacts/governor-countdown-review`; countdown checks are reproducible with `tools/test-governor-countdown.ps1 -Build reports-43`. Report checks use `tests/desktop/GuidedReportStackChecks.cs`. These were offscreen native-handler checks, not live foreground mouse automation or long-run balance tests.

## September 14, 2026 — governance-42

The simulation and desktop compile successfully; the stable launcher selects `build/governance-42`. This update adds numbered guided choices, three governors, compact report cards, a replayable report archive, and darker parchment colors. No broad simulation suite was repeated.

| Focused check | Passed | Scope |
| --- | ---: | --- |
| Number shortcuts | 35 | Number row/numpad, absolute numbering across route pages, preview arrows/Enter, disabled/hidden choices, key release and held-key protection |
| Governor policy | 368 | Three profiles through turn 16, enabled choices, influence and storage constraints, bounded orders and movement, policy purity |
| Governor UI | 23 | Direct selection, held selection key, pause/takeover, recorded autonomous command, background/save/load handling, normal and minimum chooser layouts |
| Report archive | 18 | Detached summaries and receipts, pagination, exact save-replay reconstruction, stack and unchanged simulation |

Focused checks caught and corrected two input edge cases (held Enter with changed modifiers, held governor-selection key) and an opening archive baseline mismatch during replay of upgrade commands. The final minor changes replace report fallback glyphs with book icons and correct singular wording. Campaign stack, Reports and governor screens were rendered offscreen and visually inspected with the darker palette.

Evidence: `build/key-review`, `artifacts/governance-review`, and `artifacts/governance-42-report-review`. Reusable governor and archive harnesses are under `tests/desktop`. These checks do not establish long-run governor balance or live foreground input behavior. Existing player sessions were not stopped; reopening Clio selects the new build.

## September 14, 2026 — reports-40 presentation update

Simulation and desktop compiled successfully. The desktop launcher now selects `build/reports-40`. This iteration changes presentation only: routine turn reports hold for six seconds and fade over 0.8 seconds, hover pauses them, and deliberately opened explanations remain available. Important reports and decisions do not auto-dismiss. The fade reuses a small overlay bitmap only during its animation and does not advance game state or start audio.

Map tooltips wait 420 ms after pointer movement, cache their description, and disappear for panning, orders, camera changes or covering UI. They distinguish observed units and terrain from unknown land and explain the current guided rules. No broad simulation suite was rerun for these design changes; the prior results below retain their stated scope.

Ten focused hover checks passed against the built application, covering delayed reveal, drag suppression, UI priority, contextual unit descriptions, unchanged simulation state and hidden-information protection. A long tooltip was rendered offscreen and inspected without clipping. Evidence: `build/tooltip-review/tooltip-long.png`.

## September 14, 2026 — counsel-39 targeted verification

This release adds expression-aware advisers, report-to-map pointers, visible ideology projections, population/knowledge storage limits, close band encounters and headline-only event narration. [Scope and rules](COUNSEL_INTERFACE.md). Earlier `foragers-38` results below remain historical evidence and are not claimed as a rerun of this release.

An isolated compilation of the current simulation and `GuidedIdeologyChecks` passed **872 assertions**. These checks cover every existing decision option at neutral and both axis-limit edges, exact preview/result agreement, immutable snapshots, unavailable/stale choices, and repeated preview calls that preserve supplies, world state and both random streams. Evidence: [ideology-only output](../artifacts/ideology-check/output.log). This isolated executable did not update the stable build or operate a player game.

| Current release check | Status |
| --- | --- |
| Integrated simulation and desktop compilation | Passed; `build/current-build.txt` selects `counsel-39` |
| Guided simulation, storage and contact suites | 4,133 assertions passed: landscape 590, society 2,475, ideology 872, storage 72, close contact 124 |
| Existing guided desktop interaction and replay | 107 assertions passed: direct choices, minimum viewport, V18 save/replay, deterministic continuation, V16 migration and invalid-load isolation |
| Expression selection and embedded artwork | 62 policy assertions plus 168 art/audio assertions passed; all 45 embedded frames are distinct and cached; actual welcome and influence panels use the correct expressions |
| Map pointers and distinct foreign counters | 13 pointer and 6 contact assertions passed, including unchanged world state and fog protection |
| Headline narration and asynchronous cancellation | 9 concurrency assertions passed while a simulated audio-operation lock remained blocked; routine silence and headline/mute routing covered by the art/audio fixture |
| Decision and adviser layout inspection | Passed: opening, influence, leadership, minimum viewport, adviser choices and detail pages; final pointer/storage/contact screenshots inspected |

The five generated expression atlases were visually inspected before integration. Offscreen checks also compare the actual first two adviser panels against their expected portrait cells. The new audio checks generate no speech: they verify routing, mute, stale-request rejection and responsive cancellation, not voice quality or a measured gameplay frame-rate improvement. Prolonged interactive play and long-run balance are not established by these fixtures. The full legacy suite has not been rerun for this iteration.

Reproduce with `build.ps1 -GuidedTest`, `tools/test-guided-desktop.ps1`, and `tools/test-counsel-desktop.ps1`. The release compiled again after the final narration and UI changes; the targeted counsel desktop tests passed against that executable. No player game was closed, restarted or overwritten.

The layout review identified and corrected missing salt/wood symbols, redundant hover tooltips covering decision text, and a stack-count badge overlapping the visiting band's figure. Decision effects remain printed on their cards while hovering previews the axes. Colocated peoples retain distinct selectable counters; a redundant count is omitted when both groups are already shown. These presentation corrections were compiled after the targeted test run.

The four affected screenshots were rendered again and inspected at 1600×960 and 1050×700: resource glyphs, separate unit figures/banners and hovered decision effects are unobscured, and controls remain inside the viewport. The unchanged pointer screenshots show both an offscreen directional arrow and the framed route beside the adviser. Evidence: [layout images](../artifacts/counsel-layout-review/); fixture: `tests/desktop/CounselLayoutReview.cs`.

## September 14, 2026 — foragers-38 tested and corrected

The user resumed verification after the initial compile-only delivery. The existing simulation suite passed **478,805 assertions in 298.18 seconds**. Focused tests on the corrected guided simulation passed **3,065 assertions in 3.03 seconds**: 590 landscape/economy checks and 2,475 society checks. The legacy suite ran once; the subsequent fixes are confined to the new guided rules and presentation.

The final desktop passed **111 focused assertions**, including real pointer dispatch on a decision card at a 1050×700 client size, immediate choices, pending-event blocking, non-mutating drawing, V17 saves and deterministic continuation, V16 guided migration and invalid-load isolation. A separate visual regression pass confirmed known-land pixel privacy, Atlas controls, rendering/RNG invariance and daughter-band identity. Offscreen event and detail renders were inspected, including the four-option surplus event and minimum-size leadership screen. These fixtures did not open, replace or modify a player game or preference file.

Confirmed issues corrected:

- Direct hunting could bypass a pending decision. Hunting now waits for that decision, while selecting a legitimate hunt event still works.
- Renewed hospitality did not cancel an earlier exclusion order. Welcoming neighbors back now removes the active local restriction while retaining grievance history.
- The older modal heading was partly visible behind new decision sheets. Those sheets now use their own heading alone.

Eight ordinary 45-turn guided campaigns all survived, produced leadership/adviser decisions on turns 5/10, and brought the neighbor to the initial opportunity during turns 6–9. Six first contacts occurred during that window; two occurred through natural adjacency on turn 5. Twelve daughter bands became independent across the campaigns. Campaign checks took about 0.82–2.13 seconds across local runs, including world construction but excluding desktop rendering. Six separate ecology calendars through turn 90 generated 120 subsequent opportunities spanning 16 types; these scheduler fixtures do not demonstrate 90-turn survival balance.

Local map observations at 1600×960: the existing visual fixture took about 946 ms for its first regional draw, 83 ms for a warmed terrain redraw, and 12 ms for a cached draw. Guided screen renders including PNG output generally took a few hundred milliseconds. These are individual observations, not frame-rate guarantees. Live voice/audio quality and prolonged interactive play were not evaluated in this pass.

Reproduce the focused checks with `build.ps1 -GuidedTest` and `tools/test-guided-desktop.ps1`; add `-LegacyVisual` to the latter for the existing fog/rendering regressions. `build.ps1 -Test` runs the full core suite, including the new guided checks. The focused switch avoids rerunning the five-minute legacy suite for every guided tweak.

Local evidence: [legacy core](../artifacts/forager-release-review/baseline-core.log), [guided core](../artifacts/forager-release-review/guided-core.log), [visual checks](../artifacts/forager-release-review/desktop.log), [final guided desktop](../artifacts/forager-release-review/guided-desktop-final.log). The stable launcher continues to use `build/foragers-38`.

## Initial compile-only delivery — foragers-38

The simulation and desktop application **compiled successfully** using `build.ps1` without `-Test` or `-Render`. The successful build published `build/foragers-38` through `build/current-build.txt` for the stable launcher. No user game process was replaced.

This build contains land memory and evolving names, ecological opportunities, inherited habitat skills, an initial neighbor, leadership and adviser decisions, preservation, revised guided salt accounting, autonomous daughters and succession. [First ten turns](FIRST_TEN_TURNS.md) records scope and structural costs.

At that initial delivery, tests, screenshot renders, automated playthroughs and performance benchmarks were **paused at the user's request**. The resumed checks above supersede that limitation for the areas they cover. Earlier records below are historical evidence for their named builds.

## Verified deliverable

The current revision targets `build/mentor-23/Clio.exe`: persistent High/Moderate/Low/None adviser frequency, contextual beginner teaching, clearer food terminology and a repaired taskbar launcher. Its adjacent `Clio.Simulation.dll` contains the simulation with no Unity or drawing references. Earlier builds remain available; existing sessions are not replaced. Both desktop and taskbar shortcuts follow the stable launcher through `build/current-build.txt`. The build is produced locally with the Windows .NET Framework C# compiler.

## Adviser frequency, beginner lessons and desktop delivery

The final executable passes **2,193 native assertions**, followed by six-page rendering and save/load smoke checks. The simulation remains byte-identical to the previously tested `gathering-21` core; the 478,794 core assertions were not rerun for this presentation change.

| Review | Assertions | Evidence |
| --- | ---: | --- |
| Four native frequency buttons in council/watch settings, defaults, persistence, cadence, None suppression, manual access and stale-dismiss protection | 165 | [Frequency review](../artifacts/mentor-frequency-review/README.md) |
| Contextual teaching, actual food/salt/camp costs, current selected household, hidden-subject protection, four voices and text fit | 350 | [Lesson output](../artifacts/adviser-frequency-lessons-review/candidate/output.log) |
| Food terminology, totals, unchanged historical records, adaptive tooltip bounds and complete text | 65 | [Food review](../artifacts/food-reserves-review/REVIEW.md) |
| Native autoplay timer, manual takeover, camera and command behavior | 215 | [Controller output](../artifacts/mentor-controller-review/current-output.log) |
| Frozen V1–V9 fingerprints, full V10 game/RNG/journal round trips, migration, real gathering campaign and embedded artwork | 1,398 | [Integration output](../artifacts/mentor-release-review/output.log) |

The taskbar pin pointed directly to `artifacts/salt-ui-review/Clio.exe`, bypassing the current desktop launcher and explaining the old screenshot. That exact shortcut was backed up and repaired to the stable launcher. Both actual shortcuts are checked against the released executable, and a compiled version label now appears in the window title and footer. No player process was stopped. [Delivery evidence](../artifacts/mentor-launch-review/README.md).

High is the default when no valid preference exists. Explicit selections survive application restart and story replacement, including None; this supersedes the previous new-story guidance reset. None prevents automatic adviser cards even for critical concerns while retaining manual council readings. Moderate and Low limit routine readings; urgent/critical warnings bypass routine cadence when their frequency allows them. High and Moderate rearm unresolved warnings after three/eight turns. Beginner facts refresh when changing the commanded band, and their display does not mutate simulation state or saved history.

Native screenshots were inspected at normal and minimum viewports: full and compact adviser cards, simultaneous map inspection, all four frequency settings, food metrics and full tooltip explanations. The [smoke run](../artifacts/mentor-smoke/output.log) also checks exact-pixel fog privacy, map picking, game/RNG invariance, save replacement and invalid-load rejection.

Final SHA-256:

- `Clio.exe`: `FA0CF7E07169AC8906BCA233E274B6E05A49E1EDB212DEED154B8324E469A2BE`
- `Clio.Simulation.dll`: `AB4696D83F90CEB4EEDEE116BEEB0C453BE66F9FBC83C2B0C54A93F5EFC764BE`

## Adviser visibility and the opening briefing

The final desktop compiles cleanly and passes **2,515 native assertions**, followed by its separate six-page rendering/save smoke run. The simulation is byte-identical to the previously verified `gathering-21` assembly, so its 478,794-assertion result remains applicable; the core suite was not repeated for this presentation change.

| Review | Assertions | Evidence |
| --- | ---: | --- |
| Native reproduction and repaired selection/tab visibility, actual warnings and opening behavior | 90 | [Visibility review](../artifacts/adviser-return-review/README.md) |
| Opening announcement, dismiss/meet choices, long names, first-show and load behavior | 34 | [Opening review](../artifacts/advisory-opening-review/REVIEW.md) |
| Adviser, council and condition regressions, compact speech fit and input isolation | 778 | [Adviser regression](../artifacts/advisory-regression-review/REVIEW.md) |
| Native autoplay timer, manual takeover, camera and command behavior | 215 | [Controller](../artifacts/advisory-controller-review/REVIEW.md) |
| V1–V10 replay, complete game/RNG/journal preservation, gathering campaign and artwork | 1,398 | [Desktop integration](../artifacts/advisory-release-review/REVIEW.md) |

The released `gathering-21` was reproduced with a still-unread salt warning: a native banner click opened the inspector and suppressed its adviser card, and Economy also hid it. Adviser-routed events consequently had no automatic visible explanation in those contexts. A previously hidden guidance preference also silently acknowledged a fresh orientation. The repair preserves cards beside the inspector in a separate compact area, makes them visible on the other main tabs, and restores optional guidance for a genuinely new story. Modal decisions and active camera gestures retain precedence. Background card clicks and wheel input cannot activate obscured controls.

The new parchment briefing shows actual people, language, place, food and salt, immediate choices and the four advisers. Enter, Escape and Begin dismiss freely, including with zero actions. Meet advisers opens their profiles while leaving unrelated warnings unread. Existing saves do not replay the opening, including when loaded before a native first-show event. Rejected loads preserve the current presentation and game. Normal and minimum-client renders were inspected, including long names, simultaneous adviser/inspection panels and all three complete introductory paragraphs.

The final [smoke output](../artifacts/advisory-smoke/output.log) covers six pages/subviews, exact-pixel fog and Atlas controls, drawing/state/RNG invariance, map picking, events, V10 save/replay, atomic save replacement and rejected malformed loads. All fixtures and windows belong to the reviews; player saves and running sessions remain untouched.

Final SHA-256:

- `Clio.exe`: `B379E66808E2BB56CAF324204AC699FE3196033782C60B3587317B0CA321173B`
- `Clio.Simulation.dll`: `AB4696D83F90CEB4EEDEE116BEEB0C453BE66F9FBC83C2B0C54A93F5EFC764BE`

## Gatherings and readable map opportunities

The final simulation passes **478,794 assertions in 261.23 seconds**, including 183 new gathering checks. The final desktop passes **3,093 native assertions**, followed by the separate six-page rendering/save smoke run. Both assemblies compile cleanly.

| Review | Assertions | Evidence |
| --- | ---: | --- |
| Complete core, legacy fingerprints, long campaigns and new gathering rules | 478,794 | [Core](../artifacts/gathering-core-review/REVIEW.md) |
| V1–V10 replay, migration, physical meeting campaign, gifts and exact ledgers | 1,398 | [Desktop integration](../artifacts/gathering-review/REVIEW.md) |
| Gathering choices, native input, records, privacy, long names and four-voice text fit | 408 | [Gathering UI](../artifacts/gathering-ui-review/REVIEW.md) |
| Existing council, side guidance and condition UI | 681 | [UI regression](../artifacts/gathering-ui-review/regression/output.log) |
| Raised badge picking, actual move costs, fog, minimum viewport and modal blocking | 85 | [Map opportunities](../artifacts/gathering-marker-review/REVIEW.md) |
| Native autoplay timer, manual takeover, actor/camera behavior and V10 replay | 215 | [Controller](../artifacts/gathering-controller-review/REVIEW.md) |
| Existing council opinions and read-only evidence | 306 | [Council policy](../artifacts/gathering-council-policy-review/REVIEW.md) |

A real saved campaign runs from the existing V9 world through recorded enablement, an accepted invitation, ordinary guest travel, a physical meeting, an exact food/salt gift, a return agreement and a fulfilled return. Full state and journal round trips cover the active stages. Refused invitations still pay the disclosed preparation cost; invalid actions spend nothing. Core and UI checks cover missed attendance, hostile or unavailable participants, blocked approaches, real departure requirements, donor reserves including companion care, stale confirmations and hidden records.

Known compass, grain and salt badges are directly hoverable even where their raised artwork lies outside the ground polygon. Dedicated tooltips explain the opportunity, selected-band movement cost and actual action, with immediate badge/hex emphasis. Unit stacks retain priority; unseen terrain and resources cannot change the exposed notes. Normal and minimum-size images were inspected, including very long custom names in the confirmation panel. [Normal compass hover](../artifacts/gathering-marker-review/01b-seeded-compass-hover.png), [gathering accounts](../artifacts/gathering-review/gathering-trade-ledger.png).

The final [smoke run](../artifacts/gathering-smoke/output.log) verifies six pages and subviews, map picking, exact-pixel fog/Atlas controls, drawing/state/RNG invariance, events, save/replay, atomic save replacement and malformed-load rejection. Reviews use isolated fixtures and test-owned hidden windows; player sessions and saves are untouched. New stories use V10. Preserved older binaries provide the frozen replay baselines; no historical fingerprint was regenerated from the new rules.

Final SHA-256:

- `Clio.exe`: `E802E66561AD603399242DA93BA948974EC58590E10185D2C4ED3CA395E97221`
- `Clio.Simulation.dll`: `AB4696D83F90CEB4EEDEE116BEEB0C453BE66F9FBC83C2B0C54A93F5EFC764BE`

This is the first gathering slice. It does not implement the proposed assembly, access-right, chiefdom or Agricultural Revolution systems. Their notes remain in [future development](FUTURE_DEVELOPMENT.md).

## Four voices at the council

The final `council-20` desktop compiles cleanly as C# 5 with four embedded original painted portraits. **2,517 native assertions** pass against the final executable, followed by its separate six-page rendering/save smoke checks:

| Review | Assertions | Evidence |
| --- | ---: | --- |
| Distinct opinions, observed evidence, competing priorities, legacy fission and full state/RNG purity | 306 | [Council policy](../artifacts/council-policy-review/REVIEW.md) |
| Four voices, preference, text fit and inspection routing | 506 | [Council UI](../artifacts/council-ui-review/REVIEW.md) |
| Existing side guidance and condition UI behavior | 175 | [Side cards and alerts](../artifacts/council-ui-review/output.log) |
| V1–V9 replay, household accounting and embedded artwork | 1,315 | [Desktop integration](../artifacts/council-review/REVIEW.md) |
| Native autoplay timer, actor/camera changes, manual takeover and V9 replay | 215 | [Controller](../artifacts/council-controller-review/REVIEW.md) |

The four advisers evaluate the same factual concern and offer their own recommendation, its cost, and an attributed opposing reply. Tests cover supplies, threats, founding guidance, real daughter creation, dispositions, wandering, drift, recorded secession, discoveries and companions. Actual Classic nontribal fission receives truthful immediate-independence advice. Hidden terrain, enemies and seceded inventories cannot change observable evidence or leak into a target. The complete game and random state remain unchanged by evaluation, selection, preference and rendering.

The new council keeps all four portraits accessible, with separate concern filters and a quiet profile view when no warnings are active. Favoring a voice changes the default ordinary speaker, while urgent and critical warnings retain their specialist; it does not change report priority, acknowledgements, autoplay or game rules. The preference lasts only for the application session. Stale callbacks cannot acknowledge a later occurrence or unseen escalation. Links select the actual advised household and subview. Missing former-household targets leave counsel open instead of navigating to unrelated records; observed foreign records preserve the commanded household.

Normal, maximum-name and 1034×661 client layouts were rendered and visually inspected. All four voices, map side portraits, urgent overrides, foreign independence, quiet profiles and the corrected two-line preference note remain legible. Portrait resources load from a detached working directory with no loose assets, and restore the drawing transform and clip.

The final [six-page smoke run](../artifacts/council-smoke/output.log) passes map picking, exact-pixel fog/privacy and Atlas controls, drawing/state/RNG invariance, page/subpage and event rendering, save/replay, replacement and malformed-load rejection. The controller recorded zero camera-follow failures. Reviews use isolated fixtures and test-owned hidden native windows; no player session or save is changed.

The simulation DLL is byte-identical to `peoples-19`, whose 478,611-assertion core result remains recorded below. The complete core suite was not repeated for this presentation change. Save format V9 and prior story compatibility are retained.

Final SHA-256:

- `Clio.exe`: `F900CB856C5EAEE1907B0DA3462348014168E039CDDAB5A129BF12048BB84FC2`
- `Clio.Simulation.dll`: `A54D7586DBD9D39B461080FF8DF147450B3C8023446F6D7B87D3F914CD857378`

## Dispositions, independence and side advisers

The final `peoples-19` desktop compiles without warnings. Its exact simulation assembly passes the complete **478,611-assertion core suite**, including all existing legacy suites and 3,909 new personality checks. Native checks cover the new rules, presentation and older story compatibility:

| Review | Assertions | Evidence |
|---|---:|---|
| Complete core, old fingerprints and personality campaigns | 478,611 | [Core and balance evidence](../artifacts/personality-review/REVIEW.md) |
| V1–V9 replay, migration, autonomous movement and household ledgers | 1,301 | [Desktop integration](../artifacts/peoples-review/REVIEW.md) |
| Automatic fullscreen, restore, aspect ratios and input | 162 | [Startup and native windows](../artifacts/startup-review/REVIEW.md) |
| Side guidance, current condition UI and pure adviser policy | 226 | [Adviser side cards](../artifacts/adviser-side-review/REVIEW.md) |
| Personality displays, deadlines, Hold and ownership guards | 77 | [Units and band cards](../artifacts/personality-ui-review/REVIEW.md) |
| Native autoplay timer, actor/camera changes, takeover and V9 replay | 215 | [Controller review](../artifacts/peoples-autoplay-review/REVIEW.md) |

Four unmodified 120-turn autoplay campaigns produced **11 visible secessions with dispositions versus zero under the prior behavior**. All four original tribes survived in both modes; the combined 3,750 decisions made progress without rejected-order loops. Twelve supplied ten-close manual scenarios produced six secessions versus zero, with 33 ordinary voluntary journeys. These are comparative test scenarios, not a guarantee for every seed or a claim of final balance.

A separate desktop campaign reaches Turn 120 with nine voluntary journeys and three independent peoples. Its population and food receipts reconcile after every command, and the complete V9 game, receipts, journal and RNG state replay exactly. V1–V8 compare against historical binaries/fingerprints; V9 records whether dispositions applied at founding or were introduced by `enable-personalities` after replay. Invalid loads preserve the active story.

The native startup event enters borderless fullscreen on the current monitor and offers a dismissible introduction. F11 restores the prepared window exactly. Side advisers prioritize current dangers and important developments, yield to map inspections, and expose fuller counsel without issuing a game order. Tests cover repeated/stale dismissal, optional guidance, retirement after secession/death, ordinary salt warning presentation, actual-loss modal priority, privacy, long names and minimum client dimensions. Dispositions and actual near/far deadlines remain legible; Hold spends the correct household's remaining actions and prevents voluntary travel while retaining normal upkeep/contact rules.

The final six-page smoke run passes map picking, pixel privacy, Atlas positive controls, drawing/state/RNG invariance, page/subpage and event rendering, save/replay, replacement and malformed-load rejection. [Smoke output](../artifacts/peoples-smoke/output.log). All tests use isolated fixtures and test-owned native windows without changing the player's open game or saves.

The **1,981 native assertions** include real WinForms autoplay timer ticks, suspension during map gestures/navigation, actor switching and camera following, manual takeover through advisers and P, full V9 replay, salt-warning specificity, historical modal queue/resume and event-pause preferences. A shortened ten-turn fixture still exercises three different controlled actors; the added timer/event tests use bounded waits. No camera-follow failure occurred. [Controller output](../artifacts/peoples-autoplay-review/current-output.log).

Final SHA-256:

- `Clio.exe`: `DF846BFEC860436072A5942463FBF79202459129B0E3053210BCA60594E82185`
- `Clio.Simulation.dll`: `A54D7586DBD9D39B461080FF8DF147450B3C8023446F6D7B87D3F914CD857378`

## Diplomacy after the first separation

The final `diplomacy-18` desktop compiles without warnings and passes **614 focused native assertions**, plus its six-page rendering/save smoke checks:

| Native review | Assertions | Evidence |
|---|---:|---|
| Secession gate, observed foreign polities, relations and persistence | 52 | [Diplomacy policy](../artifacts/diplomacy-policy-review/REVIEW.md) |
| Six-tab navigation, blank page, records, inspection and privacy | 57 | [Diplomacy UI](../artifacts/diplomacy-ui-review/REVIEW.md) |
| V1–V8 replay, upgrades and household accounting | 505 | [Integration](../artifacts/diplomacy-review/REVIEW.md) |

The page body stays pixel-identical and free of content controls for a new story, four known starting founders, and a controlled daughter band. A real split followed by sixteen missed reunion closes unlocks it only on the recorded secession; fifteen closes remain locked. The derived records include living observed foreign members only, group bands by polity, retain recorded player-origin lineage, and use actual feuds for Enemy status. Loaded legacy independent splits do not invent a qualifying secession. An actual long V7 write/reload preserves the game and derived diplomatic report.

All six navigation slots were clicked in native and 1034×661 client layouts, including the separate History and Diplomacy mappings. Tests cover actual hostile encounters, visibility loss after a stale inspection button, Atlas hidden-data pixel invariance, actor-preserving inspection, pagination, adviser-modal protection and pure rendering. Blank, neutral, enemy, long-name, minimum-size and paged screens were visually inspected.

The smoke run passes all six pages, subpages, events, map picking, known-land pixel privacy and Atlas controls, drawing/state/RNG invariance, save replay, replacement and malformed-load rejection. [Smoke output](../artifacts/diplomacy-review/smoke-output.log). All processes and fixtures are isolated from the player's game and saves.

The simulation DLL is byte-identical to the preceding release. No simulation rule, diplomatic command or save field was added; the full core suite was not repeated. The page currently reports Neutral or Enemy and neighboring presence; friendship, rivalry and treaty mechanics remain future work.

Final SHA-256:

- `Clio.exe`: `B84F99F50270874A83C830EAC452B76C4A2F2D813C3B03DE0A95A6D90DA9925C`
- `Clio.Simulation.dll`: `435BFD9C821BAEA5D2681D3587C5B964C94C64C7C714BEF7A7C0727B43DCE252`

## Economic and military advisers

The final `advisers-17` desktop compiles without warnings and passes **819 focused native assertions**, plus native rendering and save smoke checks:

| Native review | Assertions | Evidence |
|---|---:|---|
| Current-state advice, forecast outcomes, hostility and knowledge boundary | 51 | [Adviser policy](../artifacts/adviser-policy-review/REVIEW.md) |
| Council, notices, acknowledgement, links, input and text fit | 69 | [Adviser UI](../artifacts/adviser-ui-review/REVIEW.md) |
| V1–V8 replay, upgrades and exact household accounting | 505 | [Integration](../artifacts/advisers-review/REVIEW.md) |
| Real autoplay timer/controller, actor switches, camera and takeover | 194 | [Controller log](../artifacts/advisers-review/autoplay/current-output.log) |

Policy checks compare warnings with actual turn-end hunger and salt losses. They cover controlled daughters, dead households, self-sustaining camps, companion care, thresholds and Warning/Urgent/Critical escalation. Military advice requires established hostility and explored same/adjacent land, with one report per enemy. Neutral, distant, dead and unknown enemies are excluded. Evaluation preserves the complete game and random state.

UI checks cover the C shortcut, council pause/manual close, blocked gameplay keys and map input, economic links to the affected daughter, observed-enemy inspection preserving the correct actor, and rejection of a target that is no longer observed. Dismissal remembers the displayed severity and occurrence; an old close button cannot acknowledge an unseen escalation or a later recurrence. History notices remain recorded when adviser notices use their compact display area. Normal and long-name council pages, pagination, map notices, hidden-enemy mutations and the 1034×661 client layout were rendered and inspected. The longest tested 40-character names retain the complete main title and explanation at 22px and 16.5px; ordinary text remains larger.

The final smoke run passes map picking, known-land pixel privacy, Atlas positive controls, drawing/state/RNG invariance, page/subpage and event rendering, save/replay, atomic save replacement and malformed-load rejection. [Smoke output](../artifacts/advisers-review/smoke-output.log). All tests use isolated fixtures and hidden processes without touching a player session or save. These are native handler/timer/render checks, not full OS input automation.

The simulation DLL remains byte-identical to `atlas-16` and `landscape-15`. No simulation rules or save format changed, and the complete core suite was not repeated. Adviser acknowledgements are presentation state and reset after a successful load or new story. Older revision results below are historical evidence.

Final SHA-256:

- `Clio.exe`: `DC1AA10D727AB9CACB2479CCA0C34D11703EEB1279A49AAD262D0DDC29645778`
- `Clio.Simulation.dll`: `435BFD9C821BAEA5D2681D3587C5B964C94C64C7C714BEF7A7C0727B43DCE252`

## Atlas framing, crowded hexes and band navigation

The final `atlas-16` desktop compiles without warnings and passes **688 focused native assertions**, plus its native rendering/save smoke checks:

| Native review | Assertions | Evidence |
|---|---:|---|
| V1–V8 replay, upgrades and exact tribal accounting | 505 | [Integration](../artifacts/atlas-review/REVIEW.md) |
| Selected-band card, crowded roster, privacy and minimum-window input | 73 | [Band UI](../artifacts/band-panel-review/REVIEW.md) |
| Next-ready selection and known-land reunion routes | 39 | [Navigation](../artifacts/band-navigation-review/REVIEW.md) |
| Bounded crowded-hex drawing, complete group access and badge input | 31 | [Crowd renderer](../artifacts/crowd-renderer-review/REVIEW.md) |
| Connected relief, forests, rivers and hidden-land privacy | 40 | [Landscape art](../artifacts/atlas-relief-review/REVIEW.md) |

The crowd fixture creates twelve actual controlled tribal bands and twenty-four animal groups on one cell. The map keeps a representative party, at most one animal counter and a group-count badge, while the roster retains all 36 IDs. Actual scaled mouse dispatch opens the roster. A regression locates a badge extending over a different geometric hex and verifies that hover preview and right-click use the badge's cell, preserve the commanded actor and open the correct encounter without spending an action. Resources yield space to units, with at most one opportunity beacon per unoccupied cell.

Navigation checks cover manual takeover, ready-band cycling, dead/foreign/stale actors, reunion contact status, terrain action costs, remaining actions, blocked and unknown routes, and live leader movement. Reunion paths are previews, not queued orders. Band-card tests distinguish tribe totals from each household's supplies, test pagination and stale targets, and verify that overlays block map input. The 1034×661 client layout, crowded roster, expanded edge tooltip, terrain and reunion route were rendered and visually inspected.

The final native smoke checks pass map picking, exact-pixel known-land privacy in Terrain, Speech and Polities, hidden-neighbor mutations, Atlas positive controls, drawing/state/RNG invariance, five-page and subpage rendering, save/replay, save replacement and invalid-load rejection. Whole Atlas retains its observational debug behavior, including unseen counters; unexplored places cannot open an inhabitants roster or receive movement orders. [Smoke output](../artifacts/atlas-review/smoke-output.log).

No simulation source or save format changed. The shipped simulation DLL is byte-identical to `landscape-15`; its 474,702-assertion core run below is retained evidence, not a new run for this presentation revision. Frozen earlier replay fingerprints were not regenerated. All tests use isolated fixtures and hidden processes, without controlling the player's window or saves.

Final SHA-256:

- `Clio.exe`: `7DBA7352490F10562BCDE7A9F0E4E279521D0430C34F5B71075F45E8C70491ED`
- `Clio.Simulation.dll`: `435BFD9C821BAEA5D2681D3587C5B964C94C64C7C714BEF7A7C0727B43DCE252`

The following sections retain results for earlier named revisions.

## Salt, tribal households and landscape travel

The complete simulation suite passed **474,702 assertions in 258.84 seconds** against the final `landscape-15` DLL. This includes **9,044 salt**, **8,035 tribe**, and **8,798 terrain** assertions, plus the existing geometry, language, historical-template, naming, time, domestication, encounter and autoplay checks. Counts include repeated invariants across worlds and turns, not that many independent scenarios. [Full core output](../artifacts/landscape-review/core-output.log).

Salt trials kept all twelve tested bands alive through turn 141. All four tribal trials reached turn 81 and included 446 orders addressed to a daughter. All four terrain trials reached turn 101; deterministic twin replays and focused cases cover actual two-action movement, encounter approaches, river visibility and NPC effort limits. These establish tested behavior, not final game balance or guaranteed survival.

The final executable and DLL also passed **898 focused native assertions**:

| Native review | Assertions | Evidence |
|---|---:|---|
| V1–V8 replay, upgrades and exact tribal accounting | 505 | [Integration](../artifacts/landscape-review/REVIEW.md) |
| Real autoplay timer/controller, actor switches, camera and takeover | 194 | [Autoplay](../artifacts/tribes-autoplay-review/REVIEW.md) |
| Useful-place drawing, river privacy, movement and approach costs | 43 | [Terrain/map](../artifacts/terrain-map-review/REVIEW.md) |
| Daughter selection, supplies, orders, encounters and stale controls | 44 | [Tribal Units](../artifacts/tribe-units-review/REVIEW.md) |
| Floating controls, guide, text fit and visual toggle | 33 | [Landscape UI](../artifacts/landscape-ui-review/REVIEW.md) |
| Salt ledger, forecasts and household links | 40 | [Salt UI](../artifacts/salt-ui-review/REVIEW.md) |
| Fatal causes, final household, dismissal and minimum-window ending | 39 | [Ending](../artifacts/ending-review/REVIEW.md) |

Historical compatibility uses frozen original V1–V5 fingerprints and actual V6/V7 game and journal hashes captured from the preserved `tribes-14` binaries. New V8 journeys reproduce the complete game, river geography, household accounts, journal and private random streams. Invalid loads leave the active story unchanged. Normal Load replays first, then records current-rule introductions for future play; it does not rewrite past movement or annex old independent peoples.

The final native smoke run passed exact-pixel known-land privacy in Terrain, Speech and Polities, hidden-neighbor mutations, Atlas positive controls, rendering/state/RNG invariance, picking, the main pages and Economy/Culture subpages, save/replay, atomic replacement and malformed-load rejection. Starting map, river, movement/encounter costs, opportunity guide, salt, tribal Units and ending screens were visually reviewed, including minimum-window guide and ending layouts. All checks use hidden isolated processes and fixtures, never the player's live window or saves. [Smoke output](../artifacts/landscape-review/smoke-output.log).

Local smoke observations at 1600×960 were 37.8 ms for a camera preview and 6.1 ms for a cached regional redraw. Initial regional drawing took 254.4 ms and warmed full drawing took 59.2 ms. These are single-run observations, not a frame-rate guarantee. The map remains native 2D illustration over a globe; mountains and river crossings use the same two-action budget shown in the UI. Glowing opportunities still require ordinary gathering/exploration actions.

Final SHA-256:

- `Clio.exe`: `E788F9BA325885C75B41A5ED5568A059137834A6014878F897162BD9E4EC11FB`
- `Clio.Simulation.dll`: `435BFD9C821BAEA5D2681D3587C5B964C94C64C7C714BEF7A7C0727B43DCE252`

The sections below retain evidence and behavior descriptions for earlier named revisions. They are historical records, not additional runs or current limitations of `landscape-15`.

## Right-click orders and reference-inspired artwork

The `orders-12` release passed **93 right-click order assertions**, **115 map interaction assertions**, **67 card checks**, **110 ledger/replay assertions**, **25 unit-art checks** and **32 terrain checks**: **442 focused checks** in total. Its native smoke run also passed exact-pixel fog privacy, picking, main pages, save/replay, replacement and rejected loads. No simulation source or save format changed in that revision; the full core suite was not repeated then.

The commanded band is separate from the inspected place. Tests compare a real right-click move with direct `Game.Move`, including companions, actions, food, the complete game state and private RNG. V1/V5 replays and a seeded committed encounter reproduce exactly. Invalid terrain, unknown atlas cells, ice reserves, stale/dead/non-player selections, UI overlays, drag and letterbox input add no movement command. Occupied destinations open the existing encounter sheet with the destination's group before commitment. [Order evidence](../artifacts/orders-review/REVIEW.md).

Original procedural parties, cloth standards and gold command rings preserve picking and identity at regional and atlas scales. Terrain fixtures cover ten biomes, repeated-render determinism, navigation subsets and unchanged game state. Known-land, detail, atlas, sprite sheets and biome comparisons were visually inspected. [Unit art](../artifacts/unit-party-review/REVIEW.md), [terrain comparison and timing limits](../artifacts/terrain-12-review/REVIEW.md).

Observed integrated draw times on the final build were approximately 29.2 ms for a camera preview and 5.1 ms for a cached regional redraw; these are local measurements rather than frame-rate guarantees. Larger terrain sprites cost more in isolated drawing tests, so camera movement uses fewer of the same placements. Full illustration returns after settling.

This is native 2D illustration over the globe. It does not claim Civ IV's 3D terrain, animated character models or dynamic lighting. Player-controlled movement remains one adjacent hex per action; companions follow the band and multi-turn paths are not queued. All reviews run hidden isolated processes rather than controlling the player's game window.

## Quieter map and contextual information

The Map uses a full-width canvas, a slim household ribbon, six essential dock controls, and grouped Map views, Orders and Watch settings menus. Delayed hover notes and dismissible selection cards provide local facts and relevant ledger links. Ordinary event notices are compact; important event and encounter reading sheets retain their existing behavior. The simulation and save format are unchanged.

The native `build.ps1 -Render` checks pass against this release, including map picking, exact-pixel fog privacy, all main pages and subpages, event rendering, save/replay, replacement and rejected loads. The existing **110 ledger desktop assertions** and **113 Economy checks** also pass against `map-11`, preserving replay baselines, navigation, Units ownership, economic accounting and hidden-household privacy. The complete core suite was not repeated for a presentation-only change.

The release also passes **115 map interaction assertions** and **67 card checks**: a real delayed tooltip timer, pure selection and hover, unseen-data pixel invariance, stacked unit selection, stale target handling, menu/card/toast hit protection, menu switching, drag/wheel dismissal, scaled and letterboxed picking, deep links and replay resets. The four focused suites total **405 checks**.

Known and unknown land, band and animal cards, domestic benefits, hostile dragons, long names and edge hover placement were rendered and visually inspected. The compact paragraphs were measured and shortened where the installed fonts would clip them. [Card review evidence](../artifacts/map-card-review/REVIEW.md) and [map input review](../artifacts/map-review/REVIEW.md) record the focused checks and final binary hashes. These are isolated native rendering and handler checks, not foreground OS mouse automation; no player process or save was touched.

## Zholhen, Culture, Economy and Units

The main navigation is Map, Economy, Culture, Units and History. Culture contains Practices and Language; Economy contains Overview, Demographics, Resources, Trade and Finance. The Units roster lists only the living commanded band and its owned living companions, with role filters, stable selections, pagination and map-inspector links. Daughters remain autonomous.

New Zhol stories explicitly save **Zholhen** as the founding name, including when the New Story name input is blank. Older blank-name stories retain their released naming recipe and custom names stay authoritative. No simulation source or save-format change was needed for this presentation revision; the preceding 448,825 core-assertion run below remains historical evidence rather than a newly repeated core run.

Economy displays recorded demographic and provision changes, the actual gathering multipliers, domestic benefits and care, and conditional end-turn forecasts from the shared simulation helpers. Finance uses provisions rather than inventing a currency balance. Trade lists explored peoples and explicitly states that goods exchange, prices and trade orders are not yet simulated.

The final release passes **110 focused desktop assertions** covering eight actual V1–V5 replay baselines, explicit Zholhen naming, Culture/Language navigation and paging, event deep links, Units ownership/filtering/stale selections, Finance arithmetic, and hidden-household privacy. [Desktop regression evidence](../artifacts/ledgers-review/REVIEW.md).

It separately passes **113 Economy checks** covering all five subpages in opening, recorded, dense, hungry and ended states; complete rendering purity; actual twelve-turn provision reconciliation; shortfall and terminal accounting; both pagers; and explanatory text fit. An actual Classic dragon hunt supplies a regression fixture for encounter deaths before and after upgrading to MobileUnits. Both the cause row and population-chart footnote retain those deaths. Normal, dense and minimum-window layouts were inspected. [Economy evidence](../artifacts/economy-review/REVIEW.md). Both harnesses record hashes matching the final release; no player process or save was touched.

`.\build.ps1 -Render` passes the native smoke checks: all five main pages plus Economy and Culture sub-tabs render, map picking and fog/privacy checks pass, and save/replay, replacement and invalid-load checks succeed. Earlier named validation runs follow below.

## Turn iterations and cultural place names

The complete core suite passes **448,825 assertions**, including **5,391 place-name checks**, against the final simulation source. The initial `.\build.ps1 -Test -Render` run passed 448,822; the final isolated core run adds three assertions for attacking a neutral foreign companion without borrowing its owner's or a bystander's maps. The final `.\build.ps1 -Render` native build and smoke run also pass. Naming checks cover distinct local names for every hex, independent same-language discoveries, exact foreign-name adoption and relaying, stable labels after later arrival and language branching, peaceful contact and attack exclusion, inherited daughter maps, read-only queries, deterministic replay and legacy upgrades. The earlier rules and released legacy fingerprints remain covered. Most counts are repeated invariants across cells or states, rather than that many separate scenarios.

The interface presents **Map, Economy, Culture, Languages, History** and measures progress in turns. New Story has no calendar selector; older stories retain their simulation calendars internally. Names are displayed on individual known hexes and in a dedicated inspector, with event notices for borrowed maps. [Implemented naming rules and limits](PLACE_NAMES.md).

The focused desktop review passes **223 assertions** against the released binaries. Eight V1–V4 fixtures match actual old-build core hashes and preserve their original save bytes. V5 upgrades and a 37-turn, 96-command journey replay every people's remembered names and sources; eleven malformed V5 fixtures leave the active story unchanged. Five-page exact-pixel checks protect hidden foreign maps, including the unknown original author of a relayed name. [Replay and privacy evidence](../artifacts/place-review/REVIEW.md).

The isolated native presentation review passes **1,098 assertions** against the final `places-09` binaries: all four saved calendars display turns, New Story has no pace choice, five renamed pages navigate and render, turn advancement agrees with the displayed labels, and a place-name event opens the Names inspector. Direct, inherited, shared and unrecorded name views and the simplified New Story dialog were visually inspected. [UI review evidence](../artifacts/turn-ui-review/REVIEW.md). These are native rendering and handler tests, not foreground OS input automation.

The native smoke run passes exact-pixel fog/privacy checks in Terrain, Speech and Polities, map picking, drawing/state purity, five-page rendering, save/replay, atomic replacement and rejected loads. The following sections retain evidence for earlier named revisions.

## Fullscreen revision

Command:

```powershell
.\build.ps1 -Render
.\artifacts\fullscreen-review\review.ps1
```

The focused native review passes **150 assertions** against the final `fullscreen-08` binaries. It verifies full-monitor borderless bounds; exact normal and maximized window restoration; F11, Alt+Enter and held-key suppression; event/encounter preservation and Escape ordering; footer controls; resize gesture cancellation; and current-monitor refitting after a local display-change message. Rendering and input checks cover 1440×1000, 1600×960, 1920×1080 and 2200×900 clients, with proportional artwork, correct map picks and no map input through the surrounding margins. Fullscreen changes preserve the simulation, random streams, journal, commands and autoplay state.

The native smoke run also passes five-page rendering, exact-pixel fog/identity checks, map picking, save/replay, atomic save replacement and rejected-load checks. Fullscreen world/event and tall/ultrawide screenshots were inspected. [Focused evidence, hashes and reproduction notes](../artifacts/fullscreen-review/README.md) distinguish hidden native-window and handler tests from foreground OS input automation or physical monitor hotplug testing. No running player process was changed. No simulation source changed in this revision; the complete core count below is from the preceding Zhol run, not a new fullscreen core run.

## Zhol revision

Command used for `zhol-07`:

```powershell
.\build.ps1 -Test -Render
```

The Zhol revision's complete core suite passes **443,434 assertions**, including **822 Zhol checks**, **813 founding-template checks** and all retained world/language/simulation, autoplay, time, domestic and encounter checks. The new checks verify the exact proper name and twelve roots, frozen v1 profile, distinct people name, inventory validity, seed independence, descent, borrowing, parent immutability, other founders and gameplay parity. Most assertions are repeated geometric or state invariants across cells and turns, not that many independent scenarios.

Its native desktop review passes **1,951 assertions** against the final `zhol-07` binaries: all five selector mappings, both dialog constructors, actual preview text fit, default game language, fresh-dialog Zhol defaults after older loads, explicit alternatives, custom people names, V4 Zhol replay and exact save bytes, original V1–V4 roots/headers, rejected-load atomicity, and rendering purity. The Zhol New Story, Languages and World screens were rendered and inspected. Reproduce with `artifacts/zhol-review/desktop-review.ps1`; hashes and output are stored alongside it. The complete native smoke run also passes five-page rendering, exact-pixel fog/identity checks, map picking, save replacement and replay. These are native render/handler tests, not full OS input automation.

The following table retains the earlier chapters-05 checks, whose core aggregate was **437,953 assertions**. Separate journal and native-dialog checks below are not included in that core total.

| Area | Evidence |
|---|---|
| World | 214,430 assertions; subdivisions 0–4 and six seeds; connected reciprocal adjacency; exactly 12 pentagons; remaining cells hexagons; shared corners; complete 4π spherical area; pole connectivity; deterministic generation; all ten biomes |
| Languages | 6,903 assertions; 45 seed/palette combinations; repeatable lexicons; consistent inherited sound laws; parent immutability; stable naming recipes; multigeneration branches; borrowing provenance; custom inventories |
| Simulation | 196,268 assertions; rejected commands do not mutate stocks/actions/random state; food/population bounds; fission conservation; one animal contact per turn; deliberate domestic lineage formation; garden security/reset rules; habituated wildlife reproduction and resumed migration; terminal state |
| Repeatability | Eight seeds run through paired 120-turn policies; state and chronicles compared, including random-stream state |
| Native presentation | Actual 1600×960 renders of World, People, Knowledge, Languages and Chronicle, plus planetary zoom and the event reading sheet |
| Map interaction | Visible interior cell centers pick back to their cell IDs |
| Persistence | Played commands save/load to the same turn/population/food; replacing an existing save succeeds; invalid-version load is rejected without changing the active story |

The retained legacy food-aware policy survived all eight 120-turn runs without hunger events. Ending populations ranged from 383 to 417, with zero to four domestic groups. These legacy results do not describe the new aggregate historical calendar or its revised lineage-support limits. They show a viable tested path, not balance or guaranteed success for an uninstructed player.

## Mobile units and encounters revision

Encounters-06 adds individually selectable moving groups, targeted approaches/attacks, species-specific trust, persistent wounds, band feuds, foreign companion combat and ownerless-companion release. V4 records the initial rules and supports a logged Classic-to-MobileUnits transition without changing earlier replay semantics. [Implemented rules and limitations](UNIT_ENCOUNTERS.md).

The isolated renderer harness passes **4,918 assertions** plus the existing exact-pixel terrain/speech/polity privacy and identity checks. It verifies dense 36-group picking at regional and globe scale, moving band/animal hit targets, final arrival frames, fog transitions, clipping and full simulation/encounter/RNG purity. An actual end-chapter fixture moves an independent band, its dogs and wild deer; their records and presentation transitions are checked. Regional, dense-stack, movement, wound and foreign-domestic-hostility renders were inspected. Most of this count consists of sampled clipping pixels. Reproduce with `artifacts/mobile-renderer-review/renderer-review.ps1`.

The journal checks pass **7,556 mobile assertions** and all **9,510 retained Classic assertions**. Coverage includes exact selected targets, trust/chances, wounds/casualties, NPC raids, terminal attacks and approaches, foreign-companion feuds, immediate surviving companion releases, hidden-activity privacy, rules upgrades and complete paired replay with gross food/population reconciliation. Four autoplay histories include actual autonomous encounters and animal movement; controlled combat fixtures exercise difficult branches. Reproduce with `artifacts/encounters-review/journal-mobile-review.ps1` and `artifacts/chapters-review/journal-review.ps1`; [journal evidence and scope](../artifacts/encounters-review/JOURNAL_REVIEW.md).

The complete core suite passes **442,458 assertions**, including **4,505 mobile encounter assertions** and all retained checks. Five paired mobile campaigns reach Year 3,000 with zero hunger events in these fixtures, 27–70 people, two companion groups each and 0–12 player-involved attacks. Their animal movement records range from 3,213 to 4,931. These outcomes demonstrate working autonomous histories, not guaranteed survival or calibrated historical balance.

The desktop harness passes **113 assertions against the final encounters-06 binaries**. It covers exact selected IDs, combined adjacent encounters, hostile occupied places, stale/dead/hidden selections, foreign companions, modal input blocking, actual WinForms autoplay timer takeover, V1–V4 replay and upgrades across all 16 pace/culture combinations, atomic invalid-load rejection, and locked-save failure/retry behavior. Fixtures are isolated from player saves. The final native smoke run also passes map picking, exact-pixel privacy, save/replay and five-page rendering. Actual minimum-window renders at 1050×700 outer / 1034×661 client fit the animal, lost-selection, dragon and foreign-companion views; secondary annotations remain small. Reproduce with `artifacts/encounters-review/desktop-review.ps1`; [desktop evidence and scope](../artifacts/encounters-review/DESKTOP_REVIEW.md). Prior chapters-05 event-controller counts below describe that earlier revision.

## Historical chapters and household revision

The chapters-05 build adds a compact status ribbon, larger central map, right-hand Place/Band/Animals inspector and persistent bottom orders. The five-page interface includes a People ledger with actual population history, recorded births and losses, gathering/hunting totals, household forecasts, domestic lineages and known-band links. Event cards, full reading sheets and a persistent archive explain material changes. Autoplay can flow through events or pause for major developments.

New stories offer 25 years, 100 years, or undated chapters. Relative calendars start at Year 0; each chapter is one aggregate resolution, with provision capacity representing support across its interval. Shared `BandEconomy` helpers drive both simulation and displayed dog assistance, care, cattle output and closing forecasts. Historical checks exercise actual assisted hunts/gathering, hungry and secure accounting, bounded supported domestic groups, and multi-polity autoplay spanning 6,000 relative years. [Rules and limits](HISTORY_TIME.md).

Completed checks for this revision:

- **437,953 core assertions** pass in the full build. Released V1/V2 regression fingerprints still pass; new historical-time stories record their pace in V3.
- The desktop smoke run passes exact-pixel hidden-information checks, map picking, save/replay, save replacement and rejected-load checks, and renders all five pages.
- **9,510 journal assertions** pass. Detached snapshots, rejected-command suppression, real births/losses, hunger, clamped care, cattle output, encounters, fission, known-contact privacy, all-pace replay, and cumulative reconciliation are covered. Receipt mismatch tests preserve actual net state without inventing causal totals. Reproduce with `artifacts/chapters-review/journal-review.ps1`.
- **644 new-story dialog assertions** pass across every culture and pace. These check constructor compatibility, explicit pace mapping, legacy-to-default selection, vocabulary preservation, other-founder palette behavior, keyboard order, explanation text fitting and control bounds. Actual 25-year, 100-year and undated dialogs were rendered and inspected.
- **Four focused People navigation/fog assertions** pass for animal pagination, cycling present bands, following known-band links and suppressing hidden-place detail controls. This isolated harness used notice placeholders; it does not validate the full event controller.
- Opening and played People ledgers, unknown places, four co-located bands, five domestic groups and long names were rendered. The 1050×700 review remains usable, with small secondary annotations. These are native render/targeted handler checks, not full OS input automation.

The complete desktop review passes **157 assertions against the final released chapters-05 binaries**, covering real timer dispatch, event flow/pause, immediate control from queued modals, input protection, reading positions, known-land privacy and exact V1/V2/V3 game/journal replay across all 16 culture/pace combinations. Played People and domestic-event renders and the longest combined-animal effects sheet were inspected. Native file-dialog ordering is source-reviewed; these are hidden-form timer/render/handler checks, not full OS input automation. One isolated fixture-replacement IOException did not recur in the next complete source or final binary run; its cause remains unknown. Results, hashes, qualifications and reproduction notes are in `artifacts/chapters-review/REVIEW.md`.

Reproduce: `& .\artifacts\chapters-review\desktop-review.ps1` (add `-FromSources` to compile current source instead).

The following sections retain the validation history of earlier named revisions.

## Earlier prototype fixes still covered

- Gardening initially counted old food-secure wandering turns. It now requires six consecutive provisioned turns at the current camp, and resets that evidence on hunger or departure.
- An encountered wild group initially stopped both migration and population updates indefinitely. Recent feeding now delays movement briefly; population updates continue and abandoned groups resume migration.
- Loading a valid negative world seed could make the New Story seed control fail. The control now supports the same signed integer range as saves and world generation.
- Writer and reader originally allowed different story lengths. Both now enforce 20,000 commands and a two-megabyte file limit.
- Save replacement encountered a Windows metadata-permission error. The replacement call now tolerates metadata-copy errors while preserving atomic data replacement; its regression smoke check passes on this workspace.

## Aesthetic revision checks

At the atlas revision, the unchanged simulation suite passed all 417,601 assertions. Its native visual checks separately verified:

- Known land defaults on; New Story and Load restore that default.
- Exact rendered pixels in Terrain, Speech, and Polities remain unchanged when all hidden terrain attributes, unknown wildlife, and a nearby undiscovered polity are changed. These tests explicitly invalidate drawing caches; unchanged pixels cannot be a stale-cache false pass.
- Atlas view reveals the changed hidden content, and returning to Known land reconstructs the same masked image. Drawing and view toggles preserve the simulation and private random streams.
- A daughter created by the actual split command shares the parent's language but has a different color/emblem. Reconstructing the same split reproduces the daughter's identity.
- Camera preview restores the exact full-quality image when navigation ends.
- Existing save/replay, replace-save and invalid-load checks pass in the separate revised build.
- All 129 compiled simulation method/constructor bodies match the original build byte-for-byte; the aesthetic revision changes the presentation assembly.

Actual PNGs were reviewed for the known starting landscape, atlas overview, terrain detail, knowledge, language, chronicle, and a clearly labeled four-polity art fixture. Additional stress renders covered 40-character names, large population/food values, long chronicle entries, and multiple bands sharing one cell. These are render/source checks rather than OS mouse automation.

One local 1600×960 sample at seed 73421 measured approximately 67 ms for a warmed full regional redraw, 32 ms for a camera preview, and 5 ms for a cached map redraw. The first frame includes additional setup work; an atlas overview took about 175 ms. These observations are not frame-rate guarantees. Detailed terrain is cached, and temporary reduced detail during camera motion avoids repeatedly rebuilding every decorative element. Fine detail returns when dragging stops or the zoom gesture settles.

## Library typography checks

The library revision compiles into `build/library-03`. The simulation suite passes all 417,601 assertions, and the final desktop smoke run passes fog/privacy, view-state invariance, picking, save/replay, save replacement, and invalid-load checks.

The actual font resolver selects EB Garamond, EB Garamond SemiBold, Constantia, Libre Baskerville, and Segoe UI on this machine. The renderer uses Garamond italic for marginal notes and chronicle excerpts. Windows-family fallbacks are included in the source; a separate machine without these installed fonts was not tested.

All four pages were rendered at 1600×960, the default 1440×864 client size, and the actual minimum 1034×661 client size. Isolated fixtures exercise long player/place/language names, nine-digit stocks, four living language profiles, a long domestic lineage name, and eight dense chronicle rows. They never touch player saves. The review caught clipped numeral tops and excessive shrinking of long chronicle excerpts; centered number alignment and a fixed-size excerpt with ellipsis resolve them. Small marginal notes remain small at minimum window size; this is visual inspection, not an accessibility certification.

The repeatable review harness and PNGs are in `artifacts/type-review`. The launcher selects the new executable. Save dialogs from either version still start in the original `build` directory.
## Autoplay and founding-culture revision

The `stories-04` build adds a timer-driven observer mode and three experimental historical founding templates. The final core run passes 432,078 assertions in approximately 14 seconds on this machine. Policy tests cover command legality/progress, remaining actions, state and RNG purity, hidden-information independence, food/camp/migration/taming/hunting/fission behavior, deterministic replay, and game-over.

Eight autoplay seeds reached chapter 181 with zero hunger events in the tested run. Parent populations ended at 74–82, with six daughter bands and one or two domestic lineages. The policy deliberately shares surplus and sometimes rests with actions unused; its smaller parent populations are not directly comparable to the older unsplit test policy. These outcomes demonstrate a viable heuristic, not guaranteed success or optimized play.

Historical checks cover distinct twelve-root vocabularies and letter inventories, branch/loan provenance, custom names, unchanged other founders, identical geography/resources, and equal survival mechanics. Eight hardcoded whole-state fingerprints match initial states and twelve-turn replays from the original atlas-02 DLL, including private RNG state. Three additional frozen fingerprints protect each released V2 vocabulary, inventory and default band name from silent replay changes.

The desktop review exercises real WinForms timer dispatch, queued-tick protection, start/stop/resume/disposal, immediate keyboard and action-button takeover, camera follow, older-chronicle reading position, and 126 decisions compared against ordinary commands. It checks complete replay state, continued RNG behavior, old V1 stories, every V2 template, malformed loads, and the 20,000-command limit. The controller has 320 integration assertions. Dialog/template verification has 112 assertions and actual offscreen renders of all four culture choices. Modal pause/cancellation ordering is source-reviewed; it does not rely on opening file dialogs over a player's game.

Actual renders cover autoplay, each historical starting world and language page, and the new-story selector. The final rendering uses dark owner-drawn choice text and shortened culture headers. Reproduce the desktop review with `./artifacts/autoplay-review/review.ps1`; its logs, isolated fixtures, screenshots and detailed review are stored beside the script. These are native Windows checks, not Unity or full OS input-automation claims.
## Remaining verification limits

- No Unity import, C# compilation against Unity assemblies, HDRP render, standalone Unity player build or Unity profiler capture occurred. The Unity integration is source reviewed and documented, with assembly-definition JSON checked. It remains a starter.
- The .NET Standard 2.1 SDK project was not built, since the SDK is unavailable. The exact production Unity editor/HDRP package combination is deliberately not claimed as pinned or tested.
- No Blender assets, Shader Graph terrain, HLSL production shaders, procedural rivers, tactical combat, network multiplayer or later-age systems have been built.
- Native event handling has been source reviewed and map picking checked. This is not an end-to-end OS input automation report or a complete accessibility/high-DPI certification.
- V1/V2/V3 stories retain Classic rules; new mobile stories and explicit upgrades use V4. Cross-platform floating-point identity, migrations for future rule changes, actual process-interruption recovery and disk-full tests remain open.
- Frame-rate targets in the architecture document are targets. There are no claimed Unity GPU performance measurements.

## Rendered artifacts

The PNGs in `artifacts/` come from the executable's real drawing code and current simulation state. They are not generated concept images standing in for a running application. The language preview shows actual generator output, clearly labeled as possible descendants rather than already existing peoples.

The broader political, cultural, language-contact and advancement systems in the design documents are proposed work. Their acceptance gates should govern the next playable milestone.

## first-light-36 — September 13, 2026

The simulation library and desktop executable compiled successfully with `build.ps1` (no switches). A final spacing adjustment to the First Adviser card was included in the delivered build. The stable launcher now selects `build/first-light-36`.

No automated tests, screenshot renders, UI automation, save/replay roundtrips or gameplay runs were performed for this iteration, respecting the user's pause on verification. Guided opening, regional influence orders, the new portrait and map aging are implemented; runtime and balance validation remain pending.

## sage-37 — September 13, 2026

The simulation library and desktop executable compiled successfully with `build.ps1` (no switches). The release is `build/sage-37`, with embedded opening narration and the optional local voice runtime copied into its `voice` directory when available.

This iteration adds the closer guided starting zoom, map-integrated destination previews, restored animal counters and peaceful wildlife movement, situation-based First Adviser reports, and narration with a persistent mute control. The V16 wildlife upgrade is implemented as an explicit replay command.

No automated tests, save/replay roundtrips, screenshot renders, UI automation, gameplay runs or aloud-audio checks were run for this release. The compile result does not establish runtime layout, replay correctness, balance or subjective voice quality. Those checks remain paused at the user's request.
