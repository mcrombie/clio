# Autoplay, reports and parchment — reports-43, autoplay-51

The guided opening keeps its single main band and influence rules. Turn 1 still has only End turn; turn 2 introduces Gather and Move.

Autoplay can follow public regional reports and visit observed bands. It pursues promises you have accepted, prioritizing deadlines and retaining at least two turns of food before a delivery. It avoids gathering in protected woodland where possible. It does not accept new promises for you. [Journeys and promises](JOURNEYS_AND_PROMISES.md).

## Numbered choices

The number row and numpad choose numbered destinations and event cards directly. Route numbers are consistent across pages and map pins. Up/Down previews a destination; Enter travels along that preview; Escape returns to the map. Choices never need a Confirm button. Held keys must be released before another choice, including a decision that opens immediately afterward. Disabled and hidden choices cannot be selected.

## Autoplay

`autoplay-51` replaces the Auto governance chooser with a single **Autoplay** toggle beside End turn. Click it or press **P** at any point from the first evening. While it is on, the computer rests through the first night, takes the influence lesson's order, gathers, travels, answers every decision, fights battles and ends turns. Nothing needs a click for the story to continue. Click **Autoplay on** or press **P** to take control. The key works on the map, on decision sheets and in battles, and the battle screen shows **Take control**.

The **▾** arrow on the right of the button opens a list of five playstyles, and the current style is written beneath the button. The choice applies at the next order, whether autoplay is running or not, and lasts for the session.

| Style | How it plays |
| --- | --- |
| Balanced (default) | Moderate stores, travel every few turns, ordinary trade and routes, retreats from a clearly losing battle |
| Aggressive | Lean stores, hunts readily, attacks peoples it is at war with when stronger, may declare war on a hostile weaker neighbor, never retreats |
| Defensive | Deep reserves, keeps households together, rarely travels, proposes truces, retreats early from battles |
| Exploratory | Enough food for the road, explores unfamiliar regions often, follows reports of other peoples |
| Diplomatic | Shares when reserves allow, proposes truces and alliances, prefers mediation and peace, retreats early from battles |

Every style issues the same recorded commands as the player. It spends only available influence, chooses only enabled responses, and reads only remembered land, reported opportunities and observed people. It never inspects hidden resources or accepts an optional promise. Ordinary orders are spaced 1.4 seconds apart and turn changes 2.4 seconds apart.

A new decision opens with the planned card outlined and a three-second countdown, so the event can be read. When the countdown ends, that exact displayed choice is recorded. If its availability or stated effect changes first, a new plan gets a fresh three seconds. Clicking another card or pressing its number chooses it instead, and autoplay continues. **Stop autoplay** on the decision sheet hands the decision back to you.

Autoplay waits, without turning off, while you look at something: Supplies, the menu, People & land, the Move drawer, Reports, an animal or neighbor card, the open playstyle list, a map drag, or a decision set aside with **Inspect map**. It resumes when that closes. A manual order while autoplay runs is recorded normally and restarts the pause before the computer's next order. A manual battle order turns autoplay off; closing a finished battle's result does not. Autoplay keeps running when Clio is in the background. Save, Load and New Story hold it while their dialog is open; saving keeps it on, and a loaded or new story starts under manual control. It turns itself off only when the story ends, the command record is full, an order is refused three times in a row, or a decision has no response it can choose.

## Travel one hex per turn

Every band has one movement point and may enter one hex per point each turn. This covers the player's band, daughter households and independent peoples, including their foraging, pursuit and return walks. A forced retreat after a fight is exempt. In the band rules, a second move, or an approach to a group on another hex, is refused until the next turn.

In the guided opening, **Move** and **People & reports** journeys still cost one influence per order. The order walks the first hex immediately. The rest of the route continues at the start of each turn until the tribe reaches the chosen entrance or approach. Intermediate hexes reveal land and can create contact, but give no food, influence or learning. A map note and a route line show the walk; solid ink covers remembered hexes and dashes lead on toward the destination. Another travel order redirects the walk for one influence. A band that has already stepped this turn and is not walking must wait for morning, and the route list says so. The arrival report comes with the morning that reaches the destination.

New stories record `enable-movement-points`. A loaded story records it at its current turn, so every earlier command replays exactly as before.

## Reports on the right

Routine gathering, journey and turn receipts become compact cards, newest first, with at most four visible. A new card is highlighted for three seconds, then its highlight fades over two seconds. The card remains available. Dismissing a card removes it from the stack, never from the archive. Lessons and important adviser warnings still open their full explanation.

Single-click a card to expand its short summary within the map stack; only one summary opens at a time. It shows resource changes, people, influence and abbreviated updates. Another single click collapses it. Double-click opens the complete receipt, retaining the original report target even when expansion rearranges the stack. Reports in the stack header, adviser footer or menu opens the latest turn summary; R is the shortcut. The page offers a turn archive and All reports for individual actions, including the current unfinished turn. Turn summaries combine the preceding turn's orders with the next morning's results. Older/Newer and PageUp/PageDown navigate the archive; long reports have their own reading pages. Escape returns to the map without advancing time.

The archive records actual before/after resources, population and influence, receipts, sightings and developments. Records are detached from the live game. Loading reconstructs them during the existing command replay, preserving the V18 save format and avoiding a second replay. A dismissed card remains readable under All reports.

## Region names

Known cultural region names are written directly on explored land in a restrained italic hand. Labels avoid units, opportunity markers, other names and the report column. Tiny or crowded regions wait for more space or a closer zoom. Unknown regions remain unnamed even when the development fog toggle is off.

## Darker paper

Map and panel colors now use aged tan, deeper ochre and muted olive washes with brown ink. Cached stains, foxing, fibers and haze are stronger. Interface surfaces, unit notes, rivers and relief share the warmer palette; no texture generation occurs during map painting.

The current build is `build/reports-43/Clio.exe`. The stable desktop launcher follows `build/current-build.txt`. Validation and its limits are recorded in [Validation](VALIDATION.md).
