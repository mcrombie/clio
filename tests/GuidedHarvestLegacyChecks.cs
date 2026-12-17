using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Clio.Simulation;

namespace Clio.Tests
{
    // Focused state fixtures exercise accounting boundaries; these are not
    // presented as naturally played campaigns or substitutes for replay tests.
    public static class GuidedHarvestLegacyChecks
    {
        private static int checks;
        public static int Run()
        {
            checks = 0;
            CheckOptionalObservedOpening(); CheckTeaching(); CheckFutureSeedForecast(); CheckLocalStore();
            CheckSharing(); CheckSharingRevalidation(); CheckReturnedAidWarGuard();
            return checks;
        }

        private static void CheckOptionalObservedOpening()
        {
            Game old = Ready(false, false);
            Check(!old.GuidedHarvestLegacyEnabled && !old.GuidedHarvestLegacyAvailable && old.GuidedHarvestLegacyNews.Length == 0,
                "V22 cultivation produces no new optional event or news without its founding command.");
            old.EnableGuidedHarvestLegacy();
            Check(!old.GuidedHarvestLegacyEnabled, "The learning rules cannot be enabled part way through an old story.");
            string before = Snapshot(old); old.OpenGuidedHarvestLegacy(); old.PostponeGuidedHarvestLegacy();
            Check(before == Snapshot(old), "Legacy open and postpone commands are resource and simulation no-ops.");

            Game game = Create(true, false); Prepare(game);
            game.GuidedAgricultureAction("start:mixed"); object site = Site(game); int home = game.Player.CellId;
            game.GuidedAgricultureAction("pause:0"); game.Player.CellId = FarRegionCell(game);
            Advance(game, 4);
            Check(game.GuidedAgricultureSites[0].CompletedHarvests == 1 && !game.GuidedHarvestLegacyAvailable,
                "A distant harvest cannot create an observed knowledge offer.");
            game.Player.CellId = home; game.GuidedAgricultureAction("collect:0");
            Check(game.GuidedHarvestLegacyAvailable && game.PendingGuidedDecision == null,
                "Observing the harvest makes a voluntary report available without opening a decision.");
            Set(game, "agricultureLastDecisionTurn", game.Turn);
            Check(game.GuidedHarvestLegacyAvailable, "Resolving a minor decision this turn cannot indefinitely hide an optional observed-harvest discussion.");
            before = Snapshot(game);
            for (int i = 0; i < 20; i++)
            { game.GuidedHarvestLegacySummary.ToString(); game.GuidedHarvestLegacyAvailable.ToString(); game.GuidedAgricultureSites.ToString(); game.GuidedHarvestLegacyNews.ToString(); }
            Check(before == Snapshot(game), "Repeated inspection neither generates quotes, changes news nor consumes simulation random streams.");
            game.OpenGuidedHarvestLegacy();
            GuidedDecision decision = game.PendingGuidedDecision;
            Check(game.GuidedHarvestLegacyOpen && decision.Id == "harvest-legacy:0" && decision.Options.Length == 3,
                "Only an explicit opening creates the three-choice decision with its stable site ID.");
            before = Snapshot(game); int turn = game.Turn; game.EndTurn();
            Check(game.Turn == turn && before == Snapshot(game), "An opened discussion blocks turn settlement until chosen or postponed.");
            game.PostponeGuidedHarvestLegacy();
            Check(!game.GuidedHarvestLegacyOpen && !game.GuidedHarvestLegacyResolved && game.GuidedHarvestLegacyAvailable && game.PendingGuidedDecision == null,
                "Postponement is free and restores normal turn controls without losing the offer.");
            Invoke(game, "ObservedGuidedHarvestLegacy", site);
            Check(game.GuidedHarvestLegacyNews.Length == 1, "Repeated observation does not announce or queue another event.");
            game.Player.Food = 0; game.Player.Wood = 0; Set(site, "Food", 0.0); Set(site, "Wood", 0.0);
            game.OpenGuidedHarvestLegacy();
            Check(!game.GuidedHarvestLegacyOpen && game.PendingGuidedDecision == null,
                "With no affordable strategy the player is never trapped in an all-disabled optional screen.");
        }

