# The first ten turns: foraging, authority and another voice

Design and implementation record for `foragers-38`, September 14, 2026. This describes the guided experiment, separate from the legacy modes. All numerical costs, probabilities and turn windows are prototype abstractions, not nutritional requirements or historical durations. [Guided opening](GUIDED_OPENING.md) is the player-facing rules reference.

## Intended experience

The player begins with one directly controlled band. The land gradually acquires memories and useful names. A temporary food opportunity motivates travel, while another people has an independent reason to visit the same region. Leadership becomes an obligation with a conditional benefit. A second adviser introduces disagreement without turning advice into an order.

| Point in the arc | Trigger and consequence |
| --- | --- |
| Turn 1 | First Adviser evening introduction; only End turn advances play. No first-night consumption. |
| Turn 2 | One influence. Gather and Move each cost one. Unused points carry forward. |
| Turn 3 | An accessible neighboring region has a reported opportunity expected on turns 6–9. Supplies and contextual details become available. |
| Turn 5 | Choose the initial basis of leadership, with a maintained condition for additional influence. |
| Turns 6–9 | The initial food pulse is active. The other band's seed-dependent journey aims to arrive during this window. Actual proximity triggers contact. |
| Turn 10 | Choose a Stores Keeper, Pathfinder or Peace Speaker. The First Adviser remains. |
| Later | Actual surpluses, observed herds and population thresholds provide further decisions; there is no automatic political promotion on turn 10. |

The neighbor exists from initialization and travels through connected regions. Contact is not forced: the player can ignore the opportunity and meet it later. Unresolved leadership precedes contact; contact precedes the second-adviser decision. Surplus and later household/hunt decisions wait behind these introductions. Inspect map and Save remain available during a decision, but the next order or turn waits for a response. Clicking a choice commits it directly.

## Leadership and cultural tendencies

The band begins with trust at 65 out of 100. Each leadership custom retains the base one influence per turn and adds at most one conditional point:

| Custom | Immediate change | Condition for additional influence | Tradeoff |
| --- | --- | --- | --- |
| Hear the households | +10 trust | Trust at least 55 | Hunger and coercive choices can undermine support. |
| Keep the ancestral promise | +5 trust | Main band remains in its founding region | Travel temporarily removes the benefit. |
| Prove it through generosity | Spend one turn of food need; +15 trust | Food covers at least two turns of need | Gifts and meals compete with the reserve sustaining authority. |

A connected daughter adds one further influence while trust is at least 50. This is one cooperation bonus, not one per daughter; current income is therefore one to three. Splitting cannot manufacture unlimited command.

Choices move three bounded tendencies: council consent, exploration and generosity. Familiar routines have a small gathering effect; consent and generosity affect trust earned through helping. These are experimental behavioral tendencies, not universal historical categories. The initial leadership choice is recorded once. Institutional renegotiation remains future work.

## Second-adviser choice

| Adviser | Value system | Useful bias | Grounds for disagreement |
| --- | --- | --- | --- |
| Stores Keeper | Preparedness | Gather, protect reserves, preserve windfalls | Gifts from thin reserves or travel before the next meal is secure |
| Pathfinder | Adaptability | Learn routes, investigate abundance, keep alternatives open | Dependence on exhausted ground; exclusion of potential guides |
| Peace Speaker | Reciprocity | Share, exchange knowledge, renew contact | Exclusion and coercion that create resentful neighbors |

Role titles and distinct symbols suit the paper interface. Counsel follows actual supplies and contact. Approval changes tone, grants no hidden economic bonus, and never locks a choice. The First Adviser continues to introduce mechanics. Later adviser selection, replacement, ideological conflict and fuller competing arguments remain open design questions.

## Land memory and ecology

A regional memory retains visits, distinct gathering turns, original and current names, meaning and hearthland status. Geographic roots and animals actually observed at arrival provide initial names. Three gathering turns or three visits can produce a familiar-place name. Six gatherings make the founding region a hearthland; another region also needs three visits. Original atlas coinages remain available, and borrowed names retain spelling and provenance.

Local practice and returns add up to 18% food. Portable habitat experience adds up to 12% in similar country; founding geography starts with a 2% imprint. Each band retains bounded habitat counters, daughters inherit their parent's experience, independent successors keep it, and a surviving daughter brings its knowledge into succession. A newly encountered people starts with its own homeland experience. Repeated actions in one turn cannot manufacture repeated learning. These are shared group traits. Individual teachers, specialist deaths and detailed teaching transmission are deferred.

Terrain and climate select from river fish, shellfish, nuts, berries, warm-forest fruit, cicadas, locusts, wild seeds, wetland roots, waterbirds, mushrooms, honey, desert flowering, cold-heath berries, fresh growth and actual-herd feeding-ground reports. At most four opportunities are retained. They generally last three or four turns, and a regional cooldown permits later recurrence. Rumors are explicitly uncertain; a reported herd may move before arrival. Its plant-food opportunity reflects growth at its feeding grounds rather than an invented kill or a guaranteed animal population. Wildlife uses ordinary adjacent moves when drawn toward nearby abundance.

## Surplus and salt accounting

Food includes dietary sodium in this prototype. Collected salt is a preservative resource: exhausting it alone no longer penalizes gathering, births or survival. There is no separate nutrient simulation, and salt is not the sole preservation method. Current neighbor gifts transfer food; dedicated salt exchange can follow later.

A real gathering receipt can offer a surplus decision from turn 3, with a four-turn minimum interval. The eligible portion is limited by food above two turns of need. Options disclose their quantities:

