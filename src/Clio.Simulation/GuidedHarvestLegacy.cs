using System;
using System.Collections.Generic;
using System.Linq;

namespace Clio.Simulation
{
    // A recorded opening fixes the price and the actual partner. Rendering
    // never chooses a recipient, creates an offer or advances the simulation.
    internal sealed class GuidedHarvestLegacyQuote
    {
        internal int SiteId, RegionId, PartnerId = -1, LearnerId = -1, SkillBefore, SkillAfter;
        internal string Habitat, DecisionId;
        internal double Upkeep, TeachingFood, GiftFood, StoreCapacity;
    }

    public sealed partial class Game
    {
        public bool GuidedHarvestLegacyEnabled { get; private set; }
        public bool GuidedHarvestLegacyOpen { get { return harvestLegacyQuote != null; } }
        public bool GuidedHarvestLegacyResolved { get { return harvestLegacyConsumed; } }
        private int harvestLegacySite = -1, harvestLegacyRegion = -1, harvestLegacyObservedTurn = -1;
        private string harvestLegacyHabitat = "", harvestLegacyResolution = "";
        private bool harvestLegacyConsumed;
        private GuidedHarvestLegacyQuote harvestLegacyQuote;
        private readonly HashSet<string> harvestGrowingLessons = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<int> harvestImprovedStores = new HashSet<int>();
        private readonly Dictionary<int, bool> harvestSowingLessons = new Dictionary<int, bool>();
        private readonly List<string> harvestLegacyNews = new List<string>();

        public string EnableGuidedHarvestLegacy()
        {
            if (GuidedHarvestLegacyEnabled) return "Your people already consider what a harvest can leave behind.";
            if (!GuidedAgricultureEnabled || Turn != 1) return "Begin a new cultivation story to consider a harvest's lasting possibilities.";
            GuidedHarvestLegacyEnabled = true;
            return "After observing a successful harvest, your people may invest in portable knowledge, a local store, or a neighboring relationship.";
        }

        public bool GuidedHarvestLegacyAvailable
        {
            get { return GuidedHarvestLegacyEnabled && !harvestLegacyConsumed && !IsOver && harvestLegacySite >= 0 && Turn >= 16; }
        }
        public string[] GuidedHarvestLegacyNews { get { return harvestLegacyNews.ToArray(); } }
        public string[] GuidedHarvestGrowingLessons { get { return harvestGrowingLessons.OrderBy(h => h, StringComparer.Ordinal).ToArray(); } }
        public bool GuidedHarvestLegacyStoreImproved(int siteId)
        { return GuidedHarvestLegacyEnabled && harvestImprovedStores.Contains(siteId); }

        public string GuidedHarvestLegacySummary
        {
            get
            {
                if (!GuidedHarvestLegacyEnabled) return "This story keeps its original cultivation knowledge rules.";
                if (harvestLegacyConsumed) return harvestLegacyResolution;
                if (harvestLegacySite < 0) return "An observed successful harvest may leave a choice about knowledge, a returning place, or a relationship.";
                if (!GuidedHarvestLegacyAvailable) return "Your first observed harvest is remembered. Consider its lasting possibilities from turn 16.";
                return "What should this harvest leave behind? Consider teaching, a better local store, or sharing with a nearby peaceful people. This discussion is optional.";
            }
        }

        // Wire only after LearnGuidedAgricultureHarvest records the observed
        // harvest. Merely ripening outside the player's region is insufficient.
        internal void ObservedGuidedHarvestLegacy(AgricultureSiteState site)
        {
            if (!GuidedHarvestLegacyEnabled || harvestLegacySite >= 0 || harvestLegacyConsumed || site == null || site.Abandoned ||
                site.Harvests <= 0 || site.LearnedHarvests <= 0 || site.LastHarvest <= 0 ||
                World.Cells[Player.CellId].RegionId != site.Region) return;
            GuidedRegionProfile region;
            if (!guidedRegionIndex.TryGetValue(site.Region, out region)) return;
            harvestLegacySite = site.Id; harvestLegacyRegion = site.Region; harvestLegacyHabitat = region.Habitat;
            harvestLegacyObservedTurn = Turn;
            RememberGuidedHarvestLegacy("The first harvest is remembered in " + GuidedRegionDisplayName(site.Region) +
                ". Consider what it should leave behind: knowledge, a stronger returning place, or a relationship. The choice can wait.");
        }