        private static void CheckTeaching()
        {
            Game game = Ready(true, false); object site = Site(game); int region = game.GuidedAgricultureSites[0].RegionId;
            string habitat = Habitat(game, region); double originalSeed = game.GuidedAgricultureSites[0].CycleFoodCost;
            Set(site, "Food", 80.0); Set(site, "Wood", 15.0);
            Invoke(game, "SowGuidedAgriculture", site, true);
            game.OpenGuidedHarvestLegacy(); GuidedDecision decision = game.PendingGuidedDecision;
            double teachingFood = Math.Ceiling(game.Upkeep(game.Player) * .25);
            double combined = TotalLocalFood(game); int influence = game.Influence, learned = (int)Get(game, "agricultureHarvestKnowledge");
            GuidedIdeologyValues axes = game.GuidedIdeologyState;
            game.ResolveGuidedDecision(decision.Id, "teach");
            Check(game.GuidedHarvestLegacyResolved && game.GuidedHarvestGrowingLessons.SequenceEqual(new[] { habitat }),
                "Teaching records one portable growing lesson tied to the observed habitat.");
            Check(Close(TotalLocalFood(game), combined - teachingFood) && game.Influence == influence - 1,
                "The teaching meal and influence are paid exactly from actual accessible stores.");
            Check((int)Get(game, "agricultureHarvestKnowledge") == learned && game.GuidedAgricultureSites[0].CompletedHarvests == 1,
                "Teaching does not invent harvest experience or completed crops.");
            Check(game.GuidedIdeologyState.Consent == axes.Consent + 3 && game.GuidedIdeologyState.Exploration == axes.Exploration + 5,
                "The chosen ideological shift is applied once, matching its preview.");
            Check(Close((double)Get(site, "SeedCost"), originalSeed) &&
                (int)Invoke(game, "GuidedHarvestLegacyReturnWindow", site, 4) == 4,
                "Teaching cannot discount or extend a crop that was already sown.");
            int oldWindow = (int)Get(site, "ReturnUntil");
            Check(oldWindow == game.GuidedAgricultureSites[0].ReturnUntilTurn, "Existing stored-food age is not reset by teaching.");
            int otherRegion = game.World.Cells.Where(c => c.IsLand).Select(c => c.RegionId).Distinct().First(r => Habitat(game, r) != habitat);
            Check(Close((double)Invoke(game, "GuidedHarvestLegacySeedCost", otherRegion, originalSeed), originalSeed),
                "A taught habitat does not create universal growing knowledge in different country.");
            double discounted = Math.Max(1, Math.Ceiling(originalSeed * .8));
            Set(site, "Food", 80.0); Set(site, "Wood", 15.0); Invoke(game, "SowGuidedAgriculture", site, true);
            Check(Close(game.GuidedAgricultureSites[0].CycleFoodCost, discounted) &&
                (int)Invoke(game, "GuidedHarvestLegacyReturnWindow", site, 4) == 5,
                "The next actual sowing pays the rounded seed discount and captures one extra collection turn.");
            Set(site, "Food", 0.0); Advance(game, 4);
            Check(game.GuidedAgricultureSites[0].ReturnUntilTurn == game.Turn + 5,
                "The captured lesson reaches actual crop settlement and the visible collection deadline.");
            string before = Snapshot(game); game.ResolveGuidedDecision(decision.Id, "teach"); game.OpenGuidedHarvestLegacy();
            Check(before == Snapshot(game), "A completed choice cannot be charged or rewarded twice.");
            game.GuidedAgricultureAction("abandon:0");
            Check(game.GuidedAgricultureSites.Length == 0 && game.GuidedHarvestGrowingLessons.Contains(habitat),
                "Abandoning fixed land does not erase the portable lesson.");

            Game known = Ready(true, false); ((HashSet<string>)Get(known, "harvestGrowingLessons")).Add(Habitat(known, known.GuidedAgricultureSites[0].RegionId));
            known.OpenGuidedHarvestLegacy(); before = Snapshot(known);
            Check(!Option(known, "teach").Enabled, "An already-known growing lesson cannot be purchased again.");
            known.ResolveGuidedDecision(known.PendingGuidedDecision.Id, "teach");
            Check(before == Snapshot(known), "Attempting the disabled duplicate lesson has no cost or ideological effect.");
        }

