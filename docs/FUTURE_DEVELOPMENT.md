# Clio — consolidated future development notes


## Agricultural Revolution direction — September 14, 2026

Michael has now explicitly requested implementation and repeated playability comparisons of the Agricultural Revolution. This supersedes the earlier agricultural deferral below. Big History and *Guns, Germs, and Steel* are requested influences: collective learning, energy and food production, geographical opportunities, diffusion, and the dependencies created by staying near an investment. Preserve several viable mobile, mixed and resident paths; do not convert cultivation into an automatic polity rank.

**Implemented and evaluated in harvest-49:** tending useful wild stands, seasonal mixed plots and more demanding fields share one optional regional system. Delayed crops, bounded local food and dry fuel, automatic household draws, standing replanting, map markers and return routes now work. Synthetic comparisons and 27 bounded recorded campaigns informed the final governor collection/return/resow fixes. They did not establish universal balance. [Cultivation guide](AGRICULTURE.md), [comparison results](AGRICULTURE_EXPERIMENTS.md), [historical influences](AGRICULTURE_RESEARCH.md).

**Implemented and evaluated in learning-50:** an observed harvest can lead to an explicitly opened, one-time choice between a portable habitat lesson, more capacity at its original local store, or real food/knowledge sharing with a nearby peaceful people. The report is postponable and never a mandatory tier. Six short actual branch comparisons, 57 focused core assertions, 104 UI checks/eight renders and one exact unchanged-V22 compatibility pair support this bounded implementation. Teaching has a modest future saving; unused store space is not immediate income; successful sharing in the UI tests used an explicit contact fixture because neither natural early checkpoint qualified. [Harvest-learning results and limits](HARVEST_LEARNING_EXPERIMENTS.md). The [prior proposal](AGRICULTURE_NEXT_ITERATION.md) is now an implementation record, with its blocking three-turn cooldown deliberately removed.

Later work should grow from those results: test when larger local stores become useful, how remembered habitat lessons affect deliberate migration, whether dependable surpluses support communal obligations, and how failed harvests expose dependence. The existing skill exchange does not make NPC bands cultivate their own plots; independent farming and wider diffusion remain future work. Disease, metalworking, conquest administration and large nomadic states remain separate systems. Do not introduce them as automatic rewards or penalties for the first crop. Older proposals below retain their historical scope.

## Fantasy woodland direction — September 14, 2026

**Update in journeys-48:** public regional rumors and local visits now connect the map to fantasy contacts. Three voluntary promises turn dwarf supply exchange, elven woodland stewardship and goblin truces into timed goals with fixed destinations, partial delivery, bounded rewards and consequences. Accepted promises are visible through one compact reminder and a ledger. See [Journeys and promises](JOURNEYS_AND_PROMISES.md). Future tasks should depend on actual scarcity, danger and relationship memory, rather than multiplying generic errands; consider a second promise only after evaluating how these three play.

**Next tuning pass, after playing journeys-48:**

- Check whether the turn-4 and turn-6 reports lead naturally to a meeting without making a reported homeland feel like a guaranteed unit location. Dwarves and elves can move away; arrival should still be useful through knowledge and remembered land.
- Compare keeping a promise with simply gathering or exploring. The reward should repay a meaningful choice, not make acceptance automatic. Keep promises optional, and continue showing costs and consequences before acceptance.
- Consider a later consequence of an honored promise: dwarves remembering a supplier during a shortage, elves sharing knowledge of a seasonal opportunity, or goblins disagreeing over whether to preserve a profitable peace. Reuse the existing chapter and memory systems; do not add these as unconditional repeatable reward tasks.
- Observe whether autoplay spends influence well now that travel takes several turns. The five 30-turn autoplay audits ended with 34–44 influence unspent. Autoplay honors accepted promises but never accepts one itself; retain that boundary until play shows a clear reason to change it.
- Watch dense woodland at ordinary play zoom for obscured people and destinations. Prefer local clearance around important counters to reducing the meaningful range of forest density across the map.

The three default-seed 30-turn audits establish bounded survival and usable orders, not long-run balance. Only the Pathfinder audit met all three peoples. Route searches use a bounded 32-entry cache and the map caches the selected known path; promises are bounded by the three initial partners with at most two active. Profile a larger campaign before expanding these systems to many peoples or claiming a frame-rate result.

