# Harvest learning: prior proposal and implementation notes

**Status: implemented in learning-50, 14 September 2026.** This document retains the design proposal that followed `harvest-49`; it is no longer a list of unimplemented features. The three optional choices, exact transfers, portable habitat lessons, local store upgrade and V23 opt-in now work. The proposed three-turn cooldown was deliberately removed after minor decisions prevented the optional discussion from becoming available. Explicit opening and the one-resolution limit provide the intended restraint. Read [the current guide](AGRICULTURE.md#what-a-harvest-leaves-behind-learning-50) and [actual comparison, validation and limits](HARVEST_LEARNING_EXPERIMENTS.md). This remains one small follow-up experiment, not a mandatory farming tier or an agriculture technology tree.

The requested Big History and *Guns, Germs, and Steel* influences are summarized with sources in [Agriculture research](AGRICULTURE_RESEARCH.md#requested-influences-big-history-and-guns-germs-and-steel). Here they become a practical contrast: knowledge can travel with people; a store stays in a place; cooperation can connect people whose useful knowledge differs. Local suitability still matters. No ancestry owns a skill, and adopting crops does not automatically improve government, intelligence, health, or every habitat.

## One event: “What should this harvest leave behind?”

Suggested opening:

> The food will be eaten. The useful question is what remains afterward. Some households want to teach the work so it can travel with us. Others would strengthen this returning place. A shared meal could also give another people a reason to remember us.

The implemented compact report becomes available after the first **observed** successful harvest, no earlier than turn 16. **The proposed three-turn decision cooldown does not apply:** ordinary minor choices repeatedly refreshed it in actual play. The player explicitly opens the discussion after any mandatory decision is settled. Opening shows three choices with costs and ideological previews; Consider later or Esc postpones without payment or penalty. A player who continues gathering without establishing a site never receives a compulsory farming decision.

The report is announced once. It remains accessible from cultivation/reports until resolved; a later harvest does not generate another copy. The existing first-harvest report can carry this entry point rather than adding another report beside it.

Anchor the opportunity to the first surviving site whose harvest was actually observed. A crop ripening while the band is away is insufficient: the current `LearnGuidedAgricultureHarvest` already distinguishes observing a harvest from its mere completion. If that site is later abandoned, its remembered habitat can still support teaching, and carried food can still be shared; constructing a store there becomes unavailable.

### Three strategies

`U` is the household's food upkeep quoted when the player opens the event. These are starting balance figures, not historical measurements. Fix the displayed quote for that open decision, then revalidate availability on selection; never silently charge a new amount or choose a different recipient.

| Choice | Proposed cost | Concrete effect | What the player gives up |
|---|---|---|---|
| **Teach the returning households** | 1 influence and `ceil(0.25 × U)` food for teaching meals | Remember one **habitat-specific growing lesson**. Future sowing in that same habitat uses 20% less seed food, and future harvests there gain one extra turn before stored food starts deteriorating. | Immediate supplies and influence; it creates no crop, carrying capacity, or universal improvement in unfamiliar habitats. |
| **Strengthen this returning place** | 1 influence and 12 wood | Add `2 × U` food capacity to the **anchored site's** existing local store, once. | Wood and influence are fixed in this place; neither food nor the extra capacity travels with the band. The upgrade creates no stored food and does not renew the age of old food. |
| **Share a harvest and exchange experience** | 1 influence and a quoted food gift, normally `ceil(0.75 × U)` | Transfer real food to one living, known, adjacent peaceful band; +12 relations and one existing reciprocity credit. If the two peoples have unequal plant-foraging knowledge in the harvest habitat, the less experienced people gains one existing habitat-skill point, capped at six. | A present reserve becomes a conditional relationship. Future help depends on that people's survival, peace, proximity and real surplus; it is not a guaranteed delivery. |

For teaching, use a bounded set of taught habitat IDs rather than incrementing the global harvest counter. The current `agricultureHarvestKnowledge` both counts remembered harvests and grants an existing, capped production benefit. Paying for a lesson should not fabricate a successful harvest or double that unrelated bonus. The lesson applies to future sowings only: it does not refund seed already spent, extend an already aging stock's expiry, or improve another habitat's suitability.

A taught habitat should remain in the people's memory after travel, an abandoned site, or main-band succession. The current NPC economy does not plant plots, so do not claim that every neighboring band immediately adopts farming. In this experiment, actual inter-people diffusion uses the existing habitat-foraging skill system. Crop practice diffusion to independently farming neighbors can be a later, separately tested step.

For storage, do not reuse the existing “Food keeping” carrying-knowledge bit. That bit is commonly known already and expands portable food, salt and wood limits; it is a different effect from building at one site. A site-local upgrade remains meaningful even if the household already knows Food keeping. It should be marked explicitly on the site and cannot stack through reopening, replaying, or changing its practice. Abandoning/replacing the site leaves that investment behind.

For sharing, the tooltip must name the actual partner, exact transferable food, real relations change, reciprocity credit, and any real skill change. If both peoples already have the same skill, say “No new plant lesson to exchange”; the gift and relationship can still be useful. Do not invent a lesson or charge for a skill that is already at its cap. A peaceful goblin partner is eligible on the same practical terms as elves or dwarves; hostile ancestry alone is not a condition.

Suggested cultural shifts, to test rather than assume balanced: teaching `Consent +3 / Exploration +5`; storage `Exploration −6 / Sharing −4`; sharing `Consent +3 / Sharing +8`. These are individual decisions, not irreversible ideological locks.

## Availability and physical accounting

- Opening the decision requires one influence and at least one genuinely enabled choice. Otherwise the compact report remains a plan to revisit; it must not create an unanswerable pending decision that prevents earning influence.
- Teaching is disabled without payment or if that exact habitat lesson is already known. The explanation names the existing lesson. If other choices are unavailable too, the report remains postponable rather than forcing a redundant purchase.
- Building requires the band to be in the anchored site's region, the site to still exist, and the one-off upgrade to be absent. Available wood comes from that local store and then portable wood above a two-turn fuel reserve, following the current recurring-sow accounting convention. Distant stores never pay for construction.
- Sharing requires a known band with resolved first contact, positive population, an existing relation with `AtWar == false`, and actual same/neighboring-hex distance. A real active truce may qualify. Never use “same region” as a substitute for meeting distance.
- Choose one eligible recipient deterministically when opening the event: shortest current hex meeting distance, then stable band ID. The offer contains that ID; resolution must not substitute another people. Show no unavailable third-party name or position in the report before contact.
- Quote the gift as the lesser of the normal amount, accessible food above the household's two-turn reserve, and the recipient's actual carrying room. Require at least `max(10, ceil(0.25 × U))` food to prevent a token one-food gift earning the full relationship reward. If the recipient has no room, explain that and disable sharing.
- Accessible food means the household's own stock plus the anchored local stock **only while the player is in its region**. Local food can pay directly; do not require a manual Collect click just to make the choice work. A remote site cannot fund a gift or teaching meal.
- Revalidate the same recipient, quoted amount, local access, resource balances and costs on selection. If the partner moved, died, became hostile, or filled its stores, no payment, credit, knowledge, or completion flag changes. Refresh the options and leave the decision postponable.
- Commit successful effects once, then set the event consumed. Record where resources came from, where the gift went, which lesson changed, and what stayed local. The event does not forgive a separate promise, pay an existing supply commitment, extend a truce, create an alliance, or satisfy a second reward system.

## Actual APIs and integration seams

The following is based on the current code, not assumed future facilities:

| Existing code | Reuse | Important limit |
|---|---|---|
| [GuidedAgriculture.cs](../src/Clio.Simulation/GuidedAgriculture.cs), `AgricultureSiteState`, `LearnGuidedAgricultureHarvest`, `AgricultureRemember` | Observed-harvest gate, anchored site, local food/wood, reporting | `Harvests` includes distant ripening; `LearnedHarvests` is the observed count. Existing `Capacity` is local. Global harvest knowledge is not a teaching-point balance. |
| [GuidedLandscape.cs](../src/Clio.Simulation/GuidedLandscape.cs), `guidedRegionIndex[region].Habitat`, `guidedHabitatExperience`, `guidedBandSkills` | Stable habitat key and existing 0–6 foraging skills for a real exchange | Main-band skills live in `guidedHabitatExperience`; NPC skills are in `guidedBandSkills`. `LearnGuidedBandSkills` is an autonomous-foraging hook, not a general teaching API. Add a small capped, explicit lesson helper rather than invoking a fake forage action. |
| [GuidedStorage.cs](../src/Clio.Simulation/GuidedStorage.cs), `GuidedStorageForecast`, `StoreGuidedResources`, `TransferGuidedFood` | Pure recipient-room forecast and actual resource transfers | `TransferGuidedFood` only debits a band's carried food; it cannot debit a site's local stock. Its caller must check life, peace and proximity. Local-plus-carried gifts need one small atomic transfer helper that applies these guards and subtracts exactly what the recipient keeps. |
| [GuidedContact.cs](../src/Clio.Simulation/GuidedContact.cs), `GuidedBandsWithinMeetingDistance` | Living same/adjacent-hex requirement | Regional presence alone is deliberately insufficient. |
| [FantasyRelations.cs](../src/Clio.Simulation/FantasyRelations.cs), `FantasyRelationship`, `ChangeFantasyRelation`, `RefreshFantasyLegacy` | Real pair status, one relationship memory, legacy synchronization | Use the all-pairs relation as authoritative. Do not increment selected-partner fields independently and then accidentally import a second delta. |
| [GuidedFantasy.cs](../src/Clio.Simulation/GuidedFantasy.cs), `GuidedFantasyState.Reciprocity` and returned-aid branch | One finite remembered favor, existing needs/surplus/proximity checks | **Implemented guard:** harvest-learning stories also require peace before returned aid, so a later war at a still-positive score cannot send aid to an enemy. Older opt-out stories retain their recorded behavior. |
| [FantasyCommitments.cs](../src/Clio.Simulation/FantasyCommitments.cs), supply completion | Proven pattern for updating the correct partner's reciprocity and selected-partner mirror | The event's gift is separate from a promise delivery. Never call promise completion to obtain its storage/relations rewards. |
| [GuidedSociety.cs](../src/Clio.Simulation/GuidedSociety.cs), `PendingGuidedDecision`, `ResolveGuidedDecision` | Existing three-card choices, costs and dispatch | Gate a new pending branch on an explicit optional opening, and clear the open state when postponed. The announcement itself should not block movement or the next turn. |
| [GuidedIdeology.cs](../src/Clio.Simulation/GuidedIdeology.cs), `PreviewGuidedIdeology` | The same preview and actual effect for each choice | Clamp using the existing axis rules; do not apply the preview as well as the resolution effect. |

Minimum new persistent state: one availability/consumption record, anchored site and habitat IDs, one optional open-decision quote with its recipient ID and prices, a bounded set of taught habitat IDs, and a local-store-upgrade marker. Reads must not create those records. Record the open, postpone and choose commands so an open quote and later continuation replay exactly. Use a new explicit rules opt-in for new stories; do not silently change `harvest-49` V22 replays.

No new permanent HUD meter or crafting panel is needed. The cultivation panel can show “Growing lesson: woodland” and “Improved local store” as text beneath the existing site summary. Hover details explain which places benefit. The map continues to show one cultivation marker per site.

## Minimum focused tests for deciding whether to keep it

1. **Observed, finite trigger:** distant ripening does not announce the event; observing a successful harvest does. Optional opening/postponement and the one-resolution cap prevent repeated prompts; the discarded cooldown must not return through minor choices. With zero influence or no enabled choice, the player can still end turns.
2. **Pure and stable previews:** repeated reads consume no resources or RNG and create no state. Quotes retain their displayed prices and recipient identity while open. Save/load preserves an open quote and later identical commands.
3. **Portable, geographically limited teaching:** same-habitat future seed costs and return window change once; different habitats, existing crops and already aging food do not. Travel and abandonment retain the lesson. An already-known lesson charges nothing and does not fabricate harvest progress.
4. **Already-known storage knowledge:** an existing Food keeping bit does not make the new local upgrade falsely redundant or multiply portable capacity. The local upgrade creates zero food, changes only the anchored site, applies once and is lost with that site's abandonment.
5. **Exact gift conservation:** test carried-only and accessible local-plus-carried funding, partial recipient room, and preservation of the two-turn household reserve. The recipient gets exactly what the sources lose; one successful gift grants one credit and one relationship change. A below-minimum or zero-room gift grants nothing.
6. **Remote, dead and hostile recipients:** same-region/farther-than-one-hex, hidden, moved, dead, newly hostile and full recipients all fail without side effects. An active peaceful truce qualifies; a later war prevents returned aid even if relations remain numerically positive.
7. **Real diffusion:** a higher-skilled partner teaches one point to the lower-skilled people in the named habitat. Equal knowledge or skill six produces no invented learning. Unrelated habitats and other bands are unchanged; no NPC is falsely given a cultivated site.
8. **Independent obligations:** sharing does not complete a dwarf supply or goblin tribute promise, remove woodland-rest restrictions, duplicate an existing gift's reward, or turn a temporary truce into peace unless a separate explicit rule says so.
9. **Small actual-play comparison:** reuse one resident and one returning mixed-plot command path. Compare the three branches on useful orders, wasted harvest, available travel, food/fuel after costs, relationships and additional clicks. Include a successful mobile route that never takes the event. Do not tune from theoretical food yield alone.

Keep the event only if these alternatives create a readable choice between carrying knowledge, investing in a place, and investing in a relationship. If one choice is routinely disabled or plainly dominant, revise its trigger or cost rather than adding another layer of inventory or another compulsory event.
