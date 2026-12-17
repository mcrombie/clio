# Counsel interface — counsel-39

This iteration makes the guided opening easier to read through portraits, map pointers, and visible consequences. It retains the single main band, Gather and Move, and direct one-click event choices. The first-ten-turn arc remains described in [First ten turns](FIRST_TEN_TURNS.md).

## Expressions that follow the message

Five advisers now have nine illustrated expressions each: Welcoming, Serious, Concerned, Alarmed, Pleased, Curious, Skeptical, Resolute, and Grieving. Turn 1 uses the First Adviser's warm welcome; turn 2 uses his more serious teaching expression. Subsequent portraits respond to the report or decision: shortages and losses do not use a celebratory face, and an opportunity can invite curiosity. The later advisers retain their individual faces, ages, clothing and graphite/sepia drawing style.

Each portrait sheet is a 3 × 3 atlas with the same expression order. Runtime selection crops one cell from an embedded, cached image; it does not generate art during play. Five atlases provide 45 portraits without introducing new adviser characters.

All artwork was made with the built-in image generation tool using the previous portraits as identity references, then saved into the project. Original references remain intact. Exact prompts, generated source locations and inspection notes: [First Adviser](../src/Clio.Desktop/Assets/Advisers/Expressions/PROMPT-first-adviser.md), [Stores Keeper / Pathfinder](../src/Clio.Desktop/Assets/Advisers/Expressions/PROMPTS-sula-yara.md), [military / diplomatic portraits](../src/Clio.Desktop/Assets/Advisers/Expressions/PROMPTS-tavo-lian.md).

## Reports point to the land

An opportunity report identifies its reported place on the map. Its pointer connects the adviser report with the place being discussed, so the player can locate the suggestion before travelling. Inspecting the location spends no influence and does not issue an order. Existing destination previews still distinguish known paths from uncharted travel; the final destination click performs the move.

Opportunity markers represent dated reports, not a guarantee that a herd remains there. Faraway unknown geography remains concealed.

## Culture has visible direction

Every guided decision shows three compact axes:

| Left endpoint | Right endpoint | Existing mechanical connection |
| --- | --- | --- |
| Authority | Consent | Consent can strengthen trust earned through cooperation. |
| Continuity | Exploration | Repeated routines affect gathering efficiency; travel and learning shape the exploratory direction. |
| Reserves | Sharing | Sharing can strengthen cooperation, relations and remembered help. |

The filled dot is the current position. Hovering an available card adds an outlined projected position. Each card states its exact signed cultural change, including saturation at the −100/+100 limits. Decisions that do not alter these axes explicitly say **No cultural shift**. Choosing an adviser currently selects a perspective, not an automatic change to the people's values.

The preview is an immutable snapshot. It shares the same effect mapping as the actual choice and does not consume randomness, resources, influence or a turn. No confirmation step was added. Current axes also appear in **People & land → People**; their tooltip explains the wider mechanics.

## Population and knowledge limit stores

Guided households now have separate limits for the three resources. This is carrying and storage capacity, not a limit on what the land can produce.

| Knowledge | Food per person | Salt per person | Wood per person |
| --- | ---: | ---: | ---: |
| Base | 8 | 1 | 1.2 |
| Food keeping adds | 4 | 0.25 | 0.3 |
| Remembered paths adds | 2 | 0.25 | 0.3 |
| Both learned | 14 | 1.5 | 1.8 |

The knowledge additions are cumulative and apply to the original per-person baseline. Fifty people therefore begin with room for 400 food, 50 salt and 60 wood. The existing **Food keeping** (`stores`) and **Remembered paths** (`routes`) knowledge expands capacity; there is no individual crafting inventory. Daughter bands inherit these practices and retain them if they become independent.

Gathering and other receipts keep only what fits. Excess found resources are left behind and reported. Food gifts transfer only what the receiving household can hold, retaining unaccepted food with the donor; a zero-size gift cannot earn goodwill. Preserved food is part of total food and shares the same food limit. Changes in population can reduce capacity; turn close reconciles excess after consumption and population changes, discarding fresh food first.

Loading an older story does not immediately delete its stock. A recorded storage upgrade governs future receipts; existing over-capacity stores are reconciled at the next turn close. Older full-mode stories keep their own rules.

## A meeting requires bands to come close

New guided contact rules require the same hex or adjacent hexes for meeting and exchange. Merely occupying a large neighboring region no longer means the peoples have met. The neighboring band's counter is distinct from the player's, and it approaches reported grounds through real movement. Within a reached region it walks one neighboring land hex along a route rather than teleporting beside the player.

The opening still draws the other founding band toward the early bounty. Actual first contact depends on where both groups travel; turns 6–9 are an opportunity window, not a guaranteed scripted encounter. Existing relationship history is retained when the recorded close-contact upgrade is applied to an older guided save.

## Short voice, full written explanation

Automatic voice now speaks short headlines for key events, introductions and meaningful warnings. Routine resource receipts and full explanations remain on paper. Headline requests are capped at 120 characters before reaching the asynchronous speech worker. **Voice on / Voice muted** and **V** remain available; muting stops speech and the preference is remembered. This keeps the wise adviser present without reading every paragraph aloud.

Voice synthesis runs at reduced background priority. Starting the voice process, audio-driver calls and cancellation do not hold the UI state lock. New turns or mute invalidate old requests immediately, preventing a backlog of obsolete reports. Gameplay never waits for a spoken report to finish.

## Delivery and verification

The release target is `build/counsel-39`; the stable desktop launcher follows the latest successfully built version. New saves use `CLIO-STORY-18`. Older guided stories replay first, then record `enable-guided-storage` and `enable-guided-contact` for future play where needed. The ideology presentation alone introduces no new gameplay values or save commands.

Current checks and limitations are recorded in [Validation](VALIDATION.md). Art was visually inspected as atlases. Live narration quality and long-run balance require separate observation; a compilation or preview test does not establish those outcomes.