**Update in kindreds-47:** the first implementation of deeper exchanges, common-enemy cooperation, independent NPC conflict and lasting grievances is now playable. Twenty-seven branching chapters cover friendly, neutral and hostile paths for each people; six pair relationships allow alliances, truces, peace and war. Each people's fall has survivor/aftermath choices. See [Fantasy story arcs](FANTASY_STORY_ARCS.md). Regional ownership, settlement conquest, a general treaty editor and leadership succession remain future work.

Implemented in `woodland-46`: continuous woodland density linked to wood yields; varied simple ink tree symbols; three starting neighboring peoples replacing the human NPC in new guided stories. Dwarves favor hills/mountains, elves favor dense woodland, and goblin raiders pursue the player and introduce actual tactical combat. The ecological resource and social-memory systems remain shared with the foraging prototype. Older saves keep their original people and yields.

Future elaboration: distinctive forest names such as an elven heartwood through the existing cultural place-name system; deeper dwarven and elven exchanges; ecological competition and alliances; persistent raid grievances and longer-term goblin societies. These are not additional mechanics in this release. Preserve sparse controls and readable counters even in densely drawn woodland; density should communicate useful abundance rather than decorative noise.

## September 14 direction and implementation status

Michael's spoken design response establishes a first ten-turn nonagricultural arc. **Implemented in the foragers-38 guided experiment:** regional familiarity and evolving native names with original/shared provenance; portable habitat knowledge inherited by daughter bands; recurring climate-appropriate food opportunities; one nearby independent people drawn toward the opening opportunity; surplus preservation using wood or salt; food gifts, map exchange, hospitality and a small grievance memory; conditional leadership influence; a turn-10 choice of three biased advisers; and later autonomous daughters guided with increasingly expensive influence as contact weakens. Exact rules are in [First ten turns](FIRST_TEN_TURNS.md) and [Guided opening](GUIDED_OPENING.md). Existing full-mode rules remain separate.

Dietary sodium is now abstracted into food in upgraded guided stories. Collected salt is useful for curing; smoking with wood is an alternative. Preservation protects a subset of existing food after processing loss. Older notes below about universal salt consumption and separate resource orders describe earlier prototypes, not this guided economy.

**Accepted direction, still to deepen:**

- **Memory and names:** develop culturally meaningful names through wildlife encounters, repeated journeys and significant events. Current familiar/hearth names are a first progression. Preserve borrowed names, independent naming and attestations.
- **Living ecology:** let abundance attract several independent peoples and create cooperation or competition. Current pulses and one opening neighbor are a bounded prototype, not a complete ecological web.
- **Knowledge and technology:** extend shared habitat skills with teaching, contact and knowledge continuity. Keep tools within a culture/knowledge system; avoid item crafting and maintenance chores unless later deliberately requested.
- **Reciprocity and access:** expand food gifts and shared grounds into passage, refuge, joint hunts and useful exchange. Assistance must depend on real supplies. Current reciprocal relief is limited to the initial neighbor; diplomacy among all successors remains future work.
- **Grievances and conflict:** preserve memories of raids, broken promises, exclusion and generosity. Distinguish battlefield victory, costly victory, occupation, submission and durable integration. Winning one battle must not erase culture or settle every grievance. Guided conquest and war diplomacy are not implemented.
- **Leadership:** renegotiate customs through crises and obligations. The three initial choices and tendencies are a first experiment, not a complete civic tree or universal theory of rule.
- **Political scale:** retain direct control of a main band while influence guides autonomous groups. Develop duties, assemblies, confederacies, chiefs and nested authority as alternative arrangements. Chiefdom is not mandatory promotion; a mobile society is not unfinished sedentism.
- **Advisers:** deepen competing arguments, selection/replacement and developing relationships. Stores Keeper, Pathfinder and Peace Speaker advise from interests; the player may disagree. Keep role labels and consequences readable before refining flavor.
- **Success:** value reliable access, partners, cultural continuity and recoverable setbacks alongside population. Losing a leader or a band need not end a people's history.
- **Performance:** retain group and regional state, bounded recent reports and cached geography. Profile before sacrificing flavor. Current structural costs are documented in [First ten turns](FIRST_TEN_TURNS.md); no frame-rate measurement is claimed.