        private static void CheckFutureSeedForecast()
        {
            Game game = Ready(true, false); object originalSite = Site(game);
            int origin = game.GuidedAgricultureSites[0].RegionId; string habitat = Habitat(game, origin);
            double originallyPaid = (double)Get(originalSite, "SeedCost");
            game.OpenGuidedHarvestLegacy(); game.ResolveGuidedDecision(game.PendingGuidedDecision.Id, "teach");
            double discounted = Math.Ceiling(Math.Ceiling(game.Upkeep(game.Player) * .55) * .8);
            Check(Close(game.GuidedAgricultureSites[0].CycleFoodCost, discounted) && Close((double)Get(originalSite, "SeedCost"), originallyPaid),
                "The displayed later-sowing cost reflects teaching immediately without rewriting already paid seed.");
            int elsewhere = game.World.Cells.Where(c => c.IsLand && c.Terrain != Terrain.Ice).First(c => Habitat(game, c.RegionId) != habitat).Id;
            game.Player.CellId = elsewhere; game.Player.Population += 10; game.Player.Food = 400; game.Player.Wood = 60;
            game.GuidedAgricultureAction("start:mixed");
            double ordinary = Math.Ceiling(game.Upkeep(game.Player) * .55);
            AgricultureSiteInfo remote = game.GuidedAgricultureSites.Single(s => s.RegionId == origin);
            AgricultureSiteInfo current = game.GuidedAgricultureSites.Single(s => s.RegionId != origin);
            Check(!remote.IsHere && Close(remote.CycleFoodCost, Math.Ceiling(ordinary * .8)) && Close(current.CycleFoodCost, ordinary),
                "Remote next-cycle forecasts use each site's own habitat and today's household size, not the viewed region's lesson.");
            string before = Snapshot(game);
            for (int i = 0; i < 20; i++) game.GuidedAgricultureSites.ToString();
            Check(before == Snapshot(game) && Close((double)Get(originalSite, "SeedCost"), originallyPaid),
                "Repeated future-cost previews never deduct food or change the old crop's paid seed record.");
        }

        private static void CheckLocalStore()
        {
            Game game = Ready(true, false); object site = Site(game);
            Set(site, "Food", 100.0); Set(site, "Wood", 8.0); game.Player.Wood = 10;
            double capacity = game.GuidedAgricultureSites[0].FoodCapacity, carriedCapacity = game.GuidedStorageCapacity(game.Player.Id).Food;
            double food = TotalLocalFood(game), add = game.Upkeep(game.Player) * 2; int until = game.GuidedAgricultureSites[0].ReturnUntilTurn;
            game.OpenGuidedHarvestLegacy(); game.ResolveGuidedDecision(game.PendingGuidedDecision.Id, "store");
            AgricultureSiteInfo result = game.GuidedAgricultureSites[0];
            Check(Close(result.FoodCapacity, capacity + add) && game.GuidedHarvestLegacyStoreImproved(result.Id),
                "A store investment adds its exact quoted finite capacity to one fixed cultivated site.");
            Check(Close(result.WoodStored, 0) && Close(game.Player.Wood, 6) && Close(TotalLocalFood(game), food),
                "Construction consumes local wood first and portable remainder, without producing food.");
            Check(Close(game.GuidedStorageCapacity(game.Player.Id).Food, carriedCapacity) && result.ReturnUntilTurn == until,
                "A local improvement neither enlarges portable storage nor renews old crop food.");
            game.Player.CellId = FarRegionCell(game); food = game.Player.Food;
            game.GuidedAgricultureAction("collect:0");
            Check(Close(game.Player.Food, food), "The improved store remains inaccessible at a distance.");

            Game remote = Ready(true, false); remote.Player.CellId = FarRegionCell(remote); remote.OpenGuidedHarvestLegacy();
            Check(!Option(remote, "store").Enabled && Option(remote, "teach").Enabled,
                "The original store needs a physical return while portable teaching can occur elsewhere.");
            string before = Snapshot(remote); remote.ResolveGuidedDecision(remote.PendingGuidedDecision.Id, "store");
            Check(before == Snapshot(remote), "An inaccessible store cannot spend construction resources.");
        }