        public string OpenGuidedHarvestLegacy()
        {
            if (GuidedHarvestLegacyOpen) return "The harvest discussion is already open.";
            if (!GuidedHarvestLegacyAvailable) return GuidedHarvestLegacySummary;
            if (BattleLocked) return "Finish the battle before opening the harvest discussion.";
            if (PendingGuidedDecision != null) return "Answer the current decision before opening another discussion.";
            GuidedHarvestLegacyQuote quote = CreateGuidedHarvestLegacyQuote();
            if (!GuidedHarvestLegacyOptions(quote).Any(o => o.Enabled))
                return "None of these investments is available with the present supplies and contacts. The discussion can wait; continue your turn.";
            harvestLegacyQuote = quote;
            return "What should this harvest leave behind? The quoted prices and named partner remain fixed until you choose or postpone.";
        }

        public string PostponeGuidedHarvestLegacy()
        {
            if (!GuidedHarvestLegacyEnabled || harvestLegacyQuote == null) return "No harvest discussion is open.";
            harvestLegacyQuote = null;
            return "The harvest's possibilities remain in your reports. Continue gathering, travelling or ending the turn; no choice or payment was made.";
        }

        internal GuidedDecision PendingGuidedHarvestLegacyDecision
        {
            get
            {
                GuidedHarvestLegacyQuote quote = harvestLegacyQuote;
                if (!GuidedHarvestLegacyEnabled || quote == null || harvestLegacyConsumed || IsOver || BattleLocked) return null;
                return new GuidedDecision(quote.DecisionId, "What should this harvest leave behind?",
                    "The food will be eaten. The useful question is what remains afterward. Some households want to teach the work so it can travel with us. " +
                    "Others would strengthen this returning place. A shared meal could also give another people a reason to remember us. " +
                    "Our experience concerns " + quote.Habitat + "; unfamiliar country will still have different possibilities.", GuidedHarvestLegacyOptions(quote));
            }
        }

        private GuidedHarvestLegacyQuote CreateGuidedHarvestLegacyQuote()
        {
            double upkeep = Math.Max(1, Upkeep(Player));
            GuidedHarvestLegacyQuote quote = new GuidedHarvestLegacyQuote { SiteId = harvestLegacySite, RegionId = harvestLegacyRegion,
                Habitat = harvestLegacyHabitat, DecisionId = "harvest-legacy:" + harvestLegacySite, Upkeep = upkeep,
                TeachingFood = Math.Ceiling(upkeep * .25), StoreCapacity = upkeep * 2 };
            double minimum = Math.Max(10, Math.Ceiling(upkeep * .25));
            foreach (int id in GuidedFantasyBandIds.Where(HarvestLegacyPeacefulNeighbor)
                .OrderBy(id => Bands[id].CellId == Player.CellId ? 0 : 1).ThenBy(id => id))
            {
                double food = Math.Min(Math.Ceiling(upkeep * .75), HarvestLegacyAvailableFood(quote));
                food = GuidedStorageForecast(id, food, 0, 0).Food;
                if (food + .000001 < minimum) continue;
                quote.PartnerId = id; quote.GiftFood = food;
                int ours = HarvestLegacyPlantSkill(Player.Id, quote.Habitat), theirs = HarvestLegacyPlantSkill(id, quote.Habitat);
                if (ours != theirs)
                {
                    quote.LearnerId = ours < theirs ? Player.Id : id;
                    quote.SkillBefore = Math.Min(ours, theirs); quote.SkillAfter = Math.Min(6, quote.SkillBefore + 1);
                }
                break;
            }
            return quote;
        }

        private AgricultureSiteState HarvestLegacySiteFor(GuidedHarvestLegacyQuote quote)
        { return agricultureSites.FirstOrDefault(s => !s.Abandoned && s.Id == quote.SiteId && s.Region == quote.RegionId); }
        private AgricultureSiteState HarvestLegacyAccessibleSite(GuidedHarvestLegacyQuote quote)
        { return World.Cells[Player.CellId].RegionId == quote.RegionId ? HarvestLegacySiteFor(quote) : null; }
        private double HarvestLegacyAvailableFood(GuidedHarvestLegacyQuote quote)
        {
            AgricultureSiteState site = HarvestLegacyAccessibleSite(quote);
            return Math.Max(0, Player.Food + (site == null ? 0 : site.Food) - Upkeep(Player) * 2);
        }
        private double HarvestLegacyAvailableWood(GuidedHarvestLegacyQuote quote)
        {
            AgricultureSiteState site = HarvestLegacyAccessibleSite(quote);
            return Math.Max(0, Player.Wood + (site == null ? 0 : site.Wood) - WoodEconomy.FuelNeed(Player) * 2);
        }
        private bool HarvestLegacyPeacefulNeighbor(int id)
        {
            GuidedFantasyState state;
            if (!FantasyRelationsEnabled || id < 0 || id >= Bands.Count || Bands[id].Population <= 0 ||
                !guidedFantasy.TryGetValue(id, out state) || !state.Met || !state.Chosen || !GuidedBandsWithinMeetingDistance(Player.Id, id)) return false;
            FantasyRelationInfo relation = FantasyRelationship(Player.Id, id);
            return relation != null && !relation.AtWar;
        }