**Earlier deferral, partly superseded:** agriculture and mixed cultivation are now authorized by the September 14 request above. Disease, conquest administration and large nomadic states remain later work. Historical Mongol-style polities are a comparison dependent on pastoralism, transport and political institutions, not a hunter-gatherer technology unlock. Preserve mobile and mixed economies as viable futures.

Older sections retain historical research and earlier proposals. The scoped implementation record above supersedes their status where guided rules have since changed.

## Livestock prototype and later questions

The current [livestock prototype](LIVESTOCK.md) adds cattle and goat milk proportional to herd population, deliberate slaughter for meat, and hunting-only dog support. Deer remain wild under Clio's rules. Milk and meat share the food reserve, with source receipts for readability.

Defer pasture and carrying capacity, seasonal milk or birth cycles, disease, milk tolerance, preservation, hides and wool until their individual effects are discussed. Do not add them automatically with this prototype. Domestic animals should not make farming, permanent settlement or hereditary authority inevitable.


## Direction recorded from Michael

Deepen the early game around the needs and choices of real early humans. Give nonagricultural peoples substantial histories and several ways to organize beyond the current tribe. Eventually return to the roots of civilization, the attraction and dependence of sedentism, agriculture, and the large historical questions associated with *Guns, Germs, and Steel*. Park that Agricultural Revolution work here for now.

Retain turn iterations without years. Keep the map readable: avoid adding more permanent hex symbols or compulsory survival chores. Advisers should argue from distinct interests, explain consequences, and leave the decision to the player.

Introduce resources one at a time. Food and salt remain the essential supplies; add a new resource only when its benefits and choices are understandable. Use plain adviser roles and clear consequences first. Personal names and further flavor can come later.

## Wood: first slice and later possibilities

**Implemented in wood-27:** carried wood, one-action gathering, automatically supplied fire and a wood cost for camps. Fuel reduces food upkeep by 10% with the result rounded up and prevents cold-exposure deaths for that turn. Fuel demand is `max(1, population × 0.04)` per turn; living bands receive six turns of fuel when wood is introduced. A camp costs one action, 30 food and 10 wood. These numbers are prototype choices, not historical measurements. The [wood account](WOOD.md) describes the current limits.

