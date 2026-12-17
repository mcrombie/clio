using System;
using System.Linq;
using System.Reflection;
using Clio.Simulation;

namespace Clio.Tests
{
    public static class GuidedAgricultureChecks
    {
        private static int checks;
        public static int Run()
        {
            checks = 0; CheckOptInAndIntroduction(); CheckPhysicalHarvest(); CheckAutomaticLocalAccounts(); CheckAbsenceAndStandingWork(); CheckLimitsAndLegacy();
            return checks;
        }

        private static void CheckOptInAndIntroduction()
        {
            Game old = Create(false);
            Check(!old.GuidedAgricultureEnabled && old.GuidedAgricultureSites.Length == 0, "Older stories have no agriculture state by default.");
            old.Turn = 2; old.EnableGuidedAgriculture();
            Check(!old.GuidedAgricultureEnabled, "The new economy cannot be silently enabled after a story begins.");
            Game game = Create(true);
            Check(game.GuidedAgricultureEnabled && game.PendingGuidedDecision == null, "The first-turn introduction is unchanged by the opt-in.");
            Prepare(game, 11); Check(game.PendingGuidedDecision == null, "Cultivation does not interrupt the first ten-turn arc.");
            game.Turn = 12;
            string before = Snapshot(game);
            GuidedDecision decision = game.PendingGuidedDecision;
            game.PendingGuidedDecision.ToString(); game.GuidedAgricultureSummary.ToString(); game.GuidedAgricultureSites.ToString();
            Check(decision.Id == "agriculture-intro" && decision.Options.Length == 4, "The introductory discussion offers three experiments and a mobile option.");
            Check(before == Snapshot(game), "Inspecting crop choices does not change supplies, turn, random streams or knowledge.");
            double food = game.Player.Food, wood = game.Player.Wood; int influence = game.Influence;
            game.ResolveGuidedDecision(decision.Id, "defer");
            Check(game.GuidedAgricultureIntroduced && game.GuidedAgricultureSites.Length == 0, "Deferring unlocks voluntary later experimentation without creating fields.");
            Check(Close(food, game.Player.Food) && Close(wood, game.Player.Wood) && influence == game.Influence, "Keeping mobile is free.");
            Check(game.GuidedAgricultureOptions.Count(o => o.Id.StartsWith("start:")) == 3, "All three practice alternatives remain available after deferring.");
            before = Snapshot(game); game.GuidedAgricultureAction("start:not-a-practice");
            Check(before == Snapshot(game), "Malformed cultivation orders cannot spend resources or influence.");
        }