        private static void CheckSharing()
        {
            Game game = Ready(true, true); int partner = Neighbor(game); string habitat = Habitat(game, game.GuidedAgricultureSites[0].RegionId);
            Skill(game, game.Player.Id, habitat, 1); Skill(game, partner, habitat, 4);
            object site = Site(game); Set(site, "Food", 20.0);
            double before = TotalLocalFood(game), theirFood = game.Bands[partner].Food;
            int score = game.FantasyRelationship(game.Player.Id, partner).Score, favor = (int)Get(FantasyState(game, partner), "Reciprocity");
            game.OpenGuidedHarvestLegacy(); double gift = (double)Get(Get(game, "harvestLegacyQuote"), "GiftFood");
            string description = Option(game, "share").Description;
            Check(Option(game, "share").Enabled && description.Contains(game.Bands[partner].Name),
                "Sharing identifies a real nearby peaceful recipient rather than an abstract diplomatic bonus.");
            game.ResolveGuidedDecision(game.PendingGuidedDecision.Id, "share");
            Check(Close(TotalLocalFood(game), before - gift) && Close(game.Bands[partner].Food, theirFood + gift) && Close((double)Get(site, "Food"), 0),
                "Sharing conserves the complete quoted food across local, carried and recipient inventories.");
            Check(game.FantasyRelationship(game.Player.Id, partner).Score == score + 12 &&
                (int)Get(FantasyState(game, partner), "Reciprocity") == favor + 1,
                "The paid gift creates exactly twelve relation points and one real remembered favor.");
            Check(ReadSkill(game, game.Player.Id, habitat) == 2 && ReadSkill(game, partner, habitat) == 4,
                "Plant knowledge diffuses one actual level from the more experienced people to the less experienced.");
            Check(!game.FantasyRelationship(game.Player.Id, partner).AtWar && game.GuidedHarvestGrowingLessons.Length == 0,
                "Sharing preserves the actual peace but does not also award the teaching strategy's growing bonus.");

            Game equal = Ready(true, true); partner = Neighbor(equal); habitat = Habitat(equal, equal.GuidedAgricultureSites[0].RegionId);
            Skill(equal, equal.Player.Id, habitat, 6); Skill(equal, partner, habitat, 6); equal.OpenGuidedHarvestLegacy();
            Check(Option(equal, "share").Effect.Contains("No new plant lesson"), "Equal knowledge is explained without promising an invented research reward.");
            equal.ResolveGuidedDecision(equal.PendingGuidedDecision.Id, "share");
            Check(ReadSkill(equal, equal.Player.Id, habitat) == 6 && ReadSkill(equal, partner, habitat) == 6,
                "An equal-knowledge exchange cannot exceed the existing bounded skill cap.");
        }

