# The First Adviser: guided foraging opening

The current `journeys-48` opening adds [regional reports, local visits and optional promises](JOURNEYS_AND_PROMISES.md) to the [branching fantasy stories and six independent relationships](FANTASY_STORY_ARCS.md). Goblins can be negotiated with, dwarves and elves can become allies or enemies, and neighbors can trade or fight one another. The older woodland notes below describe the first roster prototype; their unconditional goblin hostility is superseded in new stories. V19 saves preserve that earlier behavior.

New journeys appear under **Move → People & reports**. Turn-4 and turn-6 rumors point toward dwarven and elven country without tracking unseen bands. A visible band in the current or neighboring region can be approached with **Visit**. From turn 8, known peaceful peoples may offer a voluntary promise with a deadline; the adviser and Relations link to its terms. New V21 stories enable these rules explicitly. V20 stories retain their original movement and story behavior.

## Woodland and neighboring peoples — woodland-46

New guided stories use exactly three other starting bands: dwarves, elves and goblins. This replaces the initial human neighbor described in the older foragers-38 design below. Dwarves favor reachable hills and mountain ridges; elves prefer dense woodland; goblins roam toward the player. Each moves between actual adjacent hexes. Seeing a counter does not start contact: units must be on the same or neighboring hexes. Peaceful peoples keep separate relationship memories, gifts, hospitality and aid. Goblins are hostile and do not offer peaceful exchanges.

From turn 7, nearby goblins can start an incoming regional battle. The first battle opens deployment help; deploy, fight, retreat or auto-resolve with A. Space closes the result. The guided world waits during combat; autoplay resolves the battle with its playstyle's retreat rule unless you press P. Closing a result does not consume a second world turn. Reports retain the outcome. Surviving goblins withdraw and have a five-turn raid cooldown; the opening raiders are deliberately a small force.

Forest density is deterministic and spatially correlated. The map uses roughly 4–35 varied tree symbols per woodland cell, with space retained around units and riverbanks. The same density scales wood gathering: the base local forest estimate for 50 people ranges from about 9 to 31 wood before other modifiers. Regional Gather averages local yields, then applies recovery and storage limits. Tooltips distinguish local abundance from the region's final forecast.

New guided stories record `enable-forest-density` and `enable-fantasy-peoples`. V19 replay also records peaceful partner selection through `guided-select-neighbor:<band>`. Existing saves retain the previous ecology and human-neighbor behavior. The historical opening notes below remain useful background; the fantasy roster supersedes their single-neighbor schedule.

`foragers-38` develops the experimental default around land memory, temporary abundance and the first relationships between peoples. The player directs one main band through **Gather**, **Move** and occasional decisions. Later daughter bands act independently and receive broad guidance through influence. Existing Manual, Semiautomatic and Automatic stories retain their separate rules.

The [first ten turns](FIRST_TEN_TURNS.md) document gives the event sequence, prototype tradeoffs, historical boundaries, game comparisons and technical costs. The [future development notes](FUTURE_DEVELOPMENT.md) retain the larger plans, including agriculture and political arrangements beyond the current tribe.

## First ten turns

| Turn | What becomes relevant |
| --- | --- |
| 1 | The First Adviser's evening introduction. **End turn** is the only gameplay decision; this first night consumes no supplies. Voice can already be muted. |
| 2 | Gain one influence and learn Gather and Move. Unspent influence carries forward. Actual animal groups become visible on known land. |
| 3 | Supplies, counsel and the compact menu become available. A report points to a neighboring region where an ecological opportunity is expected during turns 6–9. |
| 4 | A report may point toward dwarven high grounds. Preview it on the map and follow it one regional leg at a time. |
| 5 | A leadership decision asks why the households should follow: council consent, an ancestral obligation, or provision through generosity. Each offers a conditional additional influence point. |
| 6–9 | The initial opportunity is active, and a report may point toward elven woodland. Actual roaming bands determine when meetings occur. Goblins can begin a raid from turn 7 when close enough. |
| 8 onward | Peaceful peoples you have met can offer a voluntary supply, woodland or truce promise. Meet their band to agree the terms. |
| 10 | Choose a **Stores Keeper**, **Pathfinder** or **Peace Speaker** as a second adviser. The First Adviser remains. |