        private string HarvestLegacyChoiceReason(GuidedHarvestLegacyQuote quote, string option)
        {
            if (!GuidedHarvestLegacyEnabled || harvestLegacyConsumed || IsOver) return "This harvest discussion is no longer available.";
            if (BattleLocked) return "Finish the battle first.";
            if (Influence < 1) return "Keep one influence for this investment, or postpone and continue the turn.";
            if (option == "teach")
            {
                if (harvestGrowingLessons.Contains(quote.Habitat)) return "Your people already know this growing lesson. No duplicate lesson can be purchased.";
                if (HarvestLegacyAvailableFood(quote) + .000001 < quote.TeachingFood) return "Keep two turns of meals after paying for the teaching meal.";
            }
            else if (option == "store")
            {
                AgricultureSiteState site = HarvestLegacyAccessibleSite(quote);
                if (site == null) return "Return to the original cultivated site to improve its fixed local store.";
                if (harvestImprovedStores.Contains(site.Id)) return "This store already has the harvest investment. It cannot be added twice.";
                if (HarvestLegacyAvailableWood(quote) + .000001 < 12) return "The work needs 12 accessible wood beyond two turns of household fuel.";
            }
            else if (option == "share")
            {
                if (quote.PartnerId < 0) return "No known, nearby peaceful band could receive a meaningful gift when this discussion opened. Postpone to seek another opportunity.";
                if (!HarvestLegacyPeacefulNeighbor(quote.PartnerId)) return "The named partner is no longer a living peaceful neighbor within meeting distance. Postpone to consider a current offer.";
                if (HarvestLegacyAvailableFood(quote) + .000001 < quote.GiftFood) return "The quoted gift must leave two turns of food accessible to your household.";
                if (GuidedStorageForecast(quote.PartnerId, quote.GiftFood, 0, 0).Food + .000001 < quote.GiftFood)
                    return "The named partner no longer has room for the quoted food. No payment or favor will be created.";
                int ours = HarvestLegacyPlantSkill(Player.Id, quote.Habitat), theirs = HarvestLegacyPlantSkill(quote.PartnerId, quote.Habitat);
                int learner = ours == theirs ? -1 : ours < theirs ? Player.Id : quote.PartnerId;
                if (learner != quote.LearnerId || learner >= 0 && Math.Min(ours, theirs) != quote.SkillBefore)
                    return "The shared knowledge has changed since this quote. Postpone and reopen to see the actual lesson.";
            }
            else return "Choose teaching, a local store, or a shared harvest.";
            return "";
        }

        private GuidedDecisionOption[] GuidedHarvestLegacyOptions(GuidedHarvestLegacyQuote quote)
        {
            List<GuidedDecisionOption> options = new List<GuidedDecisionOption>();
            string[] ids = { "teach", "store", "share" };
            string[] titles = { "Teach the growers", "Improve the local store", "Share food and knowledge" };
            AgricultureSiteState store = HarvestLegacySiteFor(quote);
            string[] descriptions = {
                "Carry a lesson to similar habitats. Pay locally first, then from packs. Existing crops and stored-food age stay unchanged.",
                store == null ? "The original local store has been left behind. Extra room belongs to a fixed place." :
                    "Stored " + GuidedNumber(store.Food) + " / " + GuidedNumber(store.Capacity) + " food here. Extra room helps only when this store fills; it stays in this place.",
                quote.PartnerId < 0 ? "A shared harvest needs a real nearby, peaceful recipient." : "Share with " + Bands[quote.PartnerId].Name + ". " +
                    (quote.LearnerId < 0 ? "Our plant knowledge is equal. " :
                    (quote.LearnerId == Player.Id ? "We learn " : "They learn ") + quote.Habitat + " " + quote.SkillBefore + " to " + quote.SkillAfter + ". ") +
                    "Aid later depends on need, surplus, peace and proximity."
            };
            string[] effects = {
                "1 influence + " + GuidedNumber(quote.TeachingFood) + " food. Future " + quote.Habitat + " sowings: 20% less seed (rounded up), +1 collection turn.",
                "1 influence + 12 wood. +" + GuidedNumber(quote.StoreCapacity) + " local food capacity here. No extra food or portable carrying room.",
                quote.PartnerId < 0 ? "No recipient or price has been promised." : "1 influence + exactly " + GuidedNumber(quote.GiftFood) + " food transferred. +12 relations, +1 favor. " +
                    (quote.LearnerId < 0 ? "No new plant lesson." : quote.Habitat + " knowledge " + quote.SkillBefore + " to " + quote.SkillAfter + ".")
            };
            for (int i = 0; i < ids.Length; i++)
            {
                string reason = HarvestLegacyChoiceReason(quote, ids[i]);
                options.Add(new GuidedDecisionOption(ids[i], titles[i], descriptions[i], (reason.Length == 0 ? "" : reason + " ") + effects[i], reason.Length == 0));
            }
            return options.ToArray();
        }