        private static void CheckSharingRevalidation()
        {
            foreach (string change in new[] { "remote", "dead", "war", "full", "knowledge", "poor" })
            {
                Game game = Ready(true, true); int id = Neighbor(game); game.OpenGuidedHarvestLegacy();
                string decisionId = game.PendingGuidedDecision.Id; object quote = Get(game, "harvestLegacyQuote");
                if (change == "remote") game.Bands[id].CellId = FarRegionCell(game);
                else if (change == "dead") game.Bands[id].Population = 0;
                else if (change == "war") Invoke(game, "SetFantasyWar", game.Player.Id, id, "Fixture resumed hostilities");
                else if (change == "full") game.Bands[id].Food = game.GuidedStorageCapacity(id).Food;
                else if (change == "knowledge") Skill(game, game.Player.Id, (string)Get(quote, "Habitat"), 6);
                else { game.Player.Food = 0; Set(Site(game), "Food", 0.0); }
                string before = Snapshot(game);
                Check(!Option(game, "share").Enabled, "The frozen sharing quote revalidates the current " + change + " boundary.");
                game.ResolveGuidedDecision(decisionId, "share");
                Check(!game.GuidedHarvestLegacyResolved && before == Snapshot(game), "A " + change + " sharing rejection charges no resources, relations or knowledge.");
            }
            Game hidden = Ready(true, true); int partner = hidden.GuidedDwarfBandId;
            hidden.Bands[partner].CellId = hidden.Player.CellId;
            hidden.OpenGuidedHarvestLegacy();
            Check(!Option(hidden, "share").Enabled && !Option(hidden, "share").Description.Contains(hidden.Bands[partner].Name),
                "Unmet nearby bands never leak their identities into a gift quote.");
            Game fixedQuote = Ready(true, true); partner = Neighbor(fixedQuote); fixedQuote.OpenGuidedHarvestLegacy();
            int fixedPartner = (int)Get(Get(fixedQuote, "harvestLegacyQuote"), "PartnerId");
            int elf = fixedQuote.GuidedElfBandId; fixedQuote.Bands[elf].CellId = fixedQuote.Player.CellId;
            Set(FantasyState(fixedQuote, elf), "Met", true); Set(FantasyState(fixedQuote, elf), "Chosen", true); fixedQuote.Bands[elf].Food = 0;
            fixedQuote.Bands[partner].CellId = FarRegionCell(fixedQuote);
            Check((int)Get(Get(fixedQuote, "harvestLegacyQuote"), "PartnerId") == fixedPartner && !Option(fixedQuote, "share").Enabled,
                "Another eligible arrival cannot silently replace the named recipient after the quote opens.");
        }

        private static void CheckReturnedAidWarGuard()
        {
            foreach (bool enabled in new[] { false, true })
            {
                Game game = Ready(enabled, true); int id = Neighbor(game);
                foreach (int other in game.GuidedFantasyBandIds.Where(n => n != id)) game.Bands[other].Population = 0;
                object state = FantasyState(game, id); Set(state, "Reciprocity", 2); Set(state, "LastAid", -10);
                Invoke(game, "SetFantasyWar", game.Player.Id, id, "Fixture recent feud despite old sentiment");
                Invoke(game, "ChangeFantasyRelation", game.Player.Id, id, 80, "Fixture conciliatory sentiment without a treaty");
                // A hostile band already within meeting distance holds its
                // actual cell while the complete NPC economy/aid tick runs.
                game.Player.Food = 0; game.Bands[id].Food = game.Upkeep(game.Bands[id]) * 5;
                Set(game, "guidedReciprocityCredit", 2); Set(game, "guidedContactChosen", true);
                Invoke(game, "AdvanceGuidedFantasyPeoples");
                int remaining = (int)Get(state, "Reciprocity");
                Check(enabled ? remaining == 2 : remaining == 1,
                    enabled ? "V23 does not repay a remembered favor to a current enemy." : "V22 replay retains its pre-existing aid behavior without the new flag.");
            }
        }

