# Clio — The living atlas

**A game about playing history, beginning with fifty people and an unfamiliar world.**

This new C# project contains a runnable Windows design prototype, an engine-independent simulation foundation, a Unity presentation starter, and a substantial pre-bronze game design. It is separate from the existing Python and JavaScript Clio projects in this workspace.

## Guided beginning — sage-37

**New stories now begin with the First Adviser and a deliberately small set of controls.** This experimental default follows one tribe across regions. The aged paper map carries stains, wear and uncertain marks near the known frontier; distant country remains hidden in dense haze. These suggestions are rumors, not discovered resources or revealed terrain.

The opening now starts closer to the tribe, at zoom **14** instead of **7**. **Move** opens a small left-hand drawer beside numbered arrival markers on the map. Hover a destination or marker to see its route before spending influence; click either to travel immediately. Known portions use solid ink and unknown portions use dashes, while undiscovered terrain stays hidden. Cancel restores the previous camera.

- **Turn 1:** read the First Adviser's evening report, then **End turn**. That is the only decision. The people rest without spending supplies.
- **Turn 2:** gain **1 influence**, with another point each turn afterward. Unspent influence carries forward. **Gather** spends one point to collect food, wood and any available salt from the current region; **Move** spends one to enter a neighboring region. There are no separate wood or salt orders, and no Make camp command in this mode.
- **Turn 3 onward:** the compact **Supplies**, **First Adviser** and menu controls become available. Open them when needed; the map remains the main screen.

**Wildlife is visible again from turn 2.** Actual animal groups roam between turns, with compact counters and group badges to avoid crowding. Click a counter or group badge for a short observation card. These early lessons allow observation; hunting, taming and combat remain later additions to guided play.

**The First Adviser now reports actual changes:** food consumed and spoiled, salt and wood used, population changes and newly observed animals. Routine updates stay in the bottom summary or are available through First Adviser; automatic reports focus on lessons, new sightings and material changes such as shortages or recovery. The same generic advice no longer returns every turn.

**Voice is on by default.** The visible **Voice** control is available even during the first introduction; press **V** to mute or unmute, with the preference remembered between sessions. A calm, synthetic Northern British male voice narrates the two opening reports and live counsel. Closing a report or issuing an order stops its speech. [Voice setup and credits](src/Clio.Desktop/Assets/Advisers/Voice/README.md) · [Original sage portrait](src/Clio.Desktop/Assets/Advisers/FIRST_ADVISER.md).

Press **Space** to end the turn. From turn 2, **F** gathers, **M** opens regional destinations, and **Ctrl+S / Ctrl+O** save or load. From turn 3, **C** opens or closes the First Adviser's counsel. Click a destination to move; the opening introduces these choices before showing the larger interface. [Guided rules and save behavior](docs/GUIDED_OPENING.md).

To play the older **Manual**, **Semiautomatic** or **Automatic** modes, uncheck **Guided beginning** when starting a new story, or load an existing story. Old saves keep their rules; they are not converted to influence play.

![An earlier Clio map prototype](artifacts/peoples-smoke/clio-world.png)

*Earlier build shown above; `sage-37` has no new screenshot render.*

## Play it

The **Clio** desktop shortcut and `Launch Clio.cmd` use the stable `launch.ps1` entry point. Successful `build.ps1` runs update `build/current-build.txt`, so future version folders do not require a replacement shortcut. The desktop and taskbar icons use the project's permanent `Clio.ico`. Both follow the stable launcher. The running build is identified in the window title and campaign menu; this release is `sage-37`.

Double-click **[Launch Clio.cmd](Launch%20Clio.cmd)** to open the latest completed build. The release target is **[build/sage-37/Clio.exe](build/sage-37/Clio.exe)**. Keep `Clio.Simulation.dll` beside the executable, and retain its `voice` folder for offline live narration. The native build uses the Windows .NET Framework already present on this machine; it requires no browser, account or server.

New saves use `CLIO-STORY-16`, recording whether the story began with Guided beginning. V1–V14 positional headers and V15 named headers retain their original readers and command replay. Older applications cannot read V16 saves. Loading preserves the original file and leaves automation paused.

Existing guided stories replay their original commands before a recorded `enable-guided-wildlife` upgrade adds future animal movement. The format stays V16; executables from before this upgrade cannot read that new command. Existing full-mode stories retain their rules.

**This is an experimental design iteration.** The simulation and desktop application compiled successfully. Tests, screenshot renders and automated playthroughs remain paused at the user's request.

## Legacy modes and earlier mechanics

