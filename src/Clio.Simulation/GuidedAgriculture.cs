using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Clio.Simulation
{
    public sealed class AgricultureSiteInfo
    {
        public readonly int Id, RegionId, CellId, ReadyTurn, ReturnUntilTurn, SownPopulation, CompletedHarvests;
        public readonly string Practice, Title, RegionName, Status, Description;
        public readonly bool IsHere, Running, Growing;
        public readonly double FoodStored, FoodCapacity, WoodStored, WoodCapacity, ExpectedHarvest, CycleFoodCost, CycleWoodCost, GatherMultiplier;
        internal AgricultureSiteInfo(int id, int region, int cell, string practice, string title, string name, string status,
            string description, bool here, bool running, bool growing, int ready, int until, int people, int harvests,
            double stored, double capacity, double woodStored, double woodCapacity, double expected, double foodCost, double woodCost, double gather)
        {
            Id = id; RegionId = region; CellId = cell; Practice = practice; Title = title; RegionName = name;
            Status = status; Description = description; IsHere = here; Running = running; Growing = growing;
            ReadyTurn = ready; ReturnUntilTurn = until; SownPopulation = people; CompletedHarvests = harvests;
            FoodStored = stored; FoodCapacity = capacity; ExpectedHarvest = expected; CycleFoodCost = foodCost;
            WoodStored = woodStored; WoodCapacity = woodCapacity; CycleWoodCost = woodCost; GatherMultiplier = gather;
        }
    }

    internal sealed class AgriculturePractice
    {
        internal string Id, Title, Description;
        internal int Turns, ReturnWindow, Attendance;
        internal double Seed, SetupWood, CycleWood, Yield, Labor, DryFuel;
    }

    internal sealed class AgricultureSiteState
    {
        internal int Id, Region, Cell, SownPopulation, ReadyTurn, ReturnUntil, Harvests, LearnedHarvests, LastSown = -1;
        internal string Practice;
        internal bool Running = true, Growing, Abandoned;
        internal double Food, Capacity, Wood, WoodCapacity, Gross, Suitability, SeedCost, WoodCost, LastHarvest, Attendance;
    }

    // A small regional production system. Reads are pure. End-turn settlement
    // happens after household meals, into a physically separate local store;
    // neither a harvest nor departure writes into a distant band's inventory.
    public sealed partial class Game
    {
        public bool GuidedAgricultureEnabled { get; private set; }
        public bool GuidedAgricultureIntroduced { get; private set; }
        private readonly List<AgricultureSiteState> agricultureSites = new List<AgricultureSiteState>();
        private readonly List<string> agricultureNews = new List<string>();
        private int agricultureLastTurn = -1, agricultureLastProvisionTurn = -1, agricultureLastDecisionTurn = -10, agricultureHarvestKnowledge, agricultureNextId;
        private static readonly AgriculturePractice[] agriculturePractices = new[] {
            new AgriculturePractice { Id = "tending", Title = "Tend wild stands", Description = "Protect useful wild plants and return for their yield. Travel remains practical.",
                Turns = 4, ReturnWindow = 5, Attendance = 0, Seed = .20, SetupWood = 4, CycleWood = 1, Yield = 3.3, Labor = .98, DryFuel = 4 },
            new AgriculturePractice { Id = "mixed", Title = "Seasonal mixed plots", Description = "Keep gathering beside small plots. One turn here gives the crop its full care.",
                Turns = 4, ReturnWindow = 4, Attendance = 1, Seed = .55, SetupWood = 9, CycleWood = 3, Yield = 5.2, Labor = .90, DryFuel = 8 },
            new AgriculturePractice { Id = "fields", Title = "Stay with the fields", Description = "Work larger fields. Three turns here give full care; gathering becomes less productive.",
                Turns = 5, ReturnWindow = 3, Attendance = 3, Seed = 1.0, SetupWood = 18, CycleWood = 6, Yield = 8.0, Labor = .72, DryFuel = 12 }
        };

        public string EnableGuidedAgriculture()
        {
            if (GuidedAgricultureEnabled) return "Tending and cultivation are already part of this story.";
            if (!GuidedOpening || !GuidedForagerEconomy || !GuidedStorageEnabled || Turn != 1)
                return "Start a new guided story to explore tending and cultivation.";
            GuidedAgricultureEnabled = true;
            return "From turn 12, cultivation can be tried alongside gathering. Mobile life remains available.";
        }

        public string[] GuidedAgricultureNews { get { return agricultureNews.ToArray(); } }
        public string GuidedAgricultureSummary
        {
            get
            {
                if (!GuidedAgricultureEnabled) return "This story retains its original gathering economy.";
                if (!GuidedAgricultureIntroduced) return "After the first lessons, your people may experiment with tending and cultivation.";
                int active = agricultureSites.Count(s => !s.Abandoned);
                if (active == 0) return "Your people remain mobile. Tending, mixed plots and fields can be tried when you choose.";
                double food = agricultureSites.Where(s => !s.Abandoned).Sum(s => s.Food);
                return active + " cultivated " + (active == 1 ? "place" : "places") + "; " + GuidedNumber(food) +
                    " food in local stores. While here, households draw two turns of meals and fuel automatically before turn-end accounting. " +
                    agricultureHarvestKnowledge + " harvests remembered.";
            }
        }

        public AgricultureSiteInfo[] GuidedAgricultureSites
        {
            get
            {
                if (!GuidedAgricultureEnabled) return new AgricultureSiteInfo[0];
                return agricultureSites.Where(s => !s.Abandoned).OrderBy(s => s.Id).Select(AgricultureSnapshot).ToArray();
            }
        }

        private AgricultureSiteInfo AgricultureSnapshot(AgricultureSiteState site)
        {
            AgriculturePractice practice = AgriculturePracticeFor(site.Practice);
            bool here = World.Cells[Player.CellId].RegionId == site.Region;
            string status = site.Growing ? "Growing" : site.Food > .01 || site.Wood > .01 ? "Harvest stored" : site.Running ? "Awaiting supplies" : "Paused";
            string description = practice.Description + " " +
                (site.Growing ? "Expected harvest around turn " + site.ReadyTurn + "; weather and attendance affect the yield. " : "") +
                (site.Food > .01 ? "Local food is best collected by turn " + site.ReturnUntil + "; older stores lose 20% each turn. " : "") +
                "Running practice replants only while you are here, using local seed and fuel first, then carried supplies above a two-turn reserve. " +
                "While here, the household automatically draws up to two turns of food and fuel before each night's accounts. Collect manually to carry more before travelling. " +
                "Harvested stalks and prunings provide dry fuel, counted in the existing wood stock. " +
                "Growing crops leave " + Math.Round(practice.Labor * 100) + "% of ordinary gathering output available here.";
            return new AgricultureSiteInfo(site.Id, site.Region, site.Cell, site.Practice, practice.Title,
                GuidedRegionDisplayName(site.Region), status, description, here, site.Running, site.Growing,
                site.ReadyTurn, site.ReturnUntil, site.SownPopulation, site.Harvests, site.Food, site.Capacity, site.Wood, site.WoodCapacity,
                site.Growing ? Math.Round(site.Gross * site.Suitability) : site.LastHarvest, AgricultureNextSeedCost(site.Region, practice), site.WoodCost, practice.Labor);
        }

        public GuidedDecisionOption[] GuidedAgricultureOptions
        {
            get
            {
                if (!GuidedAgricultureEnabled || !GuidedAgricultureIntroduced || IsOver) return new GuidedDecisionOption[0];
                List<GuidedDecisionOption> result = new List<GuidedDecisionOption>();
                foreach (AgriculturePractice practice in agriculturePractices) result.Add(AgricultureStartOption(practice, false));
                foreach (AgricultureSiteState site in agricultureSites.Where(s => !s.Abandoned).OrderBy(s => s.Id))
                {
                    string location = GuidedRegionDisplayName(site.Region), reason;
                    foreach (string action in new[] { "collect", site.Running ? "pause" : "resume", "abandon" })
                    {
                        reason = AgricultureSiteActionReason(site, action);
                        string title = action == "collect" ? "Collect the local harvest" : action == "pause" ? "Pause future planting" :
                            action == "resume" ? "Resume this practice" : "Leave this site behind";
                        string effect = action == "collect" ? "No influence cost. Collect food and dry fuel into available carrying room; the rest stays here." :
                            action == "pause" ? "No cost. Existing crops continue growing; no automatic replanting." :
                            action == "resume" ? "No influence cost. Future planting uses seed food and wood while you are here." :
                            "No cost. Fields and local food are left behind; learned knowledge remains.";
                        result.Add(new GuidedDecisionOption(action + ":" + site.Id, title + " / " + location,
                            AgriculturePracticeFor(site.Practice).Title, effect + (reason.Length > 0 ? " " + reason : ""), reason.Length == 0));
                    }
                }
                return result.ToArray();
            }
        }

        private static AgriculturePractice AgriculturePracticeFor(string id)
        { return agriculturePractices.FirstOrDefault(p => p.Id == id); }

        private double AgricultureSeedCost(AgriculturePractice practice)
        { return AgricultureNextSeedCost(World.Cells[Player.CellId].RegionId, practice); }

        // Forecast the next cycle for today's household. The lesson follows
        // the site's habitat even when inspected remotely; already paid seed
        // remains recorded separately in AgricultureSiteState.SeedCost.
        private double AgricultureNextSeedCost(int region, AgriculturePractice practice)
        { return GuidedHarvestLegacySeedCost(region, Math.Ceiling(Math.Max(1, Upkeep(Player)) * practice.Seed)); }

        private bool AgricultureWoodlandRest(int region)
        { return FantasyCommitmentsEnabled && fantasyCommitments.Values.Any(p => p.Kind == "stewardship" && p.Region == region && FantasyCommitmentOpen(p)); }

        private string AgricultureStartReason(AgriculturePractice practice)
        {
            if (practice == null) return "Choose tending, mixed plots or fields.";
            if (!GuidedAgricultureEnabled || Turn < 12) return "Cultivation can be considered from turn 12.";
            if (IsOver || BattleLocked) return "Finish the current battle before changing the household's work.";
            if (Influence < 1) return "This investment needs one influence.";
            int region = World.Cells[Player.CellId].RegionId;
            if (agricultureSites.Any(s => !s.Abandoned && s.Region == region)) return "A practice already occupies this region. Manage or abandon it before replacing it.";
            if (agricultureSites.Count(s => !s.Abandoned) >= 3) return "Your household can maintain at most three cultivated places.";
            if (AgricultureWoodlandRest(region)) return "These woods are promised a rest. Fulfil or abandon that promise before cultivating here.";
            if (Player.Food < AgricultureSeedCost(practice) + Upkeep(Player)) return "Keep one turn of meals after setting aside the seed food.";
            if (Player.Wood < practice.SetupWood) return "This practice needs " + GuidedNumber(practice.SetupWood) + " wood to establish.";
            return "";
        }

        private GuidedDecisionOption AgricultureStartOption(AgriculturePractice practice, bool intro)
        {
            string reason = AgricultureStartReason(practice);
            double estimate = Math.Round(Math.Max(1, Upkeep(Player)) * practice.Yield * AgricultureSuitability(World.Cells[Player.CellId].RegionId, practice));
            string effect = "1 influence, " + GuidedNumber(AgricultureSeedCost(practice)) + " food, " + GuidedNumber(practice.SetupWood) +
                " wood. About " + GuidedNumber(estimate) + " local food in " + practice.Turns + " turns. " +
                "Replant: " + GuidedNumber(AgricultureSeedCost(practice)) + " food + " + GuidedNumber(practice.CycleWood) +
                " wood; " + Math.Round(practice.Labor * 100) + "% gathering.";
            return new GuidedDecisionOption(intro ? practice.Id : "start:" + practice.Id, practice.Title,
                practice.Description, (reason.Length > 0 ? reason + " " : "") + effect, reason.Length == 0);
        }

        private GuidedDecision PendingGuidedAgricultureDecision()
        {
            if (!GuidedAgricultureEnabled || GuidedAgricultureIntroduced || Turn < 12 || guidedSecondAdviser.Length == 0 ||
                Turn - agricultureLastDecisionTurn < 2) return null;
            List<GuidedDecisionOption> choices = agriculturePractices.Select(p => AgricultureStartOption(p, true)).ToList();
            choices.Add(new GuidedDecisionOption("defer", "Keep following the land", "Continue gathering and travelling. These experiments remain available later.",
                "No cost and no lost knowledge. Mobile gathering keeps its existing strengths."));
            return new GuidedDecision("agriculture-intro", "What if we helped the useful plants return?",
                "Some households have noticed that plants flourish where useful seed is left and competing growth is cleared. " +
                "We could tend a returning place, sow plots beside our gathering routes, or commit more labor to fields. " +
                "A harvest takes time. The crop and its store stay on this land when we travel; becoming farmers is a choice, not our inevitable next rank.", choices.ToArray());
        }

        private string ResolveGuidedAgricultureDecision(string option)
        {
            GuidedAgricultureIntroduced = true;
            ApplyGuidedIdeologyEffect("agriculture-intro", option);
            if (option == "defer") return "The band keeps its gathering routes. Cultivation can be reconsidered through People & land whenever you choose.";
            return StartGuidedAgriculture(AgriculturePracticeFor(option));
        }

        public string GuidedAgricultureAction(string actionId)
        {
            if (!GuidedAgricultureEnabled || !GuidedAgricultureIntroduced) return "Hear the first cultivation discussion before changing these practices.";
            if (IsOver || BattleLocked) return "Finish the current battle before changing the household's work.";
            if (PendingGuidedDecision != null) return "Answer the current decision first.";
            if (actionId == null) return "Choose a cultivation order.";
            ResetGuidedStorageReport();
            string result;
            if (actionId.StartsWith("start:", StringComparison.Ordinal))
            {
                AgriculturePractice practice = AgriculturePracticeFor(actionId.Substring(6));
                string reason = AgricultureStartReason(practice); if (reason.Length > 0) return reason;
                result = StartGuidedAgriculture(practice);
            }
            else
            {
                string[] parts = actionId.Split(':'); int id;
                if (parts.Length != 2 || !Int32.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out id)) return "Choose an existing cultivated place.";
                AgricultureSiteState site = agricultureSites.FirstOrDefault(s => s.Id == id && !s.Abandoned);
                if (site == null) return "That cultivated place is no longer maintained.";
                string action = parts[0], reason = AgricultureSiteActionReason(site, action); if (reason.Length > 0) return reason;
                if (action == "collect")
                {
                    GuidedStorageGain gain = CollectAgricultureFood(site);
                    result = "Collected " + GuidedNumber(gain.Food) + " food and " + GuidedNumber(gain.Wood) + " dry fuel (wood) from the local store. " +
                        GuidedNumber(site.Food) + " food and " + GuidedNumber(site.Wood) + " wood remain here.";
                }
                else if (action == "pause") { site.Running = false; result = "Future planting is paused at " + GuidedRegionDisplayName(site.Region) + ". Existing crops and local stores remain."; }
                else if (action == "resume") { site.Running = true; result = "The household will plant again here when food and wood can be spared after its meals."; }
                else { site.Abandoned = true; agricultureSites.Remove(site); result = "The site is left behind. Your people retain what they learned."; }
            }
            AgricultureRemember(result); return result;
        }

        private string AgricultureSiteActionReason(AgricultureSiteState site, string action)
        {
            if (IsOver || BattleLocked) return "Finish the current battle first.";
            if (action != "collect" && action != "pause" && action != "resume" && action != "abandon") return "Choose collect, pause, resume or abandon.";
            if (action != "pause" && action != "abandon" && World.Cells[Player.CellId].RegionId != site.Region) return "Return to this region first; its resources stay on the land.";
            if (action == "collect" && site.Food < .01 && site.Wood < .01) return "There is no harvest in this local store yet.";
            if (action == "collect")
            {
                GuidedStorageGain gain = GuidedStorageForecast(Player.Id, site.Food, 0, site.Wood);
                if (gain.Food < .01 && gain.Wood < .01) return "Your household has no carrying room for this harvest. The remainder stays here.";
            }
            if (action == "resume" && AgricultureWoodlandRest(site.Region)) return "The woodland rest promise must be resolved before planting resumes.";
            return "";
        }

        private string StartGuidedAgriculture(AgriculturePractice practice)
        {
            string reason = AgricultureStartReason(practice); if (reason.Length > 0) return reason;
            int region = World.Cells[Player.CellId].RegionId;
            AgricultureSiteState site = new AgricultureSiteState { Id = agricultureNextId++, Region = region, Cell = Player.CellId,
                Practice = practice.Id, Suitability = AgricultureSuitability(region, practice) };
            agricultureSites.Add(site);
            Player.Wood -= practice.SetupWood;
            SetGuidedInfluence(Influence - 1);
            SowGuidedAgriculture(site, false);
            // Initial investment also buys the bounded, immovable local store.
            site.Capacity = Math.Round(site.Gross * 1.35 * (Known("stores") ? 1.15 : 1));
            site.WoodCapacity = Math.Max(4, practice.DryFuel * site.SownPopulation / 50.0 * 2);
            string result = practice.Title + " begins in " + GuidedRegionDisplayName(region) + ". " +
                GuidedNumber(site.SeedCost) + " food, " + GuidedNumber(practice.SetupWood) + " wood and 1 influence invested. " +
                "The first local harvest is expected around turn " + site.ReadyTurn + ".";
            return result;
        }

        private void SowGuidedAgriculture(AgricultureSiteState site, bool recurring)
        {
            AgriculturePractice practice = AgriculturePracticeFor(site.Practice);
            site.SownPopulation = Player.Population;
            site.SeedCost = AgricultureSeedCost(practice); site.WoodCost = practice.CycleWood;
            double localSeed = recurring ? Math.Min(site.Food, site.SeedCost) : 0;
            double localWood = recurring ? Math.Min(site.Wood, site.WoodCost) : 0;
            site.Food -= localSeed; Player.Food -= site.SeedCost - localSeed;
            if (recurring) { site.Wood -= localWood; Player.Wood -= site.WoodCost - localWood; }
            GuidedPreservedFood = Math.Min(GuidedPreservedFood, Math.Max(0, Player.Food));
            site.Gross = Math.Max(1, Upkeep(Player)) * practice.Yield * (1 + Math.Min(3, agricultureHarvestKnowledge) * .04);
            site.Growing = true; site.Attendance = 0; site.LastSown = Turn; site.ReadyTurn = Turn + practice.Turns;
            CaptureGuidedHarvestLegacySowing(site);
        }

        private double AgricultureSuitability(int region, AgriculturePractice practice)
        {
            Cell[] cells = GuidedIndexedRegionCells(region); if (cells.Length == 0) return .5;
            double moisture = cells.Average(c => c.Moisture), warmth = cells.Average(c => c.Temperature), forage = cells.Average(c => c.Forage);
            double value = practice.Id == "tending" ? .75 + forage * .4 :
                .55 + Math.Min(.35, moisture * .5) + Math.Min(.2, warmth * .3);
            if (practice.Id == "fields") value -= cells.Count(c => c.Terrain == Terrain.Mountains) / (double)cells.Length * .25;
            return Math.Max(.5, Math.Min(1.15, value));
        }

        internal double GuidedAgricultureGatherMultiplier
        {
            get
            {
                if (!GuidedAgricultureEnabled) return 1;
                AgricultureSiteState site = agricultureSites.FirstOrDefault(s => !s.Abandoned && s.Growing && s.Region == World.Cells[Player.CellId].RegionId);
                return site == null ? 1 : AgriculturePracticeFor(site.Practice).Labor;
            }
        }

        private GuidedStorageGain CollectAgricultureFood(AgricultureSiteState site)
        {
            if (World.Cells[Player.CellId].RegionId != site.Region) return new GuidedStorageGain(0, 0, 0, 0, 0, 0);
            LearnGuidedAgricultureHarvest(site);
            // Offer only what fits: leaving food in a local store is not a
            // rejected resource gain and must not appear as storage wastage.
            GuidedStorageGain amount = GuidedStorageForecast(Player.Id, site.Food, 0, site.Wood);
            GuidedStorageGain kept = StoreGuidedResources(Player, amount.Food, 0, amount.Wood);
            site.Food = Math.Max(0, site.Food - kept.Food); site.Wood = Math.Max(0, site.Wood - kept.Wood); return kept;
        }

        private GuidedStorageGain CollectGuidedAgricultureHere()
        {
            double food = 0, wood = 0;
            foreach (AgricultureSiteState site in agricultureSites.Where(s => !s.Abandoned && s.Region == World.Cells[Player.CellId].RegionId))
            { GuidedStorageGain gain = CollectAgricultureFood(site); food += gain.Food; wood += gain.Wood; }
            return new GuidedStorageGain(food, 0, wood, food, 0, wood);
        }

        private void PrepareGuidedAgricultureHousehold()
        {
            if (!GuidedAgricultureEnabled || IsOver || BattleLocked || agricultureLastProvisionTurn == Turn) return;
            agricultureLastProvisionTurn = Turn;
            double food = 0, wood = 0;
            foreach (AgricultureSiteState site in agricultureSites.Where(s => !s.Abandoned && s.Region == World.Cells[Player.CellId].RegionId))
            {
                // Draw the actual dry fuel first, then use the household's
                // corresponding cooked/uncooked food need for its meal buffer.
                double wantedWood = Math.Min(site.Wood, Math.Max(0, WoodEconomy.FuelNeed(Player) * 2 - Player.Wood));
                double carriedWood = GuidedStorageForecast(Player.Id, 0, 0, wantedWood).Wood;
                if (carriedWood > 0)
                {
                    carriedWood = StoreGuidedResources(Player, 0, 0, carriedWood).Wood;
                    site.Wood = Math.Max(0, site.Wood - carriedWood); wood += carriedWood;
                }
                double wantedFood = Math.Min(site.Food, Math.Max(0, Upkeep(Player) * 2 - Player.Food));
                double carriedFood = GuidedStorageForecast(Player.Id, wantedFood, 0, 0).Food;
                if (carriedFood > 0)
                {
                    carriedFood = StoreGuidedResources(Player, carriedFood, 0, 0).Food;
                    site.Food = Math.Max(0, site.Food - carriedFood); food += carriedFood;
                }
            }
            if (food > 0 || wood > 0) AgricultureRemember("Households draw " + GuidedNumber(food) + " food and " + GuidedNumber(wood) +
                " dry fuel (wood) from their local store before the night's meals. No influence is spent.");
        }

        private void AdvanceGuidedAgriculture()
        {
            if (!GuidedAgricultureEnabled || IsOver || agricultureLastTurn == Turn) return;
            agricultureLastTurn = Turn;
            foreach (AgricultureSiteState site in agricultureSites.Where(s => !s.Abandoned).OrderBy(s => s.Id))
            {
                AgriculturePractice practice = AgriculturePracticeFor(site.Practice);
                bool here = World.Cells[Player.CellId].RegionId == site.Region;
                if (here) LearnGuidedAgricultureHarvest(site);
                if (site.Food > 0 && Turn > site.ReturnUntil)
                {
                    site.Food = Math.Round(site.Food * .8, 1);
                    if (site.Food < .1) site.Food = 0;
                    if (Turn == site.ReturnUntil + 1) AgricultureRemember("The older harvest in " + GuidedRegionDisplayName(site.Region) + " is deteriorating. Return soon; local stores lose 20% each turn after their collection window.");
                }
                if (site.Growing)
                {
                    if (here) site.Attendance += Math.Min(1, Player.Population / (double)Math.Max(1, site.SownPopulation));
                    if (Turn >= site.ReadyTurn)
                    {
                        double care = practice.Attendance == 0 ? 1 : .35 + .65 * Math.Min(1, site.Attendance / (double)practice.Attendance);
                        // A regional weather interval is shared by all practices;
                        // no per-read or per-plot global random draw is consumed.
                        uint weather = PersonalityHash(Seed, site.Region, site.ReadyTurn / 3 + 9001);
                        double conditions = SeasonFactor * (weather % 7 == 0 ? .65 : 1);
                        double harvest = Math.Round(site.Gross * site.Suitability * care * conditions);
                        double kept = Math.Min(harvest, Math.Max(0, site.Capacity - site.Food));
                        double fuel = Math.Min(Math.Round(practice.DryFuel * site.SownPopulation / 50.0 * care * conditions, 1), Math.Max(0, site.WoodCapacity - site.Wood));
                        site.Wood += fuel;
                        int window = Turn + GuidedHarvestLegacyReturnWindow(site, practice.ReturnWindow);
                        site.ReturnUntil = site.Food > .01 ? Math.Min(site.ReturnUntil, window) : window;
                        site.Food += kept; site.LastHarvest = harvest; site.Growing = false; site.Harvests++;
                        if (here) LearnGuidedAgricultureHarvest(site);
                        AgricultureRemember(AgriculturePracticeFor(site.Practice).Title + " yielded " + GuidedNumber(kept) + " food in " +
                            GuidedRegionDisplayName(site.Region) + ", with " + GuidedNumber(fuel) + " dry fuel counted as wood. It remains in the local store until collected." +
                            (harvest > kept ? " " + GuidedNumber(harvest - kept) + " did not fit." : "") +
                            (care < .99 ? " Absence reduced this harvest." : "") + (conditions < .8 ? " Poor growing conditions reduced the crop." : ""));
                    }
                }
                // A standing practice is not an unattended food factory. It
                // waits for the household, room in its local store and spare
                // seed/fuel, and starts at most one cycle in an end-turn tick.
                if (site.Running && !site.Growing && here && site.LastSown < Turn && site.Food <= site.Capacity * .35 &&
                    !AgricultureWoodlandRest(site.Region) &&
                    site.Food + Math.Max(0, Player.Food - Upkeep(Player) * 2) >= AgricultureSeedCost(practice) &&
                    site.Wood + Math.Max(0, Player.Wood - WoodEconomy.FuelNeed(Player) * 2) >= practice.CycleWood)
                {
                    SowGuidedAgriculture(site, true);
                    AgricultureRemember("A new cycle begins at " + GuidedRegionDisplayName(site.Region) + ": " +
                        GuidedNumber(site.SeedCost) + " food and " + GuidedNumber(site.WoodCost) + " wood invested; harvest expected around turn " + site.ReadyTurn + ".");
                }
            }
        }

        private void LearnGuidedAgricultureHarvest(AgricultureSiteState site)
        {
            // Ripening beyond the horizon does not teach absent households.
            int learned = Math.Max(0, site.Harvests - site.LearnedHarvests);
            if (learned == 0) return;
            agricultureHarvestKnowledge = Math.Min(12, agricultureHarvestKnowledge + learned);
            site.LearnedHarvests = site.Harvests;
            ObservedGuidedHarvestLegacy(site);
        }

        private void AgricultureRemember(string message)
        {
            string line = "Turn " + Turn + ": " + message;
            agricultureNews.Add(line); while (agricultureNews.Count > 48) agricultureNews.RemoveAt(0);
            Log(message);
        }
    }
}