        private static void CheckPhysicalHarvest()
        {
            Game game = Ready();
            double beforeFood = game.Player.Food, beforeWood = game.Player.Wood; int beforeInfluence = game.Influence;
            game.GuidedAgricultureAction("start:mixed");
            AgricultureSiteInfo site = game.GuidedAgricultureSites.Single();
            Check(Close(beforeFood - site.CycleFoodCost, game.Player.Food) && Close(beforeWood - 9, game.Player.Wood) &&
                game.Influence == beforeInfluence - 1, "Establishing mixed plots pays actual seed food, setup wood and exactly one influence.");
            Check(site.Growing && site.ReadyTurn == game.Turn + 4 && site.SownPopulation == game.Player.Population,
                "The crop records sowing population and delayed maturity.");
            Check(!game.Player.Settled && game.Player.HomeCell < 0, "Cultivation never accidentally enables the old camp economy.");
            beforeFood = game.Player.Food; beforeWood = game.Player.Wood;
            Advance(game, 3); Check(game.GuidedAgricultureSites.Single().FoodStored == 0, "Food is not awarded before the crop matures.");
            Advance(game, 1); site = game.GuidedAgricultureSites.Single();
            Check(!site.Growing && site.FoodStored > 0 && site.WoodStored > 0 && site.CompletedHarvests == 1,
                "One mature crop enters its fixed local food and dry-fuel stores.");
            Check(Close(beforeFood, game.Player.Food) && Close(beforeWood, game.Player.Wood), "A local harvest is never automatically teleported into carried inventory.");
            string snapshot = Snapshot(game); Invoke(game, "AdvanceGuidedAgriculture");
            Check(snapshot == Snapshot(game), "Settling the same agricultural turn twice cannot duplicate a crop.");
            GuidedStorageLimit capacity = game.GuidedStorageCapacity(game.Player.Id);
            game.Player.Food = capacity.Food - 10; game.Player.Wood = capacity.Wood - 1; Invoke(game, "SetGuidedInfluence", 0);
            double storedFood = site.FoodStored, storedWood = site.WoodStored;
            game.GuidedAgricultureAction("collect:" + site.Id); site = game.GuidedAgricultureSites.Single();
            Check(Close(game.Player.Food, capacity.Food) && Close(game.Player.Wood, capacity.Wood) && game.Influence == 0,
                "Collection is free and independently respects food and wood carrying limits.");
            Check(Close(site.FoodStored, storedFood - 10) && Close(site.WoodStored, storedWood - 1),
                "Partial collection conserves every resource in the local remainder.");
            Check(!game.LastGuidedStorageLoss.Any, "Supplies left in a real local store are not reported as discarded gains.");
            snapshot = Snapshot(game); game.GuidedAgricultureAction("collect:" + site.Id);
            Check(snapshot == Snapshot(game), "Repeated collection into full carrying stores creates nothing.");
            int origin = game.Player.CellId;
            game.Player.CellId = game.World.Cells.First(c => c.IsLand && c.RegionId != site.RegionId).Id;
            game.Player.Food = 50; game.Player.Wood = 0; snapshot = Snapshot(game);
            game.GuidedAgricultureAction("collect:" + site.Id);
            Check(snapshot == Snapshot(game), "A distant collection request cannot retrieve local food or wood.");
            game.Player.CellId = origin; game.GuidedAgricultureAction("pause:" + site.Id);
            Check(!game.GuidedAgricultureSites.Single().Running, "A standing practice can be paused without a daily management cost.");
        }

        private static void CheckAbsenceAndStandingWork()
        {
            Game game = Ready(); game.GuidedAgricultureAction("start:fields");
            AgricultureSiteInfo site = game.GuidedAgricultureSites.Single(); int home = game.Player.CellId;
            double wild = game.GuidedGatherForecast().Food;
            game.GuidedAgricultureAction("pause:" + site.Id);
            Check(Close(game.GuidedGatherForecast().Food, wild), "Pausing future planting does not erase labor already committed to the current crop.");
            game.Player.CellId = game.World.Cells.First(c => c.IsLand && c.RegionId != site.RegionId).Id;
            double food = game.Player.Food, wood = game.Player.Wood;
            Advance(game, 5); site = game.GuidedAgricultureSites.Single();
            Check(site.FoodStored > 0 && site.FoodStored < site.ExpectedHarvest * 1.01,
                "A crop can mature without residence but is not an unlimited unattended farm.");
            Check(Close(food, game.Player.Food) && Close(wood, game.Player.Wood), "Absence neither delivers crops nor pays for remote automatic resowing.");
            int window = site.ReturnUntilTurn; double stored = site.FoodStored;
            while (game.Turn < window) Advance(game, 1);
            Check(Close(stored, game.GuidedAgricultureSites.Single().FoodStored), "The advertised collection window preserves local food.");
            Advance(game, 1);
            Check(Close(Math.Round(stored * .8, 1), game.GuidedAgricultureSites.Single().FoodStored), "Uncollected old harvests deteriorate gradually after the return window.");
            game.Player.CellId = home; game.Player.Food = 80; game.Player.Wood = 4;
            game.GuidedAgricultureAction("collect:" + site.Id);
            game.Player.Food = 400; game.Player.Wood = 45;
            game.GuidedAgricultureAction("resume:" + site.Id);
            // Empty remaining local stock to exercise the clear replant boundary.
            object state = States(game).Cast<object>().Single(); Set(state, "Food", 0.0);
            int influence = game.Influence; food = game.Player.Food; wood = game.Player.Wood;
            Advance(game, 1); site = game.GuidedAgricultureSites.Single();
            Check(site.Growing && Close(food - site.CycleFoodCost, game.Player.Food) && Close(wood - site.CycleWoodCost, game.Player.Wood),
                "Standing practice resows once using actual spare seed and wood.");
            Check(game.Influence == influence, "Standing cultivation has an ongoing labor cost rather than another daily influence click.");
            Check(site.CompletedHarvests == 1, "Replanting never counts as another successful harvest.");
            game.GuidedAgricultureAction("abandon:" + site.Id);
            Check(game.GuidedAgricultureSites.Length == 0 && game.GuidedAgricultureSummary.Contains("mobile"), "Abandonment is reversible as a way of life and removes remote production.");
            Check((int)Get(game, "agricultureHarvestKnowledge") > 0, "Leaving land does not erase learned cultivation knowledge.");
        }