The following reference describes the larger **Manual / Semiautomatic / Automatic** game retained alongside Guided beginning. Its two actions per band, eight order icons, multiple advisers, household splitting and battles belong to those legacy modes. They are not additional controls hidden inside the new opening. Earlier art and feature notes below retain their original release names.

**Paper campaign map (`bestiary-35`, introduced in `vellum-34`):** the whole map reads as a hand-drawn atlas on warm parchment. Unexplored space remains paper; sparse sketched trees, hatched mountains, inked watercourses and pale watercolor washes describe known land. Paper counters, notes and controls use restrained accents for selection, supplies and danger. The compact edge layout remains: resources at the top, navigation at the upper right, and band orders and turn controls in opposite lower corners. Save, Load, New story and fullscreen stay in the upper-left menu. Hover for explanations; click for ledgers and records. The paper adviser portraits share this drawing language, inspired by Michael's Cromblog studies.

**Drawn map symbols (`bestiary-35`):** animal silhouettes become small naturalist ink sketches, with population figures and health rules on quiet paper annotations. Food uses a leafy berry sprig; salt uses cubic crystals beside water strokes; exploration uses an engraved compass rose. These illustrations sit directly on the chart, without floating hex badges or oval pedestals. Hover still explains each opportunity and clicking still opens its place record. Existing crowding limits, selection, hostility and domestic-animal cues remain.

**Clio opens fullscreen automatically.** Press **F11** or **Alt+Enter**, or use Fullscreen in the upper-left campaign menu, to restore the previous window. Toggle again to fill the current monitor without window borders. **Esc** closes an open event, encounter, map menu or selection card first; otherwise it exits fullscreen and returns control from autoplay. The campaign map fills the window while controls keep their proportions; ledger pages use centered margins on other aspect ratios. Mouse picking follows the same viewport. Fullscreen spends no game action and does not alter a saved story. Offscreen rendering and smoke checks do not open fullscreen windows.

Each revision has its own build folder, leaving older running games undisturbed. Save your story in the old window, open the updated launcher, then use **Load**. Older stories replay their original rules before the normal Load flow records upgrades for future play: cultural place names, salt, mobile encounters, tribal bands, terrain costs, band dispositions, gatherings, wood, livestock and tactical battles. Old independent peoples stay independent; future daughter bands join your tribe. Wood-enabled stories introduced V12, retaining gameplay mode and decision records; current saves use V16. Loading does not overwrite the original file and always leaves automation paused. [Compatibility and tribe rules](docs/TRIBES.md). [Mode and decision persistence](docs/STORY_MODE.md). [Wood upgrade](docs/WOOD.md). [Livestock upgrade](docs/LIVESTOCK.md).

**Legacy stories open with a parchment briefing:** meet your people, read their starting food and salt, and learn the first choices ahead. Choose **Begin our story**, press **Enter/Esc**, or choose **Meet advisers**. A compact adviser cue offers **Details** for the full explanation and competing arguments. Deliberate map and band inspection temporarily hides automatic cues; their HUD counters remain available. Reading spends no action.

The legacy one-band story starts with 50 humans, 210 food reserves, 20 salt, 12 wood, two priorities per band per turn, and **Zhol** as the founding language. The starting people are **Zholhen**. `New story` changes the band name, world seed, founding culture, language sound palette, ancestry, and one-band/four-band setup. Leaving the name blank uses Zholhen for Zhol, or the selected culture's naming recipe for other founders.

**Zhol** is Michael's custom Chinese–Spanish sound fusion: *shua* (water), *huego* (fire), *lanbo* (wolf), and *rente* (people). Its name joins *zhong* with the *ol* of *español*. It is the default for new stories, while loaded stories keep their own languages. [The full founding vocabulary and design rule](docs/ZHOL.md).

**Time advances in turns**, starting at Turn 1. End a turn to resolve upkeep, growth, animal movement and the choices of other peoples. There is no year measurement or calendar selector. New stories use undated turns with prevailing conditions; loaded stories display turns while retaining their original underlying rules. [Time, conditions and domestic effects](docs/HISTORY_TIME.md).

**Every people remembers its own map.** Firsthand discovery gives each hex a name coined in that people's tongue. Peaceful neighbors exchange their known maps: unfamiliar hexes keep the exact foreign names they learned. Independent discovery creates a local name even if someone else already named the land. Existing names are never overwritten by later visits or contact. A daughter people inherits its parent's map. Select a hex to read how its name was learned; opening Atlas view never discovers or names land. [Naming rules](docs/PLACE_NAMES.md).