Surplus decisions can arise between these milestones when actual gathering creates enough spare food. A pending decision waits while the player inspects the map; it must be answered before further orders or turns. Click an option once to commit. There is no Confirm button.

## Influence and supplies

**Gather** costs one influence and collects food, wood and any available mineral salt from the current region. Local productivity, depletion, remembered land, learned habitat skills, active opportunities and relationships can affect the result. Salt requires an actual source in the region. There are no separate wood or salt orders and no Make camp order in guided play.

**Move** costs one influence and moves the main band to the nearest reachable land entrance of a neighboring region. It reveals the surrounding land and creates a regional memory. Moving imposes no additional food charge in this experiment. The base income remains one influence per turn; leadership and connected daughter bands can raise it.

Food supplies the prototype's dietary sodium automatically. Running out of collected salt no longer causes a separate salt-deficiency penalty in upgraded guided stories. Mineral salt is available for curing food and later exchange; the currently exposed neighbor gifts transfer food. This does not change the salt-consumption rules of older full-mode stories.

An actual surplus can be kept fresh, smoked with wood, cured with salt, or partly shared with nearby known neighbors. Preservation reclassifies a portion of the existing food reserve; it does not create a second stockpile or duplicate food. Smoking and salting are alternative methods. Preserved food spoils more slowly, and processing has a displayed cost and loss. These are game quantities, not nutritional requirements or historical calendars.

## Memory, names and changing opportunities

Each visited region remembers visits, gathering turns, its original recorded name and a current local name. Initial names use the people's own geographic vocabulary or animals actually observed at arrival. Repeated use can turn a provisional label into a familiar meeting-place name and eventually a hearthland name. Names learned from another people keep their spelling and recorded origin; affectionate local meanings can develop without erasing provenance.

Local familiarity adds up to 18% to gathering. Habitat experience travels with the people and adds up to 12% in similar country. The founding habitat begins with a small 2% imprint. Repeated work in the same turn cannot manufacture repeated learning. These represent shared group knowledge; individual teachers, deaths of skill carriers and specialist crafting are not simulated here.

Opportunities include river fish, exposed shellfish, nuts, berries, warm-forest fruit, edible insect emergences, wetland roots and reports of real grazing herds. Climate and terrain select plausible cases. They last a few abstract turns and can recur, encouraging returns. A reported herd may move before arrival; its food opportunity also reflects the plant growth at its feeding grounds. Wildlife follows nearby opportunities through ordinary adjacent movement, without teleporting.

Reports distinguish local rumor from a visited place. A rumor does not reveal hidden terrain, exact unseen animal populations or an entire foreign atlas. Aged paper, faint frontier markings and dense distant haze continue to frame the map.

## Contact and the first tribe

Another band has its own language, map, population and supplies. At first contact, offer food, exchange route knowledge, or ask it to keep its distance. Later exchanges require meeting distance and influence. Shared ground can support cooperative gathering; exclusion reduces relations and leaves a recorded grievance. A neighbor can repay past help only while nearby and with food to spare. These are limited early diplomatic interactions; conquest and a general treaty system are future work.

From turn 12, an observed game herd can produce a hunting decision. A hunt spends influence, can fail, and removes real animals when successful. A large catch can produce the preservation decision. Hunting is contextual rather than another permanent opening toolbar button.