        private static void CheckAutomaticLocalAccounts()
        {
            Game game = Ready(); game.GuidedAgricultureAction("start:mixed");
            AgricultureSiteInfo site = game.GuidedAgricultureSites.Single(); game.GuidedAgricultureAction("pause:" + site.Id);
            Advance(game, 4);
            object state = States(game).Cast<object>().Single();
            Set(state, "Food", 200.0); Set(state, "Wood", 20.0);
            game.Player.Food = 10; game.Player.Wood = 0;
            int turn = game.Turn; double fuelNeed = WoodEconomy.FuelNeed(game.Player);
            game.EndTurn();
            EconomyForecast ledger = game.Encounters.LastPlayerEconomy;
            site = game.GuidedAgricultureSites.Single();
            Check(game.Turn == turn + 1 && Close(ledger.StartingWood, fuelNeed * 2), "End turn draws local fuel before the first shared economy forecast.");
            Check(Close(ledger.StartingFood, ledger.Upkeep * 2), "The shared economy ledger includes the actual local meal-buffer withdrawal once.");
            Check(Close(site.FoodStored, 200 - (ledger.StartingFood - 10)) && Close(site.WoodStored, 20 - fuelNeed * 2),
                "Automatic provision conserves both stores before normal meals and fuel consumption.");
            Check(game.GuidedAgricultureNews.Count(n => n.Contains("Households draw")) == 1, "Automatic local use produces one concise receipt for that turn.");
            string before = Snapshot(game); BandEconomy.Forecast(game, game.Player); BandEconomy.Forecast(game, game.Player);
            Check(before == Snapshot(game), "Repeated shared economy previews never withdraw a second local ration.");

            Game local = Ready(); local.GuidedAgricultureAction("start:fields");
            state = States(local).Cast<object>().Single(); Set(state, "Growing", false); Set(state, "Food", 50.0); Set(state, "Wood", 10.0); Set(state, "ReturnUntil", local.Turn + 9);
            local.Player.Food = local.Upkeep(local.Player) * 2; local.Player.Wood = WoodEconomy.FuelNeed(local.Player) * 2;
            double carriedFood = local.Player.Food, carriedWood = local.Player.Wood;
            Advance(local, 1); site = local.GuidedAgricultureSites.Single();
            Check(site.Growing && Close(local.Player.Food, carriedFood) && Close(local.Player.Wood, carriedWood),
                "Standing cultivation can fund the next crop directly from local seed and fuel without a manual collection click.");
            Check(Close(site.FoodStored, 50 - site.CycleFoodCost) && Close(site.WoodStored, 10 - site.CycleWoodCost),
                "Local resowing deducts the exact advertised seed and wood costs.");
            Set(state, "Growing", false); Set(state, "Food", 0.0); Set(state, "Wood", 0.0);
            Advance(local, 1);
            Check(!local.GuidedAgricultureSites.Single().Growing && Close(local.Player.Food, carriedFood) && Close(local.Player.Wood, carriedWood),
                "With no local surplus, automatic resowing cannot spend the household's two-turn portable survival buffer.");
        }

