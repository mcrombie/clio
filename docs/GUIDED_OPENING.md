# The First Adviser: experimental guided opening

New desktop stories start with a small, guided set of decisions. This is an experimental rules mode with a regional scale and a shared influence budget. The older Manual, Semiautomatic and Automatic rules remain the rules of existing stories; loading one does not convert it into this experiment.

## Opening the game

Turn 1 is an evening introduction from the **First Adviser**, an old sage with practical advice. The only way to advance is **End turn**. Administrative decisions begin the following morning; the opening gives the player time to read before any orders are required. This first night does not consume supplies or change the population.

On turn 2, the adviser explains **influence**: the chief gains **1 influence per turn** beginning that morning. Unused influence carries forward. The experiment presents two uses for it:

- **Gather** spends 1 influence to collect food, salt and wood together. The yields reflect the abundance of the current region; salt requires an actual coastal or spring source in that region. The player does not have to order separate salt or wood gathering.
- **Move** spends 1 influence to take the whole tribe to the nearest land entrance of a neighboring region, revealing the area around it. Its resources and position provide a new setting for the next decisions. Moving does not impose an additional travel-food charge in this experiment.

From turn 2 onward, ending a turn advances population growth, food and salt consumption, wood fuel use and land recovery. The First Adviser explains the current situation as these controls become relevant. This opening has one founding band and leaves autonomous combat, band splitting, camping, separate resource orders and the larger collection of band commands outside the experiment.

## Controls appear gradually

Turn 1 offers only End turn. Turn 2 introduces Gather and Move through the First Adviser's morning lesson. The Supplies panel, First Adviser button and compact menu become available from turn 3, so the initial decisions arrive before the extra interface.

| Control | Available from | Action |
|---|---|---|
| Space | Turn 1 | End the turn |
| F | Turn 2 | Gather food, wood and available salt for 1 influence |
| M | Turn 2 | Open neighboring regions; click a destination to move for 1 influence |
| Ctrl+S / Ctrl+O | Turn 2 | Save / load a story |
| C | Turn 3 | Open or close the First Adviser's counsel |
| Supplies and menu buttons | Turn 3 | Inspect resources or access save, load and other map options |

New Story checks **Guided beginning** by default and uses one founding band. Uncheck it to start with the older Manual rules, whose Mode selector also offers Semiautomatic and Automatic. Loading an older save likewise keeps those earlier rules.

## Saved stories

The `CLIO-STORY-16` header records the founding `GameSettings.GuidedOpening` flag as `guided=GuidedOpening` or `guided=LegacyOpening`. The field is optional when reading version 16; its absence means the older rules. Version 15 named headers and versions 1–14 positional headers always restore their original mode. Saving an older story writes the new header with `LegacyOpening`; it does not change the story's rules.

Influence and gathered resources are simulation state reconstructed by replay. The saved command record uses `end`, `guided-gather` and `guided-move:<cellId>`, with the same seeded world and founding settings. The move's cell ID identifies its destination in that world. No new presentation metadata is required for the opening; the adviser presentation can be restored from the mode and current turn.

The separate Semiautomatic decision-record schema is unchanged. Loading never upgrades an existing story into guided mode, and it does not start an autoplay timer.

## Development scope

This opening deliberately concentrates on learning the chief's smallest useful decisions. It is an experimental branch of the early game, rather than a claim that the larger economy, household organization or combat systems have been replaced everywhere. Historical flavor and additional advisers can follow once the influence loop is understandable.

Tests, screenshot renders and automated playthroughs remain paused at the user's request. Build status is recorded in the release notes; this document does not claim runtime verification.