| Choice | Prototype rule |
| --- | --- |
| Smoke and dry | One wood per 15 eligible food, rounded up; retain 85% as preserved food. |
| Cure with salt | One salt per 20 eligible food, rounded up; retain 95% as preserved food. |
| Share | Transfer half the eligible portion, rounded up, to nearby known neighbors; improve relations and remembered help. |
| Keep fresh | No immediate cost; normal spoilage continues. |

Preservation protects a subset of the existing food total. Processing losses reduce that total; meals and gifts use fresh food first. Preserved food retains 99% per turn after meals; fresh food normally retains 95%, or 98% with the existing food-keeping milestone. These are balancing choices. Gift transfers conserve food.

From turn 12, an observed wild game herd in the current region can trigger a one-influence hunt. Success reduces the real herd and adds meat; failure can yield no food and cost lives. Mammoths have greater risk and a larger windfall. Wolves and dragons are excluded from these offers. Guided hunts are contextual events, not another permanent opening toolbar button.

## Contact and autonomous daughters

First contact offers food, route exchange or exclusion. Gifts establish goodwill and remembered help. Maps adopt unfamiliar foreign names without replacing independently coined names. Exclusion removes the neighbor from the region for three turns and leaves a grievance; it does not declare war.

Later nearby exchanges cost one influence and occur at most once per turn. Peaceful hospitality can add 5% to shared gathering; a known neighbor in the same region without an agreement creates a 10% competition penalty. Repayment requires remembered help, sufficiently good relations, proximity and real surplus. A hungry neighbor cannot create a gift from nothing.

From turn 14, at least 48 people and two turns of food permit consideration of a daughter. It receives roughly a quarter of the main band's people and proportional supplies. The prototype caps living connected daughters at three. They forage independently; the player can request Gather, Explore or Return for two turns.

Guidance costs one influence with close contact, two after three turns apart or a distance of two regions, and three after six turns apart while at least two regions away. Reunion on the main band's exact hex renews contact. Temperament affects roaming and peaceful separation after eight, ten or twelve turns apart, provided the group is at least two regions distant. Secession preserves shared origins and inherited habitat skills while branching speech. A connected survivor can succeed a lost main band. Full successor diplomacy and individual teaching remain future work.

## Comparison with the reference games

These are design conclusions for Clio, not an attempt to reproduce entire systems.

| Reference | Useful principle | Clio's adaptation |
| --- | --- | --- |
| [Humankind: Civics and Ideologies](https://community.amplitude-studios.com/amplitude-studios/humankind/blogs/737) | Gameplay conditions trigger civic and narrative decisions; immediate effects combine with ideological movement and can lead to later events. | Trigger decisions from actual hunger, surplus, discoveries or contact. Put costs and cultural direction on one directly clickable card. |
| [Civilization VI official manual](https://downloads.2kgames.com/civilization/vi/manuals/eu/CIV_VI_25TH_ONLINE_MANUAL_ENG.pdf) | Government and policies provide a reference for readable strategic tradeoffs. | Use leadership duties appropriate to a band. Avoid giving every community a state cabinet or a fixed civic ladder. |
| [Total War: Warhammer official manual](https://steamcdn-a.akamaihd.net/steam/apps/364360/manuals/TWW_PC_MANUAL_EN.pdf) | Campaign advice and missions provide a reference for timely objectives in map context. | A dismissible report identifies an opportunity and deadline; its region can be inspected before moving. The manual is for the first Warhammer game; Michael's Warhammer III screenshots guide presentation. |

The resulting approach combines contextual events, visible tradeoffs and map-linked counsel. Clio's social institutions and numerical rules are its own design choices. [Smithsonian's Getting Food overview](https://humanorigins.si.edu/evidence/behavior/getting-food) grounds the broad variety of food acquisition and tool use; it does not establish Clio's yields or a universal political sequence. Wider historical anchors remain in [Future development](FUTURE_DEVELOPMENT.md).

## Technical cost and limits

The current world has 2,562 cells. Constructing region adjacency takes O(V + E), where V is cells and E is edges; deterministic group and cell sorting adds up to O(V log V), so complete initialization is not strictly linear. The known-region index refreshes when the explored-cell count changes. Region-distance maps use breadth-first search with a 16-entry cache. Gathering touches its indexed region rather than filtering the entire globe per forecast.

Ecology retains at most four opportunities; scheduled selection considers at most 16 candidate regions. Animal attraction checks that short list per animal and chooses among adjacent moves. Actual-herd opportunity selection still scans beasts when creating an event. Social simulation starts with one neighbor and caps connected daughters at three. Recent relationship memory retains 24 entries. Land and habitat memory describe groups and regions rather than every individual.

These are structural bounds, not measured frame rates. The renderer, all-animal turn loop, fog and chronicle retain their existing costs. Existing unique place-name allocation builds an O(K) used-name set per discovery, and full known-place snapshots sort in O(K log K), with K currently bounded by the world's cells. This release does not establish billion-person scaling. If measurements justify it, prioritize cached name sets, spatial indices for large wildlife populations, reused route forecasts and event-driven UI refreshes. Richer teaching and ecology can be added deliberately without rejecting flavor because of hypothetical costs.

The user subsequently resumed verification. [Validation](VALIDATION.md) records the passing core and desktop checks, eight 45-turn campaigns, ecology calendars, save compatibility, and two corrected rules bugs. Local draw timings show that generating the map is substantially more expensive than cached redraws; they are observations rather than frame-rate guarantees. Long-form balance and voice quality remain outside that test pass.