        internal string ResolveGuidedHarvestLegacyDecision(string decisionId, string optionId)
        {
            GuidedHarvestLegacyQuote quote = harvestLegacyQuote;
            if (quote == null || decisionId != quote.DecisionId || harvestLegacyConsumed) return "That harvest decision is no longer awaiting an answer.";
            string reason = HarvestLegacyChoiceReason(quote, optionId); if (reason.Length > 0) return reason;
            string result;
            if (optionId == "teach")
            {
                double localFood = SpendHarvestLegacyFood(quote, quote.TeachingFood);
                harvestGrowingLessons.Add(quote.Habitat);
                result = "A growing lesson in " + quote.Habitat + " is taught for " + GuidedNumber(quote.TeachingFood) +
                    " food and 1 influence. It travels with your people: future sowings in that habitat use 20% less seed and gain one collection turn. Other habitats and crops already growing are unchanged." +
                    HarvestLegacyPayment(quote.TeachingFood, localFood, "food");
            }
            else if (optionId == "store")
            {
                AgricultureSiteState site = HarvestLegacyAccessibleSite(quote);
                double localWood = SpendHarvestLegacyWood(quote, 12); site.Capacity += quote.StoreCapacity; harvestImprovedStores.Add(site.Id);
                result = "Twelve wood and 1 influence add " + GuidedNumber(quote.StoreCapacity) + " food capacity at " +
                    GuidedRegionDisplayName(site.Region) + ". The empty space stays here; it creates no food and does not renew old stores." + HarvestLegacyPayment(12, localWood, "wood");
            }
            else
            {
                Band recipient = Bands[quote.PartnerId];
                double localFood = SpendHarvestLegacyFood(quote, quote.GiftFood);
                // Room and the complete quoted amount were revalidated before
                // any debit. No substitute partner or smaller paid offer occurs.
                StoreGuidedResources(recipient, quote.GiftFood, 0, 0);
                ChangeFantasyRelation(Player.Id, recipient.Id, 12, "A shared harvest brought " + GuidedNumber(quote.GiftFood) + " food without demanding submission.");
                GuidedFantasyState partner = guidedFantasy[recipient.Id]; partner.Reciprocity++;
                if (GuidedNeighborBandId == recipient.Id) guidedReciprocityCredit = partner.Reciprocity;
                string lesson = " The peoples already know the same plant practices; no additional lesson was invented.";
                if (quote.LearnerId >= 0)
                {
                    SetHarvestLegacyPlantSkill(quote.LearnerId, quote.Habitat, quote.SkillAfter);
                    lesson = " " + (quote.LearnerId == Player.Id ? "Your people learned" : recipient.Name + " learned") + " " + quote.Habitat +
                        " from the more experienced people: " + quote.SkillBefore + " to " + quote.SkillAfter + ".";
                }
                result = recipient.Name + " receives exactly " + GuidedNumber(quote.GiftFood) + " food. 1 influence spent; +12 relations and one remembered favor." + lesson +
                    HarvestLegacyPayment(quote.GiftFood, localFood, "food");
            }
            SetGuidedInfluence(Influence - 1);
            GuidedIdeologyValues ideology = GuidedHarvestLegacyIdeologyEffect(optionId);
            GuidedShift(ideology.Consent, ideology.Exploration, ideology.Generosity);
            harvestLegacyConsumed = true; harvestLegacyQuote = null; harvestLegacyResolution = result;
            RememberGuidedHarvestLegacy(result, false); return result;
        }