Historical anchors: cooking changes how people can use food, and wooden spears are part of the archaeological record. [Smithsonian: Tools & Food](https://humanorigins.si.edu/human-characteristics/tools-food). Hearths and shelters also support eating and social life. [Smithsonian: Hearths & Shelters](https://humanorigins.si.edu/evidence/behavior/hearths-shelters). Worked logs from Kalambo Falls show structural use of wood at least 476,000 years ago. [Barham and colleagues, Nature (2023)](https://www.nature.com/articles/s41586-023-06557-9).

Later possibilities, **not implemented**:

- **Tools and spear shafts:** invest wood and work in equipment that improves gathering or hunting. Decide first how maintenance, breakage and lost gear affect the benefit. Do not give every weapon the same effect merely because it contains wood.
- **Larger structures:** frames, raised floors, storage supports and shared shelters could improve a returning camp. Construction should require work and a reason to stay or return. A large structure must not automatically imply farming, hereditary chiefs or a state.
- **Boats:** watercraft could provide access to fishing and new routes. Choose a specific craft and environment before assigning wood costs or river-crossing benefits; suitable timber, construction skill and repair should matter. The historical sources above do not establish a date for boats.
- **Fuel access and recovery:** only if the current system proves worth deepening, consider local deadwood, longer collection journeys and woodland recovery. Avoid another permanent map-marker layer or compulsory action every turn.

Keep these extensions separate. Add and discuss one effect at a time; do not bundle tools, boats, construction chains and new resources into the first wood release.

## Historical framing

Foraging includes fishing, shellfish collection and plant gathering as well as hunting. Recent foraging peoples are diverse societies with their own histories; they cannot be treated as unchanged examples of the distant past. Use archaeology and carefully bounded comparisons together. [HRAF research synthesis](https://hraf.yale.edu/ehc/summaries/hunter-gatherers).

Track settlement permanence, food production, political authority, social rank and geographic reach separately. Large settlements, collective construction and durable authority should each require their own explanation. A farming unlock must not automatically create chiefs, cities or a state.

Four useful comparative anchors:

| Evidence | What it establishes | Possible Clio use |
| --- | --- | --- |
| [Northern Japanese Jomon sites](https://whc.unesco.org/en/list/1632/) | Long-lived sedentary hunter-fisher-gatherer settlements and substantial ritual places before an agrarian way of life. | Returning villages supported by aquatic resources and nut-bearing woodland. |
| [Northwest Coast peoples, Smithsonian NMAI](https://americanindian.si.edu/exhibitions/infinityofnations/northwest-coast.html) | Maritime exchange, social ranking, and chiefly generosity expressed through feasts. | Houses competing through hosting, access and reputation. Preserve cultural specificity rather than copying a ceremony as a generic bonus. |
| [Calusa research, Florida Museum](https://www.floridamuseum.ufl.edu/science/watercourts-stored-live-fish-fueling-floridas-calusa/) | Fishing supported regional power, tribute, specialists and major construction. Watercourts are interpreted as short-term fish holding before use or preservation. | A substantial fishing economy can support political scale without cereal fields. This later case is a comparison, not an Ice Age template. |
| [Poverty Point research, Washington University](https://source.washu.edu/2021/09/new-evidence-supports-idea-that-americas-first-civilization-was-made-up-of-sophisticated-engineers/) | Hunter-gatherers coordinated sophisticated monumental earthworks. | Large gatherings and shared projects without assuming hereditary rulers. Monument size alone does not identify the government. |

## Tribe, chiefdom and paramount chiefdom

In older comparative typologies, a chiefdom differs through enduring political office, recognized authority and succession rules. A paramount chief can stand above subordinate chiefs. These describe arrangements of power, not fixed population brackets. [Davenport's historical account, Penn Museum](https://www.penn.museum/sites/expedition/states-chiefdoms-and-tribes/).

The term tribe also identifies peoples with very different institutions and scales, and its use as a universal evolutionary stage is contested. Shared peoplehood must remain distinct from government. [Sneath, Open Encyclopedia of Anthropology](https://www.anthroencyclopedia.com/entry/tribe).

Proposed game vocabulary:

| Arrangement | What would change in play |
| --- | --- |
| Connected bands / current tribe | Households maintain relationships, knowledge and a recognized meeting place. |
| Assembly or confederacy | Several communities accept limited common obligations while retaining local command. Councils negotiate access, relief and defense. |
| Chiefdom | A continuing office has accepted rights and duties across communities: allocating access, arbitrating disputes, calling contributions, maintaining reserves or organizing defense. Succession matters. |
| Paramount chiefdom | Local chiefs mediate obligations to a senior chief. The player deals with subordinate authorities and their commitments rather than ordering every household. |

A confederacy is a viable alternative, not a failed chiefdom. A charismatic hunt leader need not hold permanent civil authority. Chieftainship can consolidate, fragment or lose powers. Calling a figure a chief must not grant an institution that has never been established. "Paramount" is not a universally separate historical stage, though it can be a useful game label for nested chiefly authority.

Keep peoplehood, language, government and membership separate. Zholhen identity could span several governments; one government could include communities with different speech and ancestry. Joining a league must not silently annex its members or erase their names.

## Nonagricultural arcs to develop

### 1. A dependable circuit

Turn exploration into a remembered pattern of viable places: fresh water, shelter, fuel, gathering patches, fish runs, game crossings and tool material. A place matters because of what it supplies and when it can support a return. Foresee changing availability through conditions measured in turns, without restoring a year calendar.

Choices: range farther, let ground recover, maintain a return camp, prepare a cache, or negotiate passage through another people's customary ground. A powerful mobile community might possess few permanent structures but many reliable routes and hosts. Its failure pressure is the loss of alternatives, not simply insufficient territorial area.

Builds on proposed P01/P05/P07–P10. Basic competence exists at founding; new practices improve reliability rather than making the starting people ignorant of fire or shelter.

### 2. The hearth that makes journeys possible

Make care, repair and teaching visible parts of subsistence. An injured hunter, a knowledgeable elder, children and carers affect how much work a group can undertake and which skills it retains. Use household cohorts or a few named skill carriers, not a mandatory simulation of every individual.

Choices: carry an injured household, provision a protected return camp, take a skilled guide on a risky journey, or train another carrier. Hospitality can rescue a group and create a lasting relationship. Hearths, cooking, shelter and extended care are grounded in human-origins evidence; the exact costs and cohort system are game proposals. [Smithsonian Human Origins](https://humanorigins.si.edu/evidence/behavior/hearths-shelters).

### 3. Abundance that must be organized

A fish run or productive woodland offers more than one band can process immediately. Boats, nets, drying racks, smokehouses, containers and protected stores let people use that opportunity. Labor, fuel, repair and transport limit the benefit. Rivers gain an economic role as well as their current movement cost.

Choices: invest in a landing, invite other bands to help, control access, share the catch, or remain mobile. The attraction of staying develops before crop cultivation. A disrupted run, exhausted fuel supply or contested landing exposes dependence on the site.

Builds on P16/P17/P21–P24. Research plant tending, burning and fish management in specific settings; a sharp untouched-wilderness/farming binary would hide important intermediate practices.

### 4. The first great gathering

Independent relatives and neighbors meet at a known place for exchange, hospitality, teaching, ritual and dispute settlement. Hosting costs actual supplies. Visitors must travel and have reasons to attend. Successful gatherings can establish a recurring assembly without everyone accepting one ruler.

Choices: preserve food for a lean period or host generously; include a rival; share an uncommon technique; negotiate refuge or return rights. Kinship can grow through household affiliation, adoption and voluntary relationships as well as shared descent. Avoid a genetic-purity meter or treating people as transferable commodities.

A study of two contemporary hunter-gatherer groups connects multilevel social organization with food-sharing and cooperative partners. This supports examining networks as a survival resource, without prescribing one universal prehistoric institution. [Dyble and colleagues, research manuscript](https://discovery.ucl.ac.uk/id/eprint/1506404/).

### 5. Roads, gifts and indispensable neighbors

Useful stone, cordage, containers, boats, prepared foods and salt can make another people's work valuable. Start with explicit exchanges and guest teaching; prices, currency and market simulation can wait. Spoken place names, remembered routes and teacher provenance make exchange part of Clio's cultural history.

Choices: give supplies now for future refuge, escort a visitor, share a scarce tool material, or demand payment for a crossing. Promises create expectations and grievances; mere proximity creates neither a treaty nor a shared inventory. A seceded daughter can become a valued partner while remaining politically independent.

Builds on P03/P04/P08/P25–P27. Reciprocal aid should buffer different local failures; a drought affecting every partner tests the whole network.

### 6. Whose authority survives the crisis?

A shared work, feud, raid, failed harvest of wild food or refuge crisis gives someone a reason to coordinate several communities. Authority can remain temporary, be limited by an assembly, or become an enduring office. A storekeeper may gain followers through dependable relief; a war leader through protection; a ritual host through participation and legitimacy.

Choices: renew the leader's mandate, bind it to duties, recognize succession, refuse a contribution, arbitrate a grievance, or leave. Contributions, inheritance and coercion should have different consequences. Do not award permanent obedience simply for building a store or winning a fight.

At paramount scale, local chiefs retain households, interests and bargaining power. Mobilization needs local compliance and real routes. A failed succession or failure to protect members can break regional authority while communities survive. Success includes a resilient league as well as a powerful chiefdom.

## Recommended first playable arc: a gathering after separation

Build a small chain around the peoples that current play already produces:

1. A known, peaceful splinter polity can receive a rendezvous proposal at a mutually known, reachable place.
2. Each party decides whether attendance is worth the travel and supplies. Movement and encounters still obey normal rules.
3. At the meeting, permit one explicit food or salt transfer and one return-visit commitment. Show the actual donor cost, recipient gain and agreed date in turns.
4. Record fulfillment, refusal, inability and a missed meeting separately. A successful relationship preserves local command and language.
5. Later, extend repeated useful cooperation into access rights, guest teaching, a shared project and an assembly. Requirements should reflect fulfilled work and consent, not a generic research bar.

The historical mechanism being explored is cooperation that makes a larger network worth maintaining. The first implementation now covers paid invitations, ordinary travel, an explicit donation, a return window and recorded outcomes. Its concrete rules are in [Gatherings](GATHERINGS.md). Access rights, teaching, shared projects, assemblies and political promotion remain proposals.

Illustrative adviser disagreement over hosting after a poor run:

- **Sula:** keep a minimum reserve before inviting more mouths.
- **Tavo:** use the gathering to secure the crossing and learn who will help defend it.
- **Yara:** invite the skilled visitors; their knowledge may be worth more than the feast.
- **Lian:** honor the invitation, or our former households may stop seeing us as dependable kin.

Each position should name a real cost or opportunity. The advisers cannot invent a treaty, hidden threat or benefit merely to create an argument.

## Deferred Agricultural Revolution and roots of civilization

Preserve these questions for a later design pass. This section does not authorize agricultural implementation now.

- **The attraction of staying:** reliable local abundance, heavy stores, houses, landing places, managed stands, burials, ritual and social obligations can encourage return or permanence.
- **The dependence of staying:** more residents, immovable investment, depleted nearby alternatives and access disputes can raise the cost of departure. Treat the "trap of sedentism" as an emerging situation, not an inevitable punishment. Plan for partial departure, abandonment, mixed residence and renewed mobility.
- **Agriculture as several commitments:** plant tending, harvesting wild stands, seed selection, sowing, soil/water work and staple dependence should be distinguishable. Allow learning through contact and repeated trials. Domestication is a process rather than one discovery button.
- **Labor and demography:** distinguish additional residents from immediately productive workers. Compare dependable yield, total work, care burdens, dietary variety, risk and household bargaining rather than raw food output alone.
- **Stored surplus and power:** who contributes, guards, distributes and inherits the reserve? Does a feast create prestige, an obligation, a tax precedent, a dispute or none of those? Collective storage need not automatically become elite ownership.
- **Crowding, animals and disease:** design specific transmission routes, environmental conditions and susceptibility. Do not encode a universal farming disease penalty or effortless, permanent "civilization immunity." Detailed epidemiology requires its own research.
- **Uneven opportunities and diffusion:** suitable species, habitats, routes, barriers and communication can influence which practices spread. Geography creates opportunities and constraints while institutions and choices determine their use.
- **States as a further question:** taxation, accounting, enforcement, captivity, administrative specialization and resistance need explicit institutions. Do not equate agriculture, a chiefdom and a state.
- **Nonfarmers remain part of the story:** mobile, fishing, gathering and later herding peoples can exchange, compete, intermarry, resist incorporation or join mixed systems. Pastoralism is a later food-producing path dependent on domestic herds; it is not synonymous with foraging.

Research lenses to revisit, not mechanics accepted on authority:

- Jared Diamond's *Guns, Germs, and Steel*: suitable domesticates, geography, diffusion and uneven historical trajectories. [Author's account](https://jareddiamond.org/Jared_Diamond/Guns%2C_Germs%2C_and_Steel.html).
- James C. Scott's *Against the Grain*: early agrarian states, staple dependence, mobility, extraction and the costs of incorporation. [Yale University Press synopsis](https://yalebooks.yale.edu/book/9780300231687/against-the-grain/).
- Compare those broad arguments with regional archaeology and counterexamples, including settled nonfarmers and large collective projects. These notes draw on the linked summaries; they do not claim a complete reading or scholarly assessment of either book.

## Boundaries to settle before implementation

1. **Food accounting:** current UI describes food reserves carried by each band; the larger design proposes distinct carried and stored goods. Define the relationship before adding preservation, caches and transfers. Preserve conservation and make transport explicit.
2. **Nutrition and salt:** retain salt as a strategic resource, but research dietary sodium versus separately collected salt before claiming that every foraging community must replenish mineral stores. Explore preservation and exchange uses. Current shortage timings are game tuning, not human physiological measurements.
3. **Labor:** the current two-actions-per-band model must not let repeated splitting manufacture effective workers. Favor recurring arrangements, delegation and exception alerts over more mandatory clicks.
4. **Contact and politics:** current reunion/secession deadlines are a prototype. Future contact can involve several bands, shared meeting places and fulfilled obligations, while authority and cultural difference develop separately. A messenger must not magically transport food or erase grievances.
5. **Timing and language:** continue undated turns. Ecological pulses can be forecast without a year calendar. New political agreements should neither merge languages nor erase independent names; longer-term divergence needs contact history.
6. **Map load:** sites, resources, units and obligations should appear contextually. Put cumulative needs and labor in Economy, agreements and regional authority in Diplomacy, carriers and practices in Culture, and exceptions in adviser cards.
7. **Scale and success:** advance from directly guiding a few bands to choosing duties, projects and negotiated contributions. Measure reliable access, partners, knowledge continuity, resilience and political reach alongside population. Large political entities can fragment without erasing their peoples' histories.