        private static Game Create(bool enabled, bool fantasy)
        {
            Game game = new Game(new GameSettings(73421, LanguageStyle.Flowing, Ancestry.Human, false, "Zholhen") {
                FoundingCulture = CultureTemplateId.Zhol, Pace = HistoryPace.Abstract, Rules = SimulationRules.MobileUnits,
                CulturalPlaceNames = true, SaltEnabled = true, TribesEnabled = true, TerrainTravelEnabled = true,
                BandPersonalitiesEnabled = true, GatheringsEnabled = true, GuidedOpening = true });
            game.EnableGuidedForagerEconomy(); game.EnableGuidedStorage();
            if (fantasy) { game.EnableForestDensity(); game.EnableGuidedFantasyPeoples(); game.EnableFantasyRelations(); }
            game.EnableGuidedAgriculture(); if (enabled) game.EnableGuidedHarvestLegacy(); return game;
        }
        private static void Prepare(Game game)
        {
            game.Turn = 12; game.Player.Food = 400; game.Player.Wood = 60;
            Set(game, "guidedLeadership", "council"); Set(game, "guidedSecondAdviser", "stores");
            Set(game, "guidedHouseholdOfferTurn", Int32.MaxValue); Set(game, "guidedNextHuntOfferTurn", Int32.MaxValue);
            Set(game, "fantasyStoryLastTurn", Int32.MaxValue); Set(game, "guidedContactChosen", true);
            Invoke(game, "SetGuidedInfluence", 12); game.ResolveGuidedDecision("agriculture-intro", "defer");
        }
        private static Game Ready(bool enabled, bool fantasy)
        {
            Game game = Create(enabled, fantasy); Prepare(game); game.GuidedAgricultureAction("start:mixed");
            game.GuidedAgricultureAction("pause:0"); Advance(game, 4); return game;
        }
        private static int Neighbor(Game game)
        {
            int id = game.GuidedDwarfBandId; game.Bands[id].CellId = game.Player.CellId; game.Bands[id].Food = 0;
            Set(FantasyState(game, id), "Met", true); Set(FantasyState(game, id), "Chosen", true);
            typeof(Game).GetProperty("GuidedContactMade").GetSetMethod(true).Invoke(game, new object[] { true });
            Set(game, "guidedContactChosen", true); return id;
        }
        private static void Advance(Game game, int count)
        { for (int i = 0; i < count; i++) { game.Turn++; Invoke(game, "AdvanceGuidedAgriculture"); } }
        private static object Site(Game game) { return ((IEnumerable)Get(game, "agricultureSites")).Cast<object>().Single(); }
        private static object FantasyState(Game game, int id) { return ((IDictionary)Get(game, "guidedFantasy"))[id]; }
        private static string Habitat(Game game, int region) { return (string)Get(((IDictionary)Get(game, "guidedRegionIndex"))[region], "Habitat"); }
        private static int FarRegionCell(Game game)
        { return game.World.Cells.First(c => c.IsLand && c.Terrain != Terrain.Ice && c.RegionId != game.World.Cells[game.Player.CellId].RegionId && !game.World.Cells[game.Player.CellId].Neighbors.Contains(c.Id)).Id; }
        private static GuidedDecisionOption Option(Game game, string id) { return game.PendingGuidedDecision.Options.Single(o => o.Id == id); }
        private static double TotalLocalFood(Game game) { return game.Player.Food + game.GuidedAgricultureSites.Sum(s => s.FoodStored); }
        private static int ReadSkill(Game game, int id, string habitat) { return (int)Invoke(game, "HarvestLegacyPlantSkill", id, habitat); }
        private static void Skill(Game game, int id, string habitat, int amount) { Invoke(game, "SetHarvestLegacyPlantSkill", id, habitat, amount); }
        private static string Snapshot(Game game)
        {
            object quote = Get(game, "harvestLegacyQuote");
            return game.Turn + ":" + game.Influence + ":" + game.GuidedHarvestLegacyOpen + ":" + game.GuidedHarvestLegacyResolved + ":" +
                String.Join("|", game.Bands.Select(b => b.Id + ":" + b.CellId + ":" + b.Population + ":" + b.Food + ":" + b.Wood)) +
                String.Join("|", game.GuidedAgricultureSites.Select(s => s.Id + ":" + s.FoodStored + ":" + s.WoodStored + ":" + s.FoodCapacity + ":" + s.Growing + ":" + s.CompletedHarvests)) +
                String.Join("|", game.GuidedHarvestLegacyNews) + String.Join("|", game.GuidedHarvestGrowingLessons) +
                (quote == null ? "none" : Get(quote, "PartnerId") + ":" + Get(quote, "GiftFood")) +
                ":" + Get(game, "actionRandom") + ":" + Get(game, "ecologyRandom");
        }
        private static object Get(object value, string name) { return value.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(value); }
        private static void Set(object value, string name, object item) { value.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(value, item); }
        private static object Invoke(object value, string name, params object[] args) { return value.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(value, args); }
        private static bool Close(double a, double b) { return Math.Abs(a - b) < .00001; }
        private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); checks++; }
    }
}