The legacy bottom dock's **Mode** button offers **Manual**, **Semiautomatic** and **Automatic**. **Manual** is the initial legacy mode: choose each band's actions yourself. **Semiautomatic** presents two or three choices drawn from your people's current situation. Read the consequences, then click a choice card or press **1 / 2 / 3** to apply it immediately. Your bands carry out that direction for three turns, with urgent developments able to bring the next decision sooner. **Pause / Continue story** or **P** controls the run; **Return to Manual** restores individual orders. **History → Your decisions** remembers the choices. [All three legacy modes](docs/STORY_MODE.md).

Choose **Automatic** to start watching immediately. The computer handles the bands and turns without story choices, using the existing autoplay rules. The dock reads **Automatic** while it runs; **P** or **Take control** returns to Manual. **Watch settings** retains **1× / 3× / 10×**, camera following and major-event pauses. Opening Save, Load or New Story stops automation. Automatic is temporary: its saves load in Manual with automation stopped. Saved Semiautomatic stories retain their mode and direction but load paused. This change adds no new save format. [Autoplay background](docs/AUTOPLAY.md).

The main pages are **Map**, **Economy**, **Culture**, **Units**, **Diplomacy**, and **History**. **Culture** contains **Practices** and **Language**; the latter retains living speech, vocabulary and descent previews. **Economy** has **Overview**, **Demographics**, **Resources**, **Trade**, and **Finance** sub-tabs that explain the current household mechanics. Demographics records tribe-wide births, losses and secessions; Resources exposes food, salt, wood and animal support; Finance tracks provision inflows, outflows and the selected household's next-turn forecast. Trade shows known peoples and exact invitation costs and food/salt gifts. Overview keeps the summary short and leads to those detailed ledgers. Currency, taxation, prices and recurring trade routes remain future work. [The quiet interface](docs/INTERFACE.md).

