# Cultivation in Clio

`learning-50` retains the optional cultivation introduced in `harvest-49` and adds a voluntary discussion about what an observed harvest can leave behind. After the first adviser and leadership lessons, from turn 12, the households can discuss helping useful plants return. The discussion may wait behind an unresolved encounter or earlier lesson. Choose a card or its number immediately; there is no Confirm step. Keeping the mobile gathering economy is an equally available choice.

## Three ways to work with the land

| Practice | First investment | Crop cycle | Care and travel |
|---|---|---|---|
| Tend wild stands | 1 influence, 4 wood, roughly one-fifth of a turn's food | 4 turns | No attended turns required; longest collection window. Ordinary gathering retains 98% of its output while plants grow. |
| Seasonal mixed plots | 1 influence, 9 wood, roughly half a turn's food | 4 turns | One attended turn supplies full care. Ordinary gathering retains 90% while crops grow. |
| Stay with the fields | 1 influence, 18 wood, roughly one turn's food | 5 turns | Three attended turns supply full care. Ordinary gathering retains 72% while crops grow. |

The game quotes the actual price and expected food before choosing. Population, terrain, moisture, season, learned practice and care affect the result. A forecast is not guaranteed income. These numbers are game abstractions, not historical measurements.

Starting a practice reserves seed food and builds a small local store. It never creates an instant harvest or turns the band into a different political rank. Ordinary Gather remains useful for food, wood and available salt. Fields have higher gross yields, but absence, fuel, storage and spoilage can erase that advantage.

## Local food, simple orders

A crop ripens into its own regional store after the night's household accounting. Food and harvested dry fuel remain on that land. The next turn's household meals can use them while the band is there; a remote harvest never appears in the travelling band's packs.

While present, households automatically draw enough available local food and fuel to bring their portable reserves up to two turns before the night's accounts. This costs no influence. **Collect** fills additional carrying room before a journey. Ordinary **Gather** also collects a local harvest and reports it separately from wild food. Full packs leave the remainder in the local store.

A running practice plants another cycle while the household is there, its local food store is below 35% capacity, and seed and fuel can be spared. It uses local supplies first, then portable supplies above a two-turn reserve. It does not charge another influence point or require another planting click. Pausing stops future planting; the existing crop continues. Abandoning removes that site and its local reserves but preserves the people's learned experience.

Harvested stalks and prunings enter the existing wood resource as a small dry-fuel allowance. This keeps the game at three resources; it is not a claim that crop residues are interchangeable with construction timber in real life.

Each site has a finite local food and wood capacity. Its original investment sizes that store; it does not silently expand when population grows. Portable storage still grows under the existing size and knowledge rules. Food has a collection window, followed by 20% local spoilage per turn. Mixing a new crop with older stored food does not refresh the old food's age.

## Finding and managing crops

After the discussion, **Supplies → Farming** or **People & land → Farming** opens the compact sheet. It shows the local store, expected harvest, replanting costs, pause/resume and a return route. There can be at most three cultivated places, one per region. A small ink field symbol on explored land opens the same record. It avoids unit counters where possible and stays absent from unknown ground.

The first harvest has an adviser report, with a direct map link when there is one plot. Routine harvests and withdrawals remain in the existing report archive instead of generating repeated spoken interruptions. Reading a sheet or previewing a return route costs nothing. Travel still follows the ordinary regional journey rules.

An accepted woodland-rest promise blocks new cultivation and replanting there. An actively growing or running practice also prevents promising those same woods an untouched rest. These restrictions concern an actual promise and place, not automatic hostility from a people's identity.

## Autoplay

Autoplay previews its cultivation choice for three seconds. Exploratory and Aggressive styles favor tending; Balanced, Defensive and Diplomatic favor mixed plots when reserves permit. A hungry household defers the investment. Autoplay does not start additional sites or switch an established practice on its own.

It collects accessible local crops before spending influence on gathering, returns for a useful harvest that fits its packs, and gives committed mixed plots or fields time to replant before discretionary travel. Urgent supplies and already accepted promises can still take precedence. Press P to take control at any time.

## What a harvest leaves behind: learning-50

From **turn 16**, the first successful harvest you actually observe can offer **What the harvest leaves** in Farming and its report. A distant crop ripening is not enough: return and observe or collect it. The discussion never opens itself. Click its entry when ready; opening costs nothing and pauses governance. **Consider later** or **Esc** returns to the map without choosing or paying. Minor decisions do not impose a cooldown, though an existing mandatory decision or battle must be finished before opening. If no investment is affordable, ordinary play can continue.

Let `U` be the food upkeep quoted when this discussion opens. Choose one lasting investment, once:

| Choice | Exact quoted cost | Effect |
|---|---|---|
| **Teach the growers** | 1 influence + `ceil(0.25 × U)` food | Future sowings in the remembered habitat use 20% less seed, rounded up, and their harvests gain one collection turn. The lesson travels with the people. Existing crops, old stored-food age and unfamiliar habitats do not change. |
| **Improve the local store** | 1 influence + 12 wood | Add `2 × U` food capacity to the original site's local store. Be in that region; the site must still exist and cannot receive the upgrade twice. It creates no food or portable capacity, does not refresh old food, and is lost if the site is abandoned. Extra room helps only when the store fills. |
| **Share food and knowledge** | 1 influence + an exact quoted gift, normally `ceil(0.75 × U)` food | Transfer real food to one named, living, known peaceful band on the same or an adjacent hex. Gain +12 relations and one finite reciprocity credit. If the peoples' plant knowledge differs in this habitat, the less experienced gains one existing skill point, capped at six; equal knowledge grants no invented lesson. |

Teaching and sharing use the anchored local food first **only while you are in its region**, then carried food, while preserving two turns of accessible meals. Construction uses accessible local wood first, then packs, while preserving two turns of fuel. Receipts show the actual sources. The Farming sheet quotes the **next** sowing's seed cost for the current household and habitat; it does not refund an earlier crop.

The sharing quote is capped by food above the two-turn reserve and the recipient's real carrying room. It must be at least `max(10, ceil(0.25 × U))` food. A truce can qualify; war, death, distance or full recipient stores cannot. The named recipient and price stay fixed while the discussion is open, and selection revalidates them without substituting another people. Postpone and reopen to obtain a current quote. A remembered favor may produce later help only when need, surplus, peace and proximity permit; it promises no delivery, alliance or completed obligation.

Nothing makes this a compulsory next tier. A mobile household can skip cultivation entirely. A cultivating household can keep the report unopened, postpone it, or wait for a better contact or a fuller store. [Actual comparison, controlled sharing evidence and limits](HARVEST_LEARNING_EXPERIMENTS.md).

## Historical influences and scope

Big History suggests following energy and collective learning as new work supports new possibilities. *Guns, Germs, and Steel* suggests paying attention to geographical opportunities and the movement of useful knowledge. Clio treats these as design questions rather than an inevitable ladder from forager to farmer to state. [Research and sources](AGRICULTURE_RESEARCH.md).

The first comparisons tested three separate practices, a combined standing-work arrangement, and actual resident and travelling campaigns. They exposed collection chores, misleading governor reserve targets and wasted return journeys; those findings guided the implementation. [Experiment results and limits](AGRICULTURE_EXPERIMENTS.md).

New V23 guided stories record `enable-guided-harvest-legacy` at Turn 1. Existing V22 cultivation stories keep their original rules and do not gain harvest learning on load. V21 and older saves retain their previous economies. No cultivation or harvest-learning order is injected into an old save just because the newer desktop opens it.