        private static void CheckLimitsAndLegacy()
        {
            Game mobile = Ready(), farming = Ready();
            double unchanged = mobile.GuidedGatherForecast().Food;
            farming.GuidedAgricultureAction("start:fields");
            Check(farming.GuidedGatherForecast().Food < unchanged, "Concentrating workers in fields has a real gathering opportunity cost.");
            Check(Close(mobile.GuidedGatherForecast().Food, unchanged), "An unplanted mobile band retains its normal gathering yields.");
            string before = Snapshot(farming); farming.GuidedAgricultureAction("start:mixed");
            Check(before == Snapshot(farming), "One region cannot stack overlapping cultivation multipliers or stores.");
            int first = farming.GuidedAgricultureSites.Single().RegionId;
            foreach (int region in farming.World.Cells.Where(c => c.IsLand && c.RegionId != first).Select(c => c.RegionId).Distinct().Take(3))
            {
                farming.Player.CellId = farming.World.Cells.First(c => c.IsLand && c.RegionId == region).Id;
                farming.Player.Food = 400; farming.Player.Wood = 60;
                farming.GuidedAgricultureAction("start:tending");
            }
            Check(farming.GuidedAgricultureSites.Length == 3, "The current household has a bounded three-site management limit.");
            Check(farming.GuidedAgricultureSites.All(s => s.CellId >= 0 && s.RegionId == farming.World.Cells[s.CellId].RegionId),
                "Every site has a real fixed land location in its named region.");
            Game legacy = Create(false); Prepare(legacy, 12);
            double gather = legacy.GuidedGatherForecast().Food; string stateBefore = Snapshot(legacy);
            Invoke(legacy, "AdvanceGuidedAgriculture");
            Check(stateBefore == Snapshot(legacy) && Close(gather, legacy.GuidedGatherForecast().Food), "V21 economy and end-turn state are exact no-ops while the feature is off.");
        }

        private static Game Ready()
        { Game game = Create(true); Prepare(game, 12); game.ResolveGuidedDecision("agriculture-intro", "defer"); return game; }
        private static Game Create(bool enabled)
        {
            Game game = new Game(new GameSettings(73421, LanguageStyle.Flowing, Ancestry.Human, false, "Zholhen") {
                FoundingCulture = CultureTemplateId.Zhol, Pace = HistoryPace.Abstract, Rules = SimulationRules.MobileUnits,
                CulturalPlaceNames = true, SaltEnabled = true, TribesEnabled = true, TerrainTravelEnabled = true,
                BandPersonalitiesEnabled = true, GatheringsEnabled = true, GuidedOpening = true });
            game.EnableGuidedForagerEconomy(); game.EnableGuidedStorage(); if (enabled) game.EnableGuidedAgriculture(); return game;
        }
        private static void Prepare(Game game, int turn)
        {
            game.Turn = turn; game.Player.Food = 400; game.Player.Wood = 60;
            Set(game, "guidedLeadership", "council"); Set(game, "guidedSecondAdviser", "stores");
            Set(game, "guidedHouseholdOfferTurn", Int32.MaxValue); Set(game, "guidedNextHuntOfferTurn", Int32.MaxValue);
            Invoke(game, "SetGuidedInfluence", 12);
        }
        private static System.Collections.IEnumerable States(Game game) { return (System.Collections.IEnumerable)Get(game, "agricultureSites"); }
        private static void Advance(Game game, int turns) { for (int i = 0; i < turns; i++) { game.Turn++; Invoke(game, "AdvanceGuidedAgriculture"); } }
        private static string Snapshot(Game game)
        {
            return game.Turn + ":" + game.Influence + ":" + game.Player.Food + ":" + game.Player.Wood + ":" + game.Player.CellId + ":" +
                String.Join("|", game.GuidedAgricultureSites.Select(s => s.Id + ":" + s.FoodStored + ":" + s.WoodStored + ":" + s.Growing + ":" + s.CompletedHarvests)) +
                String.Join("|", game.GuidedAgricultureNews) + ":" + Get(game, "actionRandom") + ":" + Get(game, "ecologyRandom");
        }
        private static object Get(object value, string name) { return value.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(value); }
        private static void Set(object value, string name, object item) { value.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(value, item); }
        private static object Invoke(object value, string name, params object[] args) { return value.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(value, args); }
        private static bool Close(double a, double b) { return Math.Abs(a - b) < .00001; }
        private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); checks++; }
    }
}