From turn 14, a sufficiently numerous and supplied band can consider a daughter band. At most three living, connected daughter bands are offered in this prototype. They receive a share of people and supplies and forage independently. The player keeps direct control of the main band. Guiding a daughter to gather, explore or return costs one, two or three influence as distance and separation increase. Reuniting on the main band's hex restores contact. Long separation can produce a related independent people; it does not automatically declare war. A surviving connected daughter can succeed a lost main band.

## Map controls and narration

The map starts at zoom **14**, centered on the main band. Pan and scroll remain available after the introduction. **Move** opens a compact left drawer beside numbered map arrival pins. Hover a row or pin to preview the route: known segments use solid ink and unknown segments use dashes. Click or press its number to set out: the tribe walks one hex now and one more each turn until it arrives. Cancel restores the previous camera and zoom. Up/Down previews destinations and Enter travels along the preview.

| Control | Available from | Action |
| --- | --- | --- |
| Space | Turn 1 | End turn; a pending decision must be answered first |
| Voice / V | Turn 1 | Mute or unmute narration; preference persists |
| F | Turn 2 | Gather for one influence |
| M | Turn 2 | Preview neighboring regional destinations |
| Ctrl+S / Ctrl+O | Turn 2 | Save / load a story |
| C | Turn 3 | Open counsel or return to a pending decision |
| 1–9 / numpad | Numbered choices | Choose the matching destination or decision immediately |
| P | Turn 1 | Turn autoplay on or off, including during a battle |
| R | Turn 3 | Open the latest turn summary and report archive |
| Escape / Inspect map | During a decision | Inspect the world with the decision still pending |

Animal counters remain compact. Click one, or a shared stack badge, for actual observations without spending influence. Details about resources, memory, authority, neighbors and households live in contextual sheets rather than additional permanent status bars.

The First Adviser reports actual food and population changes, sightings, ecological reports and new decisions. Routine receipts remain concise. The selected second adviser gives useful but biased counsel and reacts to decisions; approval does not force a policy or spend influence.

Routine reports now stack as compact cards on the right. Their highlight fades after three seconds over two seconds; dismissing a card keeps it in the archive. Click a card for the full receipt. Reports offers one summary per turn and All reports for individual actions. Autoplay plays the story in a chosen style until you turn it off. See [Autoplay and reports](GOVERNANCE_REPORTS.md).

Voice is on by default and can be toggled from the first introduction. The First Adviser uses a synthetic Northern British male voice with measured delivery. Two opening recordings are embedded; live reports use local Piper when installed, with Windows speech as fallback. Closing counsel or issuing an order stops its narration. No real person's or fictional character's voice was cloned, and dialogue is not sent to a speech service. See [voice setup and licenses](../src/Clio.Desktop/Assets/Advisers/Voice/README.md).

The optional `tools/prepare-adviser-voice.ps1` setup downloads approximately 97 MB into `build/narration/runtime`; a subsequent build copies the runtime into `build/foragers-38/voice`. Keep that folder beside the application for the same offline narration.

## Saved stories and scope

The `CLIO-STORY-16` header records Guided versus Legacy opening. Original commands replay before explicit upgrades. `enable-guided-wildlife` enables roaming animals; `enable-guided-foragers` then initializes this land-memory, social and preservation experiment. New guided stories record the upgrades. Loading an older guided story replays its earlier economy before adding the new rules for future turns. Loading a full-mode story does not convert it into guided play, and loading never overwrites the source save.

Choices and social guidance are recorded alongside ordinary orders: `guided-choice:<decision>:<option>`, `guided-neighbor:<action>` and `guided-direct:<band>:<order>`. Seeded state is reconstructed by replay. Applications predating these commands cannot read a story containing them even though the header remains V16.

This is an experimental nonagricultural arc. It does not impose a band–tribe–chiefdom–state ladder, introduce agriculture, or replace the full-mode combat and household systems. Numbers and timings remain prototype tuning. Compilation status is recorded in [Validation](VALIDATION.md); tests, screenshot renders and automated playthroughs remain paused at the user's request.