        private double SpendHarvestLegacyFood(GuidedHarvestLegacyQuote quote, double food)
        {
            AgricultureSiteState site = HarvestLegacyAccessibleSite(quote);
            double local = site == null ? 0 : Math.Min(site.Food, food);
            if (site != null) site.Food -= local;
            Player.Food -= food - local; GuidedPreservedFood = Math.Min(GuidedPreservedFood, Math.Max(0, Player.Food));
            return local;
        }
        private double SpendHarvestLegacyWood(GuidedHarvestLegacyQuote quote, double wood)
        {
            AgricultureSiteState site = HarvestLegacyAccessibleSite(quote);
            double local = site == null ? 0 : Math.Min(site.Wood, wood);
            if (site != null) site.Wood -= local; Player.Wood -= wood - local; return local;
        }

        private static string HarvestLegacyPayment(double total, double local, string material)
        {
            return " Paid " + (local > 0 ? GuidedNumber(local) + " " + material + " from the local store" : "") +
                (local > 0 && total > local ? " and " : "") + (total > local ? GuidedNumber(total - local) + " " + material + " from carried packs" : "") + ".";
        }

        private int HarvestLegacyPlantSkill(int bandId, string habitat)
        {
            int skill; Dictionary<string, int> skills;
            if (bandId == Player.Id) return guidedHabitatExperience.TryGetValue(habitat, out skill) ? Math.Max(0, Math.Min(6, skill)) : 0;
            return guidedBandSkills.TryGetValue(bandId, out skills) && skills.TryGetValue(habitat, out skill) ? Math.Max(0, Math.Min(6, skill)) : 0;
        }
        private void SetHarvestLegacyPlantSkill(int bandId, string habitat, int skill)
        {
            if (bandId == Player.Id) { guidedHabitatExperience[habitat] = Math.Max(0, Math.Min(6, skill)); return; }
            Dictionary<string, int> skills;
            if (!guidedBandSkills.TryGetValue(bandId, out skills))
            { skills = new Dictionary<string, int>(StringComparer.Ordinal); guidedBandSkills.Add(bandId, skills); }
            skills[habitat] = Math.Max(0, Math.Min(6, skill));
        }

        internal static GuidedIdeologyValues GuidedHarvestLegacyIdeologyEffect(string option)
        {
            if (option == "teach") return new GuidedIdeologyValues(3, 5, 0);
            if (option == "store") return new GuidedIdeologyValues(0, -6, -4);
            if (option == "share") return new GuidedIdeologyValues(3, 0, 8);
            return new GuidedIdeologyValues(0, 0, 0);
        }

        // Wire the cost helper in AgricultureSeedCost so setup, forecasting and
        // future recurring sowings all quote/pay the same rounded amount.
        internal double GuidedHarvestLegacySeedCost(int regionId, double originalCost)
        {
            GuidedRegionProfile region;
            if (!GuidedHarvestLegacyEnabled || originalCost <= 0 || !guidedRegionIndex.TryGetValue(regionId, out region) ||
                !harvestGrowingLessons.Contains(region.Habitat)) return originalCost;
            return Math.Max(1, Math.Ceiling(originalCost * .8));
        }

        // Call once inside SowGuidedAgriculture, even when the lesson is absent.
        // Learning during an existing crop therefore never extends its window.
        internal void CaptureGuidedHarvestLegacySowing(AgricultureSiteState site)
        {
            if (!GuidedHarvestLegacyEnabled || site == null) return;
            foreach (int old in harvestSowingLessons.Keys.Where(id => !agricultureSites.Any(s => !s.Abandoned && s.Id == id)).ToArray()) harvestSowingLessons.Remove(old);
            GuidedRegionProfile region;
            harvestSowingLessons[site.Id] = guidedRegionIndex.TryGetValue(site.Region, out region) && harvestGrowingLessons.Contains(region.Habitat);
        }
        internal int GuidedHarvestLegacyReturnWindow(AgricultureSiteState site, int originalWindow)
        {
            bool taught;
            return !GuidedHarvestLegacyEnabled || site == null || !harvestSowingLessons.TryGetValue(site.Id, out taught) || !taught ?
                originalWindow : originalWindow + 1;
        }

        private void RememberGuidedHarvestLegacy(string text, bool log = true)
        {
            harvestLegacyNews.Add("Turn " + Turn + ": " + text);
            while (harvestLegacyNews.Count > 24) harvestLegacyNews.RemoveAt(0);
            if (log) Log(text);
        }
    }
}