**Diplomacy** begins as a blank page. Once a band actually separates from your tribe, it lists living foreign peoples observed in known land. Forming a controlled daughter band, temporary cultural drift, and the four-founder setup do not unlock it. Each record shows current neutrality or an existing feud, neighboring presence, observed population and any recorded descent from your tribe. **Find their band** opens the map record without issuing an order. **Arrange a gathering** invites a known peaceful splinter to travel to a meeting, where supplies can be given and a return visit agreed. Each paid choice shows an explicit preview; advisers explain the consequences. [Gathering rules](docs/GATHERINGS.md). [Diplomacy's first relationships](docs/DIPLOMACY.md).

**Units** lists every controlled band and its companions, actions, supplies, personality, contact deadline and map links. Forming daughters grows a band into a tribe of controlled households. Daughters receive two actions per turn beginning next turn. Their semirandom dispositions range from **Loyal** to **Separatist**: the more independent ones favor travel away from the leader and can become their own people after only **3–6 missed closes** when given space. Loyal households have longer to reunite. An untouched, supplied daughter may make one voluntary journey; any successful order prevents it that turn. **Hold** explicitly finishes its actions without moving. Reunite on the leader's hex to reset separation. If the leader dies, a surviving tribal band succeeds it. [Dispositions and deadlines](docs/TRIBES.md).

**Salt is essential to survival.** Fifty people consume 5 salt per turn. Visit a coast or salt spring and use the **Gather salt** crystal icon in the bottom action row; one action gathers five turns of supply. Consecutive shortages reduce gathering and cohesion, stop births, and begin causing deaths on the fourth deficient turn. **Economy → Resources → Salt** explains the exact forecast and remembered sources. [Salt rules](docs/SALT.md).

**Wood supports fire and camps.** Food and salt remain essential; wood supplies an efficiency and protection bonus. Use **Gather wood [W]** for one action: forests yield more than bare ground. At turn end, each band automatically burns its full fuel need, `max(1, population × 0.04)`, if available. A supplied fire reduces people's food upkeep by 10%, with the result rounded up, and prevents cold-exposure deaths that turn. Without enough fuel, no partial fuel is spent and the bonuses lapse; there is no separate wood-shortage death penalty. New or upgraded bands receive six turns of fuel at their current size. **Make camp** costs one action, **30 food and 10 wood**. Read reserves, yields and benefits in **Economy → Resources → Wood**. Semiautomatic stories include choices that prioritize fuel and camp preparation. These quantities are prototype choices, not historical measurements. [Wood rules and historical basis](docs/WOOD.md).

**Four advisers offer competing counsel.** The **Economic adviser** prioritizes supplies, the **Military adviser** security, the **Cultural adviser** knowledge, and the **Social adviser** relationships between bands. Their role labels replace personal names for readability. Each has an original pencil-and-ink portrait on warm paper beside their advice. A small portrait-and-role cue offers one actionable sentence and **Details**; the full council lets you hear all four on the same facts, compare their arguments and costs, and read their objections to one another. **Prefer this adviser** makes that voice speak first in ordinary counsel; urgent warnings retain their specialist. This session preference gives no orders and does not change autoplay. Only one automatic cue appears at a time; deliberate map or band inspection hides it without acknowledging the advice. Choose adviser frequency in Watch settings or the council: High (default) teaches current mechanics and warns about concerns; Moderate offers contextual teaching with fewer reminders; Low keeps urgent warnings and major developments; None disables automatic adviser cards. The setting is remembered between games, and manual counsel is always available. Open **Advisers** or press **C**; reading pauses autoplay and spends no action. [Adviser rules and controls](docs/ADVISERS.md).

The **Map** fills the available width. The campaign keeps people, food, salt and wood in its compact top-center cluster, with advice and events at the upper right. Other pages retain the fuller symbolic strip for population changes, supplies, drifting bands, observed hostile bands and ready bands. Hover explains each symbol; click opens the corresponding account. Resource warnings are checked per band even though totals cover the tribe. The selected-band card starts closed; open the band badge when you need that household's actions, supplies and contact status. Press **N** or **Next band** to select the next household with actions remaining; this takes control from autoplay without advancing the turn. **Reunion route** previews a path through known land to the current leader, with action cost and estimated turns. It updates as the situation changes and never issues movement orders.

**Crowded hexes stay compact.** Several groups share one representative party, at most one animal counter, and a count badge. Click the count to open a paged roster of every band and animal group there. Selecting your household assigns orders to it; inspecting foreign groups preserves your commanded band. The selected band's name takes priority over neighboring labels. Hover over a place, unit or map control for a brief explanation; selection cards link to **Economy**, **Culture → Language**, or **Units**. Viewing these records never spends an action.

**Closer map zoom:** scroll the mouse wheel to zoom in or out. `zoom-31` doubled the previous maximum magnification; this release retains that range, letting you inspect a smaller area more closely. The starting view and farthest zoom-out are unchanged.

**Right-click movement:** select any controlled band's banner, then right-click an adjacent known land hex. Ordinary land uses **one action**; entering mountains or crossing a river uses **two**, including when both obstacles apply. Mountains remain passable. Occupied destinations open an encounter review before commitment. A gold ground ring and the band name in the orders dock identify the unit receiving orders; inspecting terrain or encounter targets preserves that actor in tribal play. Hovering land previews the real cost. Animal companions follow their household and do not yet have independent movement orders. Distant hexes require successive adjacent moves; this does not queue multi-turn routes.

The regional layout retains the supplied **Humankind** references: closer, tilted framing, connected mountain ranges, forest clearings, river valleys and food, salt and exploration markers. The `vellum-34` pass draws these in ink and muted washes. Use the symbol toolbar to inspect the **Food / Salt / Explore** guide or toggle highlights; hover explains each icon. An unoccupied hex gets at most one marker, with salt taking priority over food, then exploration. Occupied hexes leave space for units; their resources remain available in place records and ledgers. Food markers identify strong current gathering, while frontier markers suggest explored places beside unknown land; they are not automatic pickups. [Landscape and travel rules](docs/LANDSCAPE.md).

Earlier **Civ IV** reference passes used miniature travelling parties, shaded standards, green forests and bright coastal shallows. The current paper map replaces that painted treatment with cartographic marks and paper counters. Hex names appear on hover by default; **Map views → Place names** shows them across the map. Clio retains its historical library typography and its illustrated desktop renderer.

The Manual bottom dock puts all eight actions in one compact icon row: **Gather food**, **Move / meet**, **Attack**, **Befriend**, **Make camp**, **Form a tribal band**, **Gather salt** and **Gather wood**. There is no nested Orders menu. Hover an icon for its name, purpose, cost, available shortcut and availability; **F** gathers food, **M** moves, **A** attacks, **B** befriends and **W** gathers wood. The icons use a leaf, route, bow, heart, tent, branching kinship, salt crystals and a bundle of wood. **Map views** groups layers, grid and the known-land/atlas toggle. **Watch settings** contains adviser frequency, autoplay, speed, event pauses and camera following. A background click or **Esc** closes an open menu; Esc closes selection cards before leaving fullscreen or stopping automation. Small event notices offer **Read** for the full explanation; **History → Events & counsel** keeps the archive. [Map controls background](docs/MAP_INTERFACE.md). [Current modes and action row](docs/STORY_MODE.md).

**Regional battles.** The world already groups connected hexes into geographic regions. **Map views ? Regions** now outlines them clearly; these are not political borders. Attacks open a tactical battlefield built from the actual nearby hexes. Deploy temporary formations, use the ground, move and strike or defend, and choose when to retreat. Campaign actions and tactical rounds are separate; casualties, wounds and outcomes persist in the world. Incoming attacks can interrupt the turn, which resumes after battle resolution. Automatic and Semiautomatic resolve through the same battle rules. Save during deployment or combat and load back into that battle with automation paused. [Battle rules and controls](docs/BATTLES.md).

**Animals are moving groups with lasting identities.** Click a counter to inspect its count, condition, strength and remembered trust. Herds, packs and independent bands move when turns close; brief animation shows observed movement. Select **Attack** or **Befriend** to open an encounter sheet before committing. A same-hex encounter uses one action; an adjacent approach uses that route's one- or two-action travel cost, with supplies and offerings also paid. Groups can flee, people can retreat, and wounds persist. Attacking another people or their companions begins a feud.

**Domestic herds produce according to their size.** Aurochs become cattle; cattle and goats provide milk each turn. Select an owned herd to see its output, care cost and a **Slaughter** action: taking meat spends one action and removes animals, reducing future milk. Milk and meat both enter food reserves, with separate ledger receipts. Wolves become **dogs**, giving hunting bonuses without gathering or direct food bonuses. **Deer cannot be domesticated.** Semiautomatic choices can favor milk or immediate meat; Automatic can slaughter as an emergency food measure. [Exact livestock rules](docs/LIVESTOCK.md).

When the final controlled household dies, **The last hearth falls silent** presents the recorded cause and the tribe's legacy. Save or read its history, survey the map, load a story or begin again. The loss screen can be dismissed and reopened; the founder's death alone does not end a surviving tribe.

**Historical founding cultures** are experimental options in New Story: early Chinese, early Egyptian, and Sumerian (Mesopotamian) inspirations. The dialog previews words and a suggested name. These affect the first culture's vocabulary and names in the generated world; other founders retain their generated languages. The templates and later sound changes are a game experiment, not reconstructed proto-languages. [Roots, sources, and limits](docs/HISTORICAL_TEMPLATES.md).
| Control | Action |
|---|---|
| `F11` / `Alt+Enter` / campaign menu Fullscreen | Toggle borderless fullscreen on the current monitor; restore the previous window |
| Hover over a cell, counter or map control | Read a brief contextual tooltip |
| Click a cell | Open its terrain, gathering forecast and naming record |
| Click a banner | Open that band's condition and ledger links |
| Click a group-count badge | Open the complete paged roster of groups sharing that hex |
| `N` / Next band | Take manual control and select the next controlled band with actions remaining |
| `C` / Advisers / Details | Pause autoplay and read economic, military or development counsel; Esc or Enter closes the council |
| Hold / Units: Hold this turn | Finish the selected band's actions, preventing voluntary movement this turn; upkeep and contact deadlines still apply |
| Reunion route | Toggle a known-land path preview to the tribal leader; no movement is ordered |
| Click an animal counter | Open that group's condition and encounter choices; repeated clicks cycle overlapping groups |
| Right-click a hex with your band selected | Move to adjacent known land, or review an encounter at the clicked destination |
| `M` / Move / meet | Move to adjacent known land or open choices for a selected unit |
| `F` / Gather food | Spend an action gathering; local depletion reduces repeated yields |
| `A` / Attack | Review an attack on the selected animal group or another band, then commit in the sheet |
| `B` / Befriend | Review a peaceful approach to a wild animal group, then commit in the sheet |
| Esc / Leave alone | Close the encounter sheet without spending a priority |
| Make camp | Spend one action, 30 food and 10 wood on a camp; moving abandons it |
| Gather salt crystal icon | At a salt source, spend one action gathering five turns of supply; away from sources, open the salt ledger |
| `W` / Gather wood | Spend one action gathering wood; hover the wood icon for yield and fuel needs |
| Form a daughter band | At 80 people and adequate stores, share people, food, salt and wood with another controlled tribal band |
| Space / End turn | Resolve all households, autonomous movement/encounters, recovery, food, salt, firewood, growth, exposure and tribal contact |
| Drag / mouse wheel | Turn the globe / scroll in and out, now up to twice the previous closest magnification |
| Home / Find band | Return to your band |
| `G` | Toggle cell boundaries |
| Map views → Place names | Toggle persistent hex names; hover always reveals remembered names |
| Mode | Choose Manual actions, Semiautomatic story decisions or Automatic watching |
| Click a story choice / `1` / `2` / `3` | Immediately commit that choice and let the bands carry it out; no confirmation step |
| History → Your decisions | Read chosen priorities; Full history retains actual actions and outcomes |
| Save / Load | Store and replay your story as a `.clio` file, including its mode and decisions; automation loads paused |
| P / Take control | Manual: start Automatic. Automatic: return to Manual. Semiautomatic: P pauses or continues the story |
| 1× / 3× / 10× | Set autoplay pace |
| Follow: on/off | Follow autoplay moves with the map camera |

For a first exploration, inspect the nearby salt sources and strong food markers. Gather, replenish salt before the reserve runs out, and check **Economy** for household forecasts. Try a wolf encounter while reserves are healthy; one peaceful offering does not make a domestic dog. Leave depleted ground when yields fall, and allow a full turn for mountain or river travel. New stories have prevailing conditions; only loaded legacy stories retain the original three-turn seasons.

**Known land is now the default**, including after New Story and Load. Atlas view remains available for world inspection. Food, natural-region, speech, and **Polities** overlays show alternative map readings. Polities have persistent colors, distinct emblems, and banners; their overlay depicts local presence rather than land ownership. The speech overlay is a provisional influence visualization around known bands, not a measured language census. Language previews are explicitly illustrative; switch to **Show living speech** for profiles carried by peoples visible under the chosen discovery mode.

The current map uses parchment unexplored space, sparse pen-drawn vegetation, hatched ridges, watercourse strokes and faint ochre or muted blue-gray washes. Fine detail settles after camera motion; static map drawing is cached. Garamond titles, Baskerville controls, Constantia reading text and italic marginal notes continue the historical library character. [The interface notes](docs/INTERFACE.md) describe `bestiary-35`; [the earlier aesthetic notes](docs/AESTHETICS.md) retain the previous painted-atlas direction and its boundaries.

## The main design recommendation

Use a **true globe of mostly hexagonal cells**, with small sites inside them for journeys, camps, gardens and crossings. Put natural regions, habitual use, political claims, culture and language on separate layers. A region gives a landscape a name; it does not automatically grant every resource in it to the first town that settles there.

The prototype generates a dual icosphere with **2,562 cells: 2,550 hexagons and 12 pentagons**, reciprocal adjacency and no longitudinal seam. Mostly hexagonal spherical systems require exceptional cells; [H3's official overview](https://h3geo.org/docs/core-library/overview/) describes the same twelve-pentagon constraint. This implementation is custom geometry, not an H3 binding.

At Earth scale these prototype cells are much too large to stand for a day's walk. The production design therefore separates regional cells from local sites and bases movement on distance, terrain and provisions. The current one-cell action is an intentional compressed prototype rule. The map uses an Earth-like oblate visual projection; all poles remain part of the same connected travel graph.

## Read the design

| Document | What it resolves |
|---|---|
| **[Quiet interface](docs/INTERFACE.md)** | Shared symbolic status, optional map details, compact advice and retained economic ledgers |
| **[Game design](docs/GAME_DESIGN.md)** | Survival, population, nomadic and settled strategies, fission, confederacies, composite cultures, fantasy ecology, and the first pre-bronze campaign |
| **[Future development notes](docs/FUTURE_DEVELOPMENT.md)** | Consolidated proposals: nonagricultural arcs, assemblies and chiefdoms, plus deferred sedentism, agriculture and state-formation research |
| **[Map and art direction](docs/MAP.md)** | Hexes versus grids versus territories; globe scale, pole traversal, regions, visual layers, HDRP terrain and Blender asset plan |
| **[The living atlas](docs/AESTHETICS.md)** | The implemented native aesthetic pass, known-land behavior, persistent polity identities, and visual review fixtures |
| **[Turns and provisioning](docs/HISTORY_TIME.md)** | Turn iterations, conditions, household needs, domestic benefits and legacy calendars |
| **[Salt and survival](docs/SALT.md)** | Sources, reserves, gathering, shortage consequences and exact household accounting |
| **[Regions and tactical battles](docs/BATTLES.md)** | Deployment, real terrain, tactical rounds, outcomes and save compatibility |
| **[Livestock, milk and meat](docs/LIVESTOCK.md)** | Herd production, slaughter tradeoffs, hunting dogs and save upgrades |
| **[Wood, fire and camps](docs/WOOD.md)** | Gathering, automatic fuel use, food savings, exposure protection, camp costs and historical basis |
| **[Advisers](docs/ADVISERS.md)** | Economic forecasts, observed threats, urgency, acknowledgement and inspection links |
| **[Diplomacy](docs/DIPLOMACY.md)** | The first independent peoples, known neighbors, shared origins and current relationships |
| **[Gatherings](docs/GATHERINGS.md)** | Invitations, physical meetings, food and salt gifts, return promises, adviser perspectives and clearer map opportunities |
| **[Gameplay modes](docs/STORY_MODE.md)** | Manual actions, Semiautomatic decisions, Automatic watching, pause controls and saved decisions |
| **[From a band to a tribe](docs/TRIBES.md)** | Multiple controlled bands, reunion, drift, secession, succession and the final account |
| **[Landscape and travel](docs/LANDSCAPE.md)** | Useful-place highlights, known rivers, passable mountains and action costs |
| **[Names of places](docs/PLACE_NAMES.md)** | Independent discoveries, foreign names learned through contact, inherited maps and name provenance |
| **[Moving groups and encounters](docs/UNIT_ENCOUNTERS.md)** | Individual targets, species, wounds, trust, feuds, companions and V4 upgrades |
| **[Language design](docs/LANGUAGES.md)** | Founding phonotactics, consistent sound change, dialect contact, branching, loanwords, endonyms/exonyms, and place-name history |
| **[Advancement web](docs/ADVANCEMENT_WEB.md)** | 28 proposed practices with explicit prerequisites, evidence, costs, benefits, upkeep and alternate paths |
| **[Technical architecture](docs/ARCHITECTURE.md)** | Simulation/presentation boundary, turn resolution, persistence, determinism, scale, performance gates and implementation limits |
| **[Unity starter](unity/README.md)** | Import the same core into a Unity 6 HDRP project and create a globe scene |
| **[Validation record](docs/VALIDATION.md)** | What was actually compiled, tested and visually inspected |

The core distinction is between **what people know, what they do, whom they recognize as a ruler, and how they speak**. Those histories influence one another without collapsing into one civilization label. A daughter polity initially speaks the same language. Its speech changes through later separation and contact. Domestication creates a particular lineage in a particular place. Farming is one viable commitment among several, with continuing costs.

## What runs now, and what is still design

The current default is the guided influence opening described above. The broader systems below remain implemented in the legacy modes, with larger social and economic systems still in design.

Implemented across the prototype: generated globe/climate/biomes; known rivers and terrain movement costs; useful-place highlights; roaming bands and individually selectable animal groups; food and salt provisioning, depletion, historical conditions, growth and starvation; wood gathering, fire fuel and bonuses, wood-costed camps and camp yield; regional tactical battles, deployment and persistent results; targeted attacks and peaceful approaches; persistent group trust, wounds, casualties and retreats; inter-band feuds; population-scaled cattle and goat milk, explicit herd slaughter and care, hunting dogs; eight knowledge milestones; four ancestry adaptations; multiple controlled tribal bands, reunions, drift, secession and leader succession; tribe-wide autoplay; experimental semiautomatic story decisions and remembered priorities; deterministic languages and sound changes; experimental founding templates; language-root place names; event archive, chronicle and dramatic final account; population and household ledgers; paid invitations, physical gatherings, food/salt gifts and recorded return promises between independent peoples; V1–V16 save/replay; native atlas interface.

Mobile encounters require 6 successful contacts for deer, 10 for wolves, 12 for aurochs, 18 for mammoths and 40 for dragons, with different offering costs and chances. Each attempt spends food reserves; only one encounter with the same group is allowed per turn. A successful bond retains the existing group and surviving population. Companions travel with their owner; if that household dies, they become independent groups again. These are compressed prototype relationships, with breeding, genetic selection and multigeneration viability still to be designed in depth.

Still designed: household labor and mixed populations; robust contact-driven language divergence; historical name attestations; involuntary fission; negotiations, peace treaties, confederacies, tactical battles and cultural absorption; distinct villages/towns; deep herd ecology and disease; watercraft; the other twenty proposed advancements; editable advancement data; later ages and billion-person scaling. The current fighting model resolves group damage and feuds, without armies, conquest or political borders. The four cultural practice values are diagnostics; cohesion affects fighting but does not yet drive political separation.

**The Windows executable is a native C# playtest harness, not a Unity/HDRP build.** Unity, Blender and the .NET SDK were absent from the available toolchain. The starter provides source and import instructions; its editor import, materials, camera and Windows player build still require validation in Unity. The detailed art direction is a production target; the included screenshots show the actual procedural Windows renderer.

## Build

Keep new iterations in their own sibling folder under `build` by updating `$outputPath` in `build.ps1`. This preserves earlier binaries and allows an older game window to remain open. The build script publishes its chosen folder to the stable launcher after compilation and any requested checks succeed; do not point the desktop shortcut directly at a versioned executable.

From this directory in PowerShell:

```powershell
.\build.ps1
```

The build script targets `build/sage-37` using the installed Windows compiler and embeds the adviser artwork and two opening voice recordings. It installs nothing. To add the optional offline Piper engine and voice model, run `tools/prepare-adviser-voice.ps1` once, then build; the download is approximately 97 MB. The build copies `build/narration/runtime` into `build/sage-37/voice`. Without it, the embedded recordings still work and live reports use installed Windows speech. [Voice asset licenses and setup](src/Clio.Desktop/Assets/Advisers/Voice/README.md).

The optional `-Test` and `-Render` switches remain available, but are deliberately not used for this experimental design iteration at the user's request. This release is delivered through a compile-only build; render, gameplay, replay and aloud-audio checks remain paused. See [the validation record](docs/VALIDATION.md) for earlier runs. `src/Clio.Simulation/Clio.Simulation.csproj` also declares the intended .NET Standard 2.1 target for a future SDK-equipped build; that target itself was not tested here.

For a Unity HDRP project created through Unity Hub, import the sources with:

```powershell
.\prepare-unity.ps1 -UnityProject 'C:\path\to\your\UnityProject'
```

Use a fresh project without an existing `Assets\Clio` directory. The script imports source and an engine-independent assembly definition; it does not configure an HDRP pipeline asset or install an editor. Follow [the Unity instructions](unity/README.md).

## Visual references from earlier builds

These images document previous layouts and the painted map treatment. They are not renders of the current `sage-37` opening or map.

- [Diplomacy before separation](artifacts/diplomacy-ui-review/01-new-story-diplomacy.png)
- [An independent people of your lineage — fixture](artifacts/diplomacy-ui-review/03-independent-lineage.png)
- [Economic adviser — low-salt household fixture](artifacts/adviser-ui-review/05-salt-council.png)
- [Military adviser — observed hostile-band fixture](artifacts/adviser-ui-review/08-military-council.png)
- [Regional map](artifacts/peoples-smoke/clio-world.png)
- [Planetary view](artifacts/atlas-review/clio-globe.png)
- [Crowded-hex roster — isolated fixture](artifacts/band-panel-review/12-stack-twelve-bands.png)
- [Reunion route — isolated fixture](artifacts/band-navigation-review/reunion-route.png)
- [Mountain and river landscape](artifacts/atlas-relief-review/03-seeded-wooded-river.png)
- [Economy overview](artifacts/clio-economy.png)
- [Demographics](artifacts/clio-economy-demographics.png)
- [Resources](artifacts/clio-economy-resources.png)
- [Trade](artifacts/clio-economy-trade.png)
- [Finance](artifacts/clio-economy-finance.png)
- [Units](artifacts/clio-units.png)
- [Event reading sheet](artifacts/clio-event.png)
- [Place selection card](artifacts/map-card-review/known-land.png)
- [Animal selection card](artifacts/map-card-review/wild-wolf.png)
- [Companion benefits card](artifacts/map-card-review/domestic-wolf.png)
- [Encounter choices](artifacts/encounters-review/encounter-neighbor.png)
- [Moving groups — isolated review fixture](artifacts/mobile-renderer-review/autonomous-movement.png)
- [Culture practices](artifacts/clio-culture.png)
- [Culture language comparison](artifacts/clio-languages.png)
- [Played chronicle](artifacts/clio-chronicle.png)
- [Known-land starting view](artifacts/clio-known-start.png)
- [Closer terrain](artifacts/clio-terrain-detail.png)
- [Polity art fixture — illustrative positions](artifacts/clio-four-polity-fixture.png)
- [Polity and wildlife symbol sheet](artifacts/identity-review.png)

Further engine work includes a Unity/HDRP vertical slice with local sites, richer terrain and moving characters. The native prototype now provides food-and-salt survival, useful wood supplies, controlled tribal households and contact-driven separation to develop before that transition.
