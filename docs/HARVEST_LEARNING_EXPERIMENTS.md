# Harvest learning: a bounded campaign comparison

The first live comparisons support keeping harvest learning **optional and contextual**. Teaching provides a small, portable saving on future sowings. Improving a local store buys space, which has value only when that space is needed. Sharing requires an actual peaceful neighbor; these campaigns did not manufacture one to complete a comparison table.

The experiment follows the proposal in [Agriculture next iteration](AGRICULTURE_NEXT_ITERATION.md). It does not justify increasing harvest yields or making another paid order compulsory.

## Actual checkpoints and follow-up

Two previously recorded mixed-plot paths were replayed as new learning-50 stories with the new rules explicitly enabled at founding. Seed 73421 had remained resident; seed 713 had taken its recorded five-turn trip and returned. No resources, positions, contacts or relationships were overridden. Each checkpoint was saved at the first observed-harvest opportunity after any mandatory decision was answered.

Each enabled branch then used the same resident Steward supply/event policy for sixteen ordinary commands. Only an already pending outcome could require cleanup. Deferring left the optional report unopened, adding **zero orders**. Investing added **open + choose**, with no recurring teaching or construction order.

| Context | Branch | Endpoint | Paid gathers | Initial cost | Later sowings / seed food | Final carried food |
|---|---|---|---:|---|---:|---:|
| Resident, turn 16 | Defer | Turn 26 | 1 | None | 2 / 67 | 384.117 |
| Resident, turn 16 | Teach | Turn 26 | 1 | 1 influence, 14 local food | 1 / 26 | 414.816 |
| Resident, turn 16 | Store | Turn 26 | 1 | 1 influence, 9 local + 3 carried wood | 2 / 67 | 385.739 |
| Returned, turn 20 | Defer | Turn 28 | 0 | None | 2 / 89 | 380.723 |
| Returned, turn 20 | Teach | Turn 28 | 0 | 1 influence, 19 local food | 2 / 72 | 379.651 |
| Returned, turn 20 | Store | Turn 27 | 1 | 1 influence, 12 carried wood | 2 / 89 | 690.486 |

All six continuations survived, incurred no hunger or local crop losses, passed local-food accounting checks, and reloaded to the same measured state and command record. Their ending populations were 70 in the resident context and 69 in the returned context. All local food had been collected at the endpoints. Exact option text, payment receipts, command logs, saves and CSV metrics are in [the audit artifacts](../artifacts/harvest-legacy-audit/summary.md).

## What can be attributed to each choice

**Teaching nearly repaid its meal in the returned context.** Two later sowings used 72 seed food instead of 89, saving 17 against a 19-food teaching meal. Neither branch needed a paid gather, and their final food differed by about one unit after normal meal/spoilage accounting. One additional appropriate sowing could repay the remaining food cost; influence is still an investment, not a guaranteed refund. The lesson also grants a collection-window extension and applies only to the remembered habitat.

The resident teaching branch's apparent 41-food seed reduction is **not** a pure 20% efficiency gain. Its longer collection window delayed a governor collection until the final command, leaving one fewer new crop planted at the measurement boundary. Its higher ending food partly represents a later investment still to be made. It should not be treated as 30 extra food created by teaching.

**The store provided no observed capacity benefit in this short interval.** Resident capacity increased from 412 to 520; returned capacity from 436 to 586. None of the baseline harvests overflowed. The returned context's next harvest was 429 food, which already fit its original 436 capacity. No stored food was created and no old food was rejuvenated.

The returned store branch's much higher final food is not a storage reward: spending twelve wood helped bring the household below its fuel target after a later ten-wood diplomatic payment. The governor then bought an extra gathering expedition. That added wild food, consumed another influence, and used commands that the other branches spent advancing the turn. Its endpoint is therefore one turn earlier. This is a real opportunity cost of construction.

These observations favor leaving storage available for a player anticipating a larger or overlapping harvest, longer absence, or future population growth. They do not support improving its yield or decay rate merely because two early stores did not fill. Showing current local food and capacity helps the player judge that investment. A short continuation cannot establish its lifetime return.

## Sharing was unavailable through normal play

- At the resident turn-16 checkpoint, the only known partner was the goblin band, whose population was zero.
- At the returned turn-20 checkpoint, the known goblins were alive but outside meeting distance and still at war. Dwarf contact occurred later, on turn 27.

The quote therefore named no recipient and promised no gift price. No sharing branch was executed. The player could leave the discussion unresolved while seeking a suitable contact. Controlled core/UI sharing fixtures are separate verification of conservation, diplomacy, and rendering; they are not evidence that a peaceful adjacent recipient naturally existed in either campaign.

The final [focused UI harness](../tools/test-guided-harvest-legacy-ui.ps1) passed 104 checks with eight reviewed images, including one explicitly controlled sharing case: it placed a real dwarf band beside the player, supplied resolved peaceful contact and empty recipient storage, and set the relevant skill to zero. The actual third card named that partner, quoted 45 food, +12 relations, one favor and a 0→1 plant lesson. Clicking transferred exactly 45 food from local/carried sources and spent one influence. [That sharing image](../artifacts/guided-harvest-legacy-ui/08-nearby-sharing.png) verifies the contact/recipient UI boundary, not a naturally occurring meeting. The final copy/layout check remains separate from these campaign results.

## Availability issue found during the experiment

The initial implementation reused a three-turn agriculture decision cooldown refreshed by minor hunt, surplus and household choices. It delayed the resident opportunity from the observed harvest on turn 16 to turn 25; the returned path never obtained an eligible nonblocking opening through turn 41 despite observing its crop on turn 20.

The initial records are preserved in [the pre-fix finding](../artifacts/harvest-legacy-audit-initial/FINDING.md). Root and the core agent removed that cooldown from this explicitly opened, optional discussion. The corrected opportunities became available at turns 16 and 20, while opening still refused to overlap a mandatory decision. Only the two short branch comparisons were repeated.

## Older story compatibility

The new-foundation comparisons above do not prove compatibility with an unchanged old story. A separate narrow check loaded the same actual final V22 save in **two separate processes**, one beside the published harvest-49 binaries and one beside learning-50. It inserted no command and changed no header.

Both restored turn 41, population 91 and an inactive new harvest-learning flag. Round-trip numeric snapshots matched exactly for turn/influence, every band's position/population/food/wood/salt, all crop-site timing/population/harvest/growth/resource/capacity/cost fields, and the complete recorded command list. The new build did not silently opt the old story into learning. [The compatibility record](../artifacts/harvest-legacy-audit/legacy-compatibility.txt) and both raw snapshots are retained.

Run [audit-harvest-legacy.ps1](../tools/audit-harvest-legacy.ps1) to reproduce the short comparison and narrow compatibility pair; `-LegacyOnly` runs just the pair. Its [harness](../tests/desktop/HarvestLegacyCampaignAudit.cs) invokes ordinary desktop command handlers, keeps voice/windows offscreen, and uses read-only observations for measurement. Later copy or future-cost display refinements do not constitute new campaign evidence. Two contexts and one short horizon are evidence about immediate utility and workload, not a universal balance verdict.
