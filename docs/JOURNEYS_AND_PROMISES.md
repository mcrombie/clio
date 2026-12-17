# Journeys and promises — journeys-48

This iteration gives the four peoples' stories places to go and obligations to remember. It adds no new resource or crafting screen. The opening stays small: Gather, Move and End turn.

## Following a report

Move now contains **Regions** and **People & reports**. Both are map previews, and they remain available when influence is exhausted. Travel still costs one influence. Number keys choose the visible numbered destination; arrows preview, Enter travels, Tab changes the list and Escape returns to the map.

On turn 4, travellers may report dwarven high grounds. On turn 6, another report may point toward elven woodland. These identify a broad home region, never a hidden band's current position. Each journey travels one regional leg. Within the reported region, further searching reveals ordinary ground; a band may have travelled elsewhere. The First Adviser's report includes a direct preview button.

Visible bands in the current or neighboring region offer a **Visit** route. This fixes the former problem where entering a region at its border left no way to approach a band deeper inside it. A visit follows connected land and ends within actual meeting distance. It does not choose a diplomatic reply. A hostile encounter can still trigger the existing battle rules.

Solid and dashed route marks distinguish known and unknown ground. Planning does not reveal terrain or spend supplies. An agreed promise destination is a fixed meeting place, not a live tracker of another people's roaming unit.

## Optional promises

From turn 8, peaceful peoples you have met can offer a shared task. Goblins require an existing truce. The adviser links directly to the offer. To find the ledger yourself, open **Supplies → People & land → Promises**, or use **People & land** in the campaign menu. The Relations page also links to the selected people's promises.

Accepting costs one influence and begins a deadline. Negotiation requires the same or a neighboring hex, and the agreed grounds must be reachable with at least two turns left for other work. You may have two active promises. The exact destination is shared after acceptance. Only one compact reminder appears on the normal map, showing the earliest deadline or a woodland promise affected by gathering here; the ledger holds the remaining detail. **Show route** previews the next leg, without travelling or delivering anything.

| People | Promise | Completion |
| --- | --- | --- |
| Dwarves | Bring 35 food and 12 wood to their agreed home region within 8 turns. Partial deliveries count. | +20 relations, +6 trust, two remembered favors and food-keeping capacity knowledge. |
| Elves | Leave the agreed woodland ungathered and unhunted for 4 full turns, then visit it before the 8-turn deadline. | +18 relations, +5 trust, 2 influence and bounded woodland-foraging knowledge. |
| Goblins | Supply 30 food and 8 salt for the road watch within 6 turns. The provisions are consumed in meal preparation; acceptance holds the truce through the deadline. | +18 relations and 6 additional turns of truce. A full final delivery plus 1 influence can instead secure lasting peace. |

Dwarf deliveries transfer real supplies and respect the recipient's storage space. What cannot be delivered remains with you; the ledger shows what is still owed. If full dwarven stores block the unpaid balance at the deadline, the promise closes without reward or penalty when you have already made a partial delivery, or are present with everything still owed. Previous transfers stay delivered. Merely accepting and neglecting the promise does not qualify. Goblin provisions instead leave your stores as recorded meal use, so full goblin stores cannot make the task impossible. Salt use is limited in proportion to food already provided; partial deliveries count. Ordinary delivery costs no additional influence. Knowledge does not stack indefinitely. A promise can be accepted and rewarded only once per partner.

Releasing an active promise costs 8 relations and 2 trust. Missing its deadline, or breaking the woodland agreement, costs 15 relations and 3 trust. If the partner falls, the obligation is cancelled without that penalty. Existing deliveries remain part of the world's resource history.

Gather warns in its tooltip when it would break the woodland promise, and the compact reminder calls attention to protected ground. There is no additional confirmation step. Report headlines distinguish acceptance, delivery, completion and a broken promise; their full accounting remains in the archive.

Autoplay does not accept promises for you. It can pursue accepted promises, leave sufficient food before delivery, and avoid gathering in protected woodland where possible. Survival remains its first responsibility. Every style except Defensive can follow public reports and visit visible peaceful contacts; the Aggressive style will also approach peoples it is at war with. A journey walks one hex per turn, and autoplay never redirects a walk in progress. All effects use the same recorded commands as manual play.

## Compatibility and scope

New guided stories record `enable-guided-journeys` and `enable-fantasy-commitments`. V21 saves preserve travel, partial deliveries, deadlines and outcomes through normal command replay. V20 and earlier stories retain their movement and relationship rules when loaded; starting a new story enables the new systems.

This is a small set of three meaningful obligations, not a procedurally endless quest list. Further promises should grow out of actual shortages, threatened places and relationship memories. Territory ownership, caravans, treaty editors and permanent settlements remain future development.
