using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Clio.Simulation;

namespace Clio.Tests
{
    internal static class GuidedLandscapeChecks
    {
        private static int assertions;
        public static string PacingReport { get; private set; }
        public static int Run()
        {
            assertions = 0;
            UpgradeAndMemory(); ForeignNamesAndSkills(); Opportunities(); Preservation(); HuntDecisionGate();
            return assertions;
        }
        private static void Check(bool condition, string message)
        { assertions++; if (!condition) throw new Exception("Guided landscape: " + message); }
        private static void Near(double actual, double expected, string message)
        { Check(Math.Abs(actual - expected) < .0000001, message + " (" + actual + " / " + expected + ")"); }
        private static object Call(Game game, string name, params object[] args)
        { return typeof(Game).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(game, args); }
        private static object Field(Game game, string name)
        { return typeof(Game).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(game); }
        private static Game Create(int seed)
        {
            Game game = new Game(new GameSettings(seed, LanguageStyle.Flowing, Ancestry.Human, false, "") {
                FoundingCulture = CultureTemplateId.Zhol, Pace = HistoryPace.Abstract, Rules = SimulationRules.MobileUnits,
                CulturalPlaceNames = true, SaltEnabled = true, TribesEnabled = true, TerrainTravelEnabled = true, GuidedOpening = true });
            game.EnableGuidedForagerEconomy(); return game;
        }
        private static void UpgradeAndMemory()
        {
            Game game = Create(73421); Band player = game.Player; int home = game.World.Cells[player.CellId].RegionId;
            Check(game.Bands.Count == 2 && game.Influence == 0 && game.Turn == 1 && player.Food == 210,
                "The explicit upgrade keeps the opening economy and adds exactly one neighbor.");
            int logs = game.Chronicle.Count, beasts = game.Beasts.Count; game.EnableGuidedForagerEconomy();
            Check(logs == game.Chronicle.Count && beasts == game.Beasts.Count && game.Bands.Count == 2, "An upgrade is idempotent.");
            GuidedLandMemory original = game.GuidedMemory(home); string atlasName = game.KnownPlace(player.Id, player.CellId).Name;
            Check(original.Visits == 1 && original.Gatherings == 0 && !original.Home && original.OriginalName == atlasName,
                "Arrival establishes one provisional memory with original coinage.");
            Call(game, "VisitGuidedLand"); Call(game, "VisitGuidedLand");
            Check(game.GuidedMemory(home).Visits == 1, "Repeated visits within one turn cannot farm familiarity.");
            for (int turn = 2; turn <= 7; turn++)
            {
                game.Turn = turn; Call(game, "LearnGuidedGathering"); Call(game, "LearnGuidedGathering");
                Check(game.GuidedMemory(home).Gatherings == turn - 1, "Learning counts one gathering per turn.");
                if (turn == 4) Check(game.GuidedMemory(home).Name != original.Name && !game.GuidedMemory(home).Home,
                    "Three gathering turns develop a returning-place name before hearthland status.");
            }
            GuidedLandMemory mature = game.GuidedMemory(home);
            Check(mature.Home && mature.Name != original.Name && mature.OriginalName == original.OriginalName &&
                game.Place(player.CellId) == mature.Name && game.KnownPlace(player.Id, player.CellId).Name == atlasName,
                "A hearthland evolves its displayed name without overwriting origin records.");
            for (int turn = 8; turn < 25; turn++) { game.Turn = turn; Call(game, "VisitGuidedLand"); Call(game, "LearnGuidedGathering"); }
            Near(game.GuidedMemory(home).FamiliarityBonus, .18, "Familiarity has a bounded benefit");
            Near(game.GuidedLandscapeBonus(), .30, "Local knowledge plus habitat skill is capped at thirty percent");
        }
        private static void ForeignNamesAndSkills()
        {
            Game game = Create(73421); Band other = game.Bands[game.GuidedNeighborBandId]; int foreignCell = other.CellId;
            PlaceKnowledge source = game.KnownPlace(other.Id, foreignCell);
            Check(source != null && game.KnownPlace(game.Player.Id, foreignCell) == null, "The neighbor begins with a genuinely foreign place.");
            other.CellId = game.Player.CellId; game.SharePlaceKnowledge(game.Player.Id, other.Id);
            PlaceKnowledge adopted = game.KnownPlace(game.Player.Id, foreignCell);
            Check(adopted != null && adopted.Acquisition == PlaceAcquisition.Shared, "Sharing adopts the foreign name with provenance.");
            game.Player.CellId = foreignCell; Call(game, "VisitGuidedLand"); int region = game.World.Cells[foreignCell].RegionId;
            for (int turn = 2; turn < 10; turn++) { game.Turn = turn; Call(game, "VisitGuidedLand"); Call(game, "LearnGuidedGathering"); }
            GuidedLandMemory memory = game.GuidedMemory(region);
            Check(memory.ForeignName && memory.Home && memory.Name == source.Name && game.KnownPlace(game.Player.Id, foreignCell) == adopted,
                "Long use can establish a hearthland without erasing an adopted foreign name or its origin.");
            Band child = new Band { Id = game.Bands.Count, CellId = game.Player.CellId, Population = 12, LanguageId = game.Player.LanguageId };
            Call(game, "InitializeGuidedBandSkills", child, game.Player);
            Near((double)Call(game, "GuidedBandSkillBonus", child), .12, "A daughter inherits portable learned skills");
            Band novice = new Band { Id = child.Id + 1, CellId = child.CellId, Population = 12 };
            Call(game, "InitializeGuidedBandSkills", novice, null);
            Near((double)Call(game, "GuidedBandSkillBonus", novice), .02, "An unrelated novice has only starting familiarity");
            Call(game, "LearnGuidedBandSkills", novice); Call(game, "LearnGuidedBandSkills", novice);
            Near((double)Call(game, "GuidedBandSkillBonus", novice), .04, "An autonomous band learns at most once per turn");
            Near((double)Call(game, "GuidedBandSkillBonus", child), .12, "Another band's learning cannot mutate inherited skills");
        }
        private static void Opportunities()
        {
            HashSet<string> types = new HashSet<string>(); int total = 0;
            foreach (int seed in new[] { 73421, 0, 17, 41, 9281, -9137 })
            {
                Game game = Create(seed); int target = game.GuidedOpeningOpportunityRegionId;
                Check(target >= 0 && game.GuidedDestinations().Any(d => d.RegionId == target), "The opening opportunity has a reachable neighboring destination.");
                Check(game.GuidedOpportunities.Length == 0, "The first night does not reveal future opportunity markers.");
                game.Turn = 3; Call(game, "AdvanceGuidedLandscape");
                GuidedOpportunity opening = game.GuidedOpportunities.Single();
                Check(opening.RegionId == target && opening.StartTurn == 6 && opening.EndTurn == 9 && opening.IsRumor,
                    "Turn three announces the bounded turn-six-through-nine rumor.");
                Near(game.GuidedOpportunityFoodMultiplier(target), 1, "A forecast rumor does not create food before its window");
                int beforeCount = game.Chronicle.Count; object rng = Field(game, "ecologyRandom");
                game.GuidedOpportunities.ToArray(); game.GuidedGatherForecast(); game.GuidedRegionDisplayName(target);
                Check(beforeCount == game.Chronicle.Count && rng.Equals(Field(game, "ecologyRandom")), "Opportunity and gathering previews consume no random state or events.");
                game.Turn = 6; Call(game, "AdvanceGuidedLandscape");
                Near(game.GuidedOpportunityFoodMultiplier(target), opening.FoodMultiplier, "The abundance becomes real on the stated turn");
                game.Player.CellId = opening.CellId; game.DiscoverPlaces(game.Player.Id, opening.CellId); Call(game, "VisitGuidedLand");
                Check(!game.GuidedOpportunities.Single(o => o.Id == opening.Id).IsRumor, "Arrival during the window confirms the opportunity.");
                double activeFood = game.GuidedGatherForecast().Food / game.SeasonFactor; game.Turn = 10;
                double ordinaryFood = game.GuidedGatherForecast().Food / game.SeasonFactor;
                Check(activeFood > ordinaryFood * 1.2, "The active opportunity materially increases the forecast after accounting for changing conditions (seed " + seed + ").");
                Call(game, "AdvanceGuidedLandscape");
                Check(!game.GuidedOpportunities.Any(o => o.Id == opening.Id) && game.GuidedOpportunityReport.Contains("has passed"),
                    "Expired abundance disappears and generates a factual expiry report.");
                Near(game.GuidedOpportunityFoodMultiplier(target), 1, "Expired abundance no longer boosts yield");
                HashSet<int> ids = new HashSet<int>();
                for (int turn = 11; turn <= 90; turn++)
                {
                    game.Turn = turn; Call(game, "AdvanceGuidedLandscape"); GuidedOpportunity[] items = game.GuidedOpportunities;
                    Check(items.Length <= 4 && items.All(o => o.EndTurn >= turn && o.StartTurn <= o.EndTurn &&
                        (o.AnimalId < 0 || game.Beasts.Any(b => b.Id == o.AnimalId && b.Count > 0 && game.Explored.Contains(b.CellId)))),
                        "Opportunity views stay bounded, unexpired, and hide unobserved herd identities.");
                    foreach (GuidedOpportunity item in items) { types.Add(item.Title); ids.Add(item.Id); }
                }
                total += ids.Count; Check(ids.Count >= 8, "Continuing journeys receive varied recurring opportunities.");
            }
            Check(types.Count >= 6, "Several distinct ecology types appear across climates and seeds.");
            PacingReport = "Guided ecology: " + total + " later opportunities across six seeded 90-turn calendars; " + types.Count + " distinct opportunity types.";
        }
        private static void Preservation()
        {
            foreach (string method in new[] { "cure", "smoke" })
            {
                Game game = Create(73421); game.Beasts.Clear(); game.Turn = 3;
                game.Player.Food = 300; game.Player.Salt = 10; game.Player.Wood = 10;
                Call(game, "QueueGuidedSurplus", 200.0); GuidedDecision decision = game.PendingGuidedDecision;
                Check(decision != null && decision.Id.StartsWith("surplus:") && decision.Options.Any(o => o.Id == method && o.Enabled),
                    "A genuine surplus offers affordable preservation.");
                game.ResolveGuidedDecision(decision.Id, method);
                double preserved = method == "cure" ? 95 : 85;
                Near(game.GuidedPreservedFood, preserved, "Preservation protects its actual processed share");
                Near(game.Player.Food, 200 + preserved, "Processing loses food rather than creating a second stock");
                Near(method == "cure" ? game.Player.Salt : game.Player.Wood, method == "cure" ? 5 : 3,
                    "Preservation pays its exact salt or wood cost");
                game.Player.Salt = 0; game.Player.SaltShortageTurns = 9;
                EconomyForecast balance = BandEconomy.Forecast(game, game.Player);
                Check(balance.SaltConsumed == 0 && balance.SaltLosses == 0 && balance.EndingSaltShortageTurns == 0,
                    "Collected salt is not a second dietary starvation counter in the new mode.");
                double afterMeals = balance.FoodBeforeSpoilage;
                double expectedFood = Math.Max(0, afterMeals - preserved) * .95 + Math.Min(afterMeals, preserved) * .99;
                Near(balance.EndingFood, expectedFood, "Fresh and preserved food use distinct spoilage rates");
                game.EndTurn();
                Near(game.Player.Food, balance.EndingFood, "End turn matches the economy forecast");
                Near(game.GuidedPreservedFood, Math.Min(afterMeals, preserved) * .99, "Protected stores decay once, without double spoilage");
                game.Player.Food = 20; game.Turn = 3;
                balance = BandEconomy.Forecast(game, game.Player); game.EndTurn();
                Check(game.Player.Food == 0 && game.GuidedPreservedFood == 0, "Hunger can exhaust preserved food; no hidden food is resurrected.");
            }
        }
        private static void HuntDecisionGate()
        {
            Game game = Create(73421); game.Turn = 5; Call(game, "SetGuidedInfluence", 2);
            Beast prey = game.Beasts.First(b => b.Kind == BeastKind.Aurochs); prey.CellId = game.Player.CellId;
            Check(game.PendingGuidedDecision != null, "The hunt-gating fixture has a leadership decision pending.");
            int animals = prey.Count, influence = game.Influence, people = game.Player.Population; double food = game.Player.Food;
            object rng = Field(game, "actionRandom"); game.GuidedHunt(prey.Id);
            Check(prey.Count == animals && game.Influence == influence && game.Player.Food == food && game.Player.Population == people &&
                rng.Equals(Field(game, "actionRandom")), "A direct hunt cannot bypass a pending civic decision.");
            game.ResolveGuidedDecision("leadership", "council"); game.Turn = 10;
            game.ResolveGuidedDecision("second-adviser", "stores"); game.Turn = 12;
            GuidedDecision hunt = game.PendingGuidedDecision;
            Check(hunt != null && hunt.Id.StartsWith("hunt:") && hunt.Options.Any(o => o.Id == "hunt" && o.Enabled),
                "An observed herd later offers a legitimate hunt event.");
            string result = game.ResolveGuidedDecision(hunt.Id, "hunt");
            Check(game.Influence == influence - 1 && !rng.Equals(Field(game, "actionRandom")) &&
                (result.StartsWith("The hunt brings") || result.StartsWith("The hunt fails")),
                "Choosing the hunt event spends influence and resolves the real hunt after removing its decision gate.");
        }
    }
}
