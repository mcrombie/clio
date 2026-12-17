# Agricultural Revolution experiments

The experiments support optional cultivation alongside viable mobile gathering. The strongest combination is a shared regional plot system: a low-cost tending entry, mixed plots for regular returns, and larger fields for households willing to remain nearby. Harvests wait in bounded local stores, standing practices replant from actual supplies, and present households draw a small meal/fuel buffer automatically. Crop stalks and prunings use the existing wood stock. None of this teleports food to a travelling band or requires weakening ordinary foraging.

## Why this combination

The initial **synthetic** 48-turn, fixed-population comparison calibrated food and wood gathering against the existing simulation. Requiring a fresh manual cultivation order every cycle made food plentiful while the household still spent influence gathering fuel. In fertile stationary cases, baseline gathering used 18 supply orders versus 28/25/32 for tending/mixed/fields. Simply increasing crop yield did not address that cost.

Standing resowing and bounded, locally collected crop fuel were more promising. Across 12 synthetic habitat/scenario combinations, baseline gathering averaged 27.7 paid supply orders; tending/mixed/fields averaged 23.9/22.9/23.8. Fields' larger harvests often saturated carrying capacity and suffered more while travelling. Those figures are model results, not live game performance. The model omitted population growth, salt, battles and diplomacy; its role was to reject costly interaction patterns and choose a framework worth integrating.

The resulting practices retain different commitments:

| Practice | Initial food / wood | Cycle length | Attendance for full yield | Main tradeoff |
|---|---|---:|---:|---|
| Tending | 0.20 upkeep / 4 wood | 4 turns | 0 turns | Small return crop, little gathering disruption |
| Mixed plots | 0.55 upkeep / 9 wood | 4 turns | 1 turn | More food with a light return schedule |
| Fields | 1 upkeep / 18 wood | 5 turns | 3 turns | Large local crop, more labor and fuel committed |

All initially cost one influence. Replanting spends seed and wood without a repeated influence order. Weather, attendance, local capacity, gathering labor and the household's actual supplies still constrain output. Local food above 35% capacity delays another crop, which prevents mindless accumulation while a previous harvest waits.

## Recorded campaigns

The first integrated comparison ran **16 real 40-turn campaigns**: seeds 73421 and 713; defer, tending, mixed and fields; resident intent or a controlled five-turn trip to a publicly available neighboring region. The scenario chose only the initial practice and travel schedule. Other events/resources used the same Steward governor. No hidden state, resources or relationships were forced, and no promises were automatically accepted. Each final `.clio` story reloaded to the same measured state and command record.

All 16 reached turn 41 without hunger, salt or exposure losses, disabled/no-effect commands, or unresolved final decisions/battles. Population was 91 for seed 73421, 88 for seed 713 resident and 87 for seed 713 return. Every run fought one actual battle. Paid gathers were:

| Seed / schedule | Defer | Tending | Mixed | Fields |
|---|---:|---:|---:|---:|
| 73421 resident | 11 | 10 | 9 | 9 |
| 73421 return | 11 | 9 | 9 | 9 |
| 713 resident | 13 | 11 | 11 | 11 |
| 713 return | 17 | 13 | 12 | 13 |

Survival alone would have concealed the useful differences. On seed 713's return trip, mixed/fields overflowed local stores by 109/198 food, and fields also left 81 ordinary gathered food at the carrying limit. On seed 73421, resident fields yielded 1,552 food but initially spoiled 227. The greater gross yield did not automatically save more orders or create larger usable reserves.

## Fixes driven by play

The audit found three governor mismatches, corrected without increasing crop yield:

1. **Free collection lost to paid gathering.** Collection used a three-turn food target while the Steward gathered below 4.5. Matching these thresholds saved an additional gather per farming run and removed resident crop spoilage. The focused resident rerun used 11/9/8/8 gathers for defer/tending/mixed/fields and spent 14/13/12/12 influence including setup and moves. Free collection added four orders per practice, so the benefit is spare influence; interaction count is not universally smaller.
2. **Returning without collecting.** An unrestricted tending run returned repeatedly for the same near-expiring 116 food, then left it because carried reserves were already adequate. The governor now collects a near-expiring harvest when carrying room exists. The focused rerun collected it on arrival; later returns collected new harvests, with zero spoilage.
3. **Leaving before standing resow.** Mixed/fields sometimes collected and departed before their next end-turn could plant again. They now remain through that accounting step when a running plot has room to replant. The focused reruns sustained five crop cycles with no supply-gated idle snapshots.

The final unrestricted default-seed farming runs all ended at population 91, completed four harvests, spoiled no crop food and replayed correctly:

| Measure | Tending | Mixed | Fields |
|---|---:|---:|---:|
| Paid gathers | 8 | 9 | 8 |
| Influence spent including travel/setup | 21 | 21 | 15 |
| Movement orders | 12 | 11 | 6 |
| Settled turns spent away from plot | 19 | 6 | 2 |
| Harvest food kept | 772 | 1,103 | 1,552 |
| Final carried food | 504 | 652 | 396 |

Fields saved influence partly by travelling less, while tending remained useful across long absences. Fields ended with only 4.6 wood, so fuel remained a real cost. Mixed plots were an efficient resident option; no practice was a universal winner across workload, reserves and mobility. The evidence does not justify nerfing foraging or broadly raising harvest yields.

A final autonomous-return guard, requiring carrying room for at least one upkeep, was added after these final three campaign runs. Their evidence does not claim validation of that later full-pack boundary.

## Evidence and limits

- Synthetic scripts, calibration and limitations: [prototype recommendation](../artifacts/agriculture-prototypes/RECOMMENDATION.md).
- Live comparison and all artifact locations: [campaign findings](../artifacts/agriculture-campaign-audit/FINDINGS.md), [baseline CSV](../artifacts/agriculture-campaign-audit/baseline-summary.csv).
- Reproduction: [audit script](../tools/audit-agriculture-campaigns.ps1), [command harness](../tests/desktop/AgricultureCampaignAudit.cs).

The final policy checks were deliberately limited to affected scenarios rather than rerunning the entire grid. All live runs used real climate, population, diplomacy, battles, storage, meal accounting and harvests. Crop metrics read private counters solely for measurement and checked local-food mass accounting each settlement. Voice and windows remained offscreen; only presentation countdown waiting was skipped.

Two seeds cannot establish balance across every drought, ecology, population collapse or human strategy. The controlled resident/return runs isolate practice differences, while the unrestricted runs also reflect the governor's travel priorities. Read the reserve, spoilage and influence columns together. Observed slow turns were roughly one second, generally around early battle presentation; ordinary later accounting was usually a few milliseconds. These timings are observations from the audit machine, not a benchmark.
