using System;
using System.Collections.Generic;
using System.Linq;

namespace Clio.Simulation
{
    public sealed class GuidedDecisionOption
    {
        public readonly string Id, Title, Description, Effect;
        public readonly bool Enabled;
        internal GuidedDecisionOption(string id, string title, string description, string effect, bool enabled = true)
        { Id = id; Title = title; Description = description; Effect = effect; Enabled = enabled; }
    }

    public sealed class GuidedDecision
    {
        public readonly string Id, Title, Body, Speaker;
        public readonly GuidedDecisionOption[] Options;
        internal GuidedDecision(string id, string title, string body, params GuidedDecisionOption[] options)
        { Id = id; Title = title; Body = body; Speaker = "First Adviser"; Options = options; }
    }

    public sealed class GuidedHouseholdInfo
    {
        public readonly int BandId, Cost;
        public readonly string Name, Status;
        internal GuidedHouseholdInfo(int id, string name, int cost, string status)
        { BandId = id; Name = name; Cost = cost; Status = status; }
    }

    internal sealed class GuidedHouseholdState
    {
        internal int BandId, Away, LastOrderTurn = -1, DirectedUntil, LastRegion, Temperament;
        internal string Direction = "free";
        internal bool Independent;
    }

    // All state is rebuilt by the recorded upgrade and recorded choices. The
    // older guided loop never enters these methods until it explicitly opts in.
    public sealed partial class Game
    {
        public bool GuidedSocietyEnabled { get; private set; }
        public bool GuidedContactMade { get; private set; }
        public int GuidedNeighborBandId { get; private set; }
        public int GuidedTrust { get; private set; }
        public int GuidedSecondAdviserAffinity { get; private set; }
        private string guidedLeadership = "", guidedSecondAdviser = "";
        private readonly int[] guidedIdeology = new int[3]; // consent, exploration, generosity
        private readonly List<GuidedHouseholdState> guidedHouseholds = new List<GuidedHouseholdState>();
        private readonly List<string> guidedRelationMemories = new List<string>();
        private readonly HashSet<int> guidedHospitality = new HashSet<int>();
        private readonly Dictionary<int, Dictionary<int, int>> guidedRegionDistanceCache = new Dictionary<int, Dictionary<int, int>>();
        private readonly Queue<int> guidedRegionDistanceOrder = new Queue<int>();
        private readonly Dictionary<int, Dictionary<int, int>> guidedLandDistanceCache = new Dictionary<int, Dictionary<int, int>>();
        private readonly Queue<int> guidedLandDistanceOrder = new Queue<int>();
        private int guidedHearthRegion, guidedNeighborArrivalTurn, guidedNeighborFirstMoveTurn;
        private int guidedRelationship, guidedReciprocityCredit, guidedLastAidTurn = -10;
        private int guidedSurplusSerial, guidedLastSurplusTurn = -10, guidedHouseholdOfferTurn = 14, guidedNextHuntOfferTurn = 12;
        private int guidedLastSocialTurn = -1, guidedLastFoodActionTurn = -1, guidedLastTravelActionTurn = -1;
        private int guidedLastKnownPopulation, guidedLastInfluenceRate = 1, guidedLastMeetingTurn = -1;
        private bool guidedContactChosen;
        private double guidedSurplusFood;

        internal void InitializeGuidedSociety()
        {
            if (!GuidedOpening || GuidedSocietyEnabled) return;
            GuidedSocietyEnabled = true; GuidedTrust = 65; GuidedNeighborBandId = -1;
            GuidedSecondAdviserAffinity = 0;
            guidedHearthRegion = World.Cells[Player.CellId].RegionId;
            guidedLastKnownPopulation = Player.Population;
            guidedHouseholdOfferTurn = Math.Max(14, Turn + 3);
            // Find a connected, genuinely hidden origin. The other human people
            // exists immediately; the timed opportunity directs its journey.
            Dictionary<int, int> distance = GuidedRegionDistances(GuidedOpeningOpportunityRegionId);
            Dictionary<int, int> landDistance = GuidedLandDistances(GuidedOpeningOpportunityRegionId);
            Cell origin = World.Cells.Where(c => c.IsLand && c.Terrain != Terrain.Ice && !Explored.Contains(c.Id) &&
                c.RegionId != guidedHearthRegion && landDistance.ContainsKey(c.Id) && distance.ContainsKey(c.RegionId) && distance[c.RegionId] >= 2 && distance[c.RegionId] <= 3)
                .OrderBy(c => Math.Abs(distance[c.RegionId] - 2)).ThenBy(c => PersonalityHash(Seed, c.Id, 113)).FirstOrDefault();
            if (origin == null)
                origin = World.Cells.Where(c => c.IsLand && c.Terrain != Terrain.Ice && !Explored.Contains(c.Id) &&
                    c.RegionId != guidedHearthRegion && landDistance.ContainsKey(c.Id) && distance.ContainsKey(c.RegionId))
                    .OrderBy(c => Math.Abs(distance[c.RegionId] - 2)).ThenBy(c => c.Id).FirstOrDefault();
            if (origin != null)
            {
                int id = Bands.Count, languageId = Languages.Count;
                LanguageProfile tongue = LanguageGenerator.Create(unchecked(Seed + 7141), LanguageStyle.Resonant, languageId);
                Languages.Add(tongue);
                Band neighbor = new Band { Id = id, CellId = origin.Id, Population = 36 + (int)(PersonalityHash(Seed, id, 71) % 13),
                    LanguageId = languageId, Ancestry = Ancestry.Human, Name = LanguageGenerator.PlaceName(tongue, "people", id),
                    Food = 200, Wood = 10, Salt = 8, Culture = new double[] { .55, .45, .2, .2 } };
                Bands.Add(neighbor); GuidedNeighborBandId = id;
                InitializeGuidedBandSkills(neighbor, null);
                if (TribesEnabled) tribeMembers.Add(id, new TribeMemberState { TribeId = id, LastReunionTurn = Turn });
                if (CulturalPlaceNames) DiscoverPlaces(id, origin.Id);
                guidedNeighborArrivalTurn = Math.Max(Turn + 3, 6 + (int)(PersonalityHash(Seed, id, 19) % 4));
                guidedNeighborFirstMoveTurn = guidedNeighborArrivalTurn - distance[origin.RegionId] + 1;
            }
        }

        public int GuidedInfluencePerTurn
        {
            get
            {
                if (!GuidedSocietyEnabled) return 1;
                int authority = guidedLeadership == "council" && GuidedTrust >= 55 ||
                    guidedLeadership == "ancestral" && World.Cells[Player.CellId].RegionId == guidedHearthRegion ||
                    guidedLeadership == "provider" && Player.Food >= Upkeep(Player) * 2 ? 1 : 0;
                int cooperation = GuidedTrust >= 50 && guidedHouseholds.Any(h => !h.Independent && h.Away < 4 &&
                    Bands[h.BandId].Population > 0) ? 1 : 0;
                return 1 + authority + cooperation;
            }
        }

        public string GuidedLeadershipSummary
        {
            get
            {
                string basis = guidedLeadership == "council" ? "Council consent: +1 influence each turn while trust is at least 55." :
                    guidedLeadership == "ancestral" ? "Ancestral trust: +1 influence each turn in the founding hearth region." :
                    guidedLeadership == "provider" ? "Generous provider: +1 influence each turn while food covers two turns of need." :
                    "Leadership is informal. The households will discuss its basis from turn 5.";
                return basis + " Trust " + GuidedTrust + "/100. Current income: " + GuidedInfluencePerTurn +
                    " influence per turn. A connected daughter band adds +1 while trust is at least 50.";
            }
        }

        public string GuidedIdeologySummary
        {
            get { return "Council consent " + GuidedAxis(guidedIdeology[0]) + " / exploration " + GuidedAxis(guidedIdeology[1]) +
                " / generosity " + GuidedAxis(guidedIdeology[2]) + ". Familiar routines change gathering by " +
                GuidedNumber((GuidedCulturalGatherMultiplier - 1) * 100) + "% in visited regions. Consent and generosity strengthen trust earned by helping."; }
        }

        // A slight economic imprint supplements the explicit event effects.
        // Exploration rewards knowledge through the landscape system; continuity
        // makes repeated gathering somewhat more efficient on familiar ground.
        public double GuidedCulturalGatherMultiplier
        { get { return !GuidedSocietyEnabled ? 1 : Math.Max(.98, Math.Min(1.05, 1 - guidedIdeology[1] * .0005)); } }

        private int GuidedCooperationTrustGain
        { get { return 3 + Math.Max(0, guidedIdeology[0]) / 35 + Math.Max(0, guidedIdeology[2]) / 35; } }

        private static string GuidedAxis(int value) { return (value > 0 ? "+" : "") + value; }
        public string GuidedSocietySummary
        {
            get { int count = guidedHouseholds.Count(h => !h.Independent && Bands[h.BandId].Population > 0);
                return count == 0 ? "One band. Its people carry shared skills, memories and obligations." :
                    "A tribe of " + (count + 1) + " bands. You direct the main band; the others find food and travel independently."; }
        }

        public string GuidedSecondAdviserTitle
        { get { return guidedSecondAdviser == "stores" ? "Stores Keeper" : guidedSecondAdviser == "paths" ? "Pathfinder" :
            guidedSecondAdviser == "peace" ? "Peace Speaker" : ""; } }

        public string GuidedSecondAdviserCounsel
        {
            get
            {
                if (guidedSecondAdviser.Length == 0) return "Another adviser can join you from turn 10. The First Adviser remains.";
                string feeling = GuidedSecondAdviserAffinity <= -3 ? " Your recent decisions trouble me, but I remain at your side." :
                    GuidedSecondAdviserAffinity >= 3 ? " Your recent choices have earned my confidence." : "";
                double need = Math.Max(1, Upkeep(Player));
                if (guidedSecondAdviser == "stores")
                    return (Player.Food < need * 2 ? "Food covers only " + GuidedNumber(Player.Food / need) +
                        " turns. Gather before spending influence on travel or gifts." :
                        GuidedPreservedFood < need ? "We have food, but little is preserved. A coming windfall could be smoked with wood or cured with salt." :
                        "Our reserves can sustain a journey. Keep enough food for the return before promising gifts.") + feeling;
                if (guidedSecondAdviser == "paths")
                    return (Player.Food < need ? "We must feed the households first. An empty basket makes a poor travelling companion." :
                        GuidedGatherForecast().Food < need * 1.5 ? "This ground offers little. A remembered route or a reported food opportunity may repay a journey." :
                        "We can afford to learn another route. A single reliable valley should not become our only plan.") + feeling;
                return (GuidedContactMade ? guidedRelationship < 0 ? "Our neighbors remember being turned away. A food gift could begin to repair that grievance." :
                    Player.Food < need * 2 ? "We should preserve our welcome. Friends with a surplus may help when they are nearby; they cannot give food they lack." :
                    "Our neighbors could become a second source of security. Share a little now, while we can afford it." :
                    "Other households have their own needs. A rich gathering place may bring us together; arrive ready to listen.") + feeling;
            }
        }

        public string GuidedRelationshipSummary
        {
            get
            {
                if (!GuidedContactMade || GuidedNeighborBandId < 0) return "No other people has been met.";
                Band other = Bands[GuidedNeighborBandId];
                return other.Name + ": " + (guidedRelationship >= 25 ? "friendly" : guidedRelationship >= 0 ? "cautious" : "resentful") +
                    " (" + GuidedAxis(guidedRelationship) + "). " + (GuidedNeighborNear() ? "Within meeting distance. " : "Currently apart. ") +
                    "Remembered help: " + guidedReciprocityCredit + ". Hospitality agreements: " + guidedHospitality.Count + ".";
            }
        }
        public string[] GuidedRelationMemories { get { return guidedRelationMemories.ToArray(); } }
        public double GuidedNeighborGiftCost
        { get { double offer = Math.Ceiling(Player.Population * .4); return GuidedStorageEnabled && GuidedNeighborBandId >= 0 ?
            GuidedGiftAccepted(Bands[GuidedNeighborBandId], offer) : offer; } }
        public bool GuidedCanMeetNeighbor
        { get { return GuidedSocietyEnabled && !IsOver && !BattleLocked && GuidedContactMade && guidedContactChosen && GuidedNeighborNear(); } }

        public string GuidedNeighborActionReason(string action)
        {
            if (!GuidedCanMeetNeighbor) return "Meet these people nearby before proposing an exchange.";
            if (PendingGuidedDecision != null) return "Answer the current decision first.";
            if (Influence < 1) return "This exchange needs one influence.";
            if (guidedLastMeetingTurn == Turn) return "Allow the neighbors time to respond. Another exchange can be made next turn.";
            if (action != "gift" && action != "routes" && action != "hospitality" && action != "exclude") return "Choose a food gift, route exchange, hospitality or separation.";
            if (GuidedStorageEnabled && (action == "gift" || action == "hospitality") && GuidedNeighborGiftCost <= 0)
                return "The neighboring household has no room for a food gift. Exchange routes or return when it needs supplies.";
            if ((action == "gift" || action == "hospitality") && Player.Food < GuidedNeighborGiftCost) return "There is not enough food for this offer.";
            return "";
        }

        public GuidedDecisionOption[] GuidedNeighborOptions
        {
            get
            {
                string gift = GuidedNumber(GuidedNeighborGiftCost);
                return new[] {
                    GuidedNeighborOption("gift", "Offer food", "Send food with a message of goodwill.", "1 influence + " + gift + " food. +12 relations and remembered help."),
                    GuidedNeighborOption("routes", "Exchange routes", "Compare the places each people remembers.", "1 influence. +4 relations. Learn unfamiliar names without replacing your own."),
                    GuidedNeighborOption("hospitality", "Share the grounds", "Offer food and reaffirm a welcome in this region.", "1 influence + " + gift + " food. +12 relations. Cooperative gathering here while relations stay peaceful."),
                    GuidedNeighborOption("exclude", "Ask them to leave", "Insist on keeping these grounds for your households.", "1 influence. -25 relations, -5 trust. Neighbors leave for three turns and remember the grievance.")
                };
            }
        }

        private GuidedDecisionOption GuidedNeighborOption(string id, string title, string description, string effect)
        {
            string reason = GuidedNeighborActionReason(id);
            return new GuidedDecisionOption(id, title, description, reason.Length == 0 ? effect : effect + " " + reason, reason.Length == 0);
        }

        public GuidedHouseholdInfo[] GuidedHouseholds
        {
            get { return guidedHouseholds.Where(h => Bands[h.BandId].Population > 0).Select(h =>
                new GuidedHouseholdInfo(h.BandId, Bands[h.BandId].Name, h.Independent ? 0 : GuidedHouseholdCost(h),
                    h.Independent ? "Independent people; peaceful separation" : h.Away == 0 ? "Reunited with the main band" :
                    h.Away >= 6 ? "Near separation: " + h.Away + " turns apart" : h.Away >= 3 ? "Drifting: " + h.Away + " turns apart" :
                    "In contact; following " + h.Direction)).ToArray(); }
        }

        public GuidedDecision PendingGuidedDecision
        {
            get
            {
                if (!GuidedSocietyEnabled || IsOver || FantasyPeoplesEnabled && BattleLocked) return null;
                if (guidedLeadership.Length == 0 && Turn >= 5) return GuidedLeadershipDecision();
                if (GuidedContactMade && !guidedContactChosen) return GuidedContactDecision();
                if (guidedSecondAdviser.Length == 0 && Turn >= 10) return GuidedAdviserDecision();
                if (guidedSurplusFood > 0) return GuidedSurplusDecision();
                GuidedDecision fantasyStory = PendingFantasyStoryDecision();
                if (fantasyStory != null) return fantasyStory;
                GuidedDecision agriculture = PendingGuidedAgricultureDecision();
                if (agriculture != null) return agriculture;
                GuidedDecision harvestLegacy = PendingGuidedHarvestLegacyDecision;
                if (harvestLegacy != null) return harvestLegacy;
                if (Turn >= guidedHouseholdOfferTurn && Player.Population >= 48 && Player.Food >= Upkeep(Player) * 2 &&
                    guidedHouseholds.Count(h => !h.Independent && Bands[h.BandId].Population > 0) < 3) return GuidedHouseholdDecision();
                if (Turn >= guidedNextHuntOfferTurn)
                {
                    Beast animal = GuidedHuntingOpportunity();
                    if (animal != null) return GuidedHuntDecision(animal);
                }
                return null;
            }
        }

        private GuidedDecision GuidedLeadershipDecision()
        {
            double feast = Upkeep(Player);
            return new GuidedDecision("leadership", "Why should the households follow?",
                "At the evening fire, an elder asks what gives your words weight. Some trust a council of living voices; others the promises inherited from their ancestors. Others say a leader is proved by keeping people fed. Choose a first custom. Future decisions can change its meaning.",
                new GuidedDecisionOption("council", "Hear the households", "The chief speaks for a council whose consent must be maintained.",
                    "+10 trust. +1 influence/turn while trust is 55 or more. Hunger and coercion weaken consent."),
                new GuidedDecisionOption("ancestral", "Keep the ancestral promise", "Lead as custodian of the shared hearth and its remembered obligations.",
                    "+5 trust. +1 influence/turn in the founding region; travelling leaves that bonus behind."),
                new GuidedDecisionOption("provider", "Prove it through generosity", "Offer a feast and accept a leader's duty to keep the households supplied.",
                    "Spend " + GuidedNumber(feast) + " food. +15 trust. +1 influence/turn while food covers two turns of need.", Player.Food >= feast));
        }

        private GuidedDecision GuidedContactDecision()
        {
            Band other = Bands[GuidedNeighborBandId]; double gift = GuidedNeighborGiftCost;
            return new GuidedDecision("contact", "Other people at the gathering grounds",
                (FantasyPeoplesEnabled ? "The " + (PeopleOf(other) == FantasyPeople.Dwarf ? "dwarves" : "elves") + " of " + other.Name : "The " + other.Name) +
                " have followed their own paths to this region. Their speech and place names are unfamiliar. They need food as you do. The first exchange will become a memory both peoples carry.",
                new GuidedDecisionOption("share", "Offer a portion", "Begin with a food gift and an invitation to gather peacefully.",
                    "Give " + GuidedNumber(gift) + " food. +25 relations, +5 trust. Creates an obligation they may later repay.", Player.Food >= gift && gift > 0),
                new GuidedDecisionOption("routes", "Exchange knowledge", "Listen to their names for places your people have not yet seen.",
                    "+10 relations. Exchange remembered maps; existing native names are kept. No food cost."),
                new GuidedDecisionOption("exclude", "Keep our distance", "Insist that these grounds are needed by your households first.",
                    (FantasyPeoplesEnabled ? "Neighbors begin walking out of this region and avoid it for three turns." : "Neighbors yield this region for three turns.") +
                    " -25 relations, -5 trust. They remember the exclusion."));
        }

        private GuidedDecision GuidedAdviserDecision()
        {
            return new GuidedDecision("second-adviser", "A second voice beside the fire",
                "I can help you weigh a decision, but one voice cannot know every path. Three experienced people offer counsel. Each sees a different source of safety. Choose whose advice you want to hear; you remain free to disagree, and I will remain with you.",
                new GuidedDecisionOption("stores", "Stores Keeper", "Preparedness: full baskets and preserved food before distant promises.",
                    "Favors gathering and preservation. Questions risky travel and gifts made from thin reserves."),
                new GuidedDecisionOption("paths", "Pathfinder", "Adaptability: learn routes, follow changing opportunities, avoid dependence on one place.",
                    "Favors exploration and dispersed households. Questions staying after the land is exhausted."),
                new GuidedDecisionOption("peace", "Peace Speaker", "Reciprocity: another people's welcome can be worth more than another basket.",
                    "Favors sharing and reunions. Questions exclusion and coercion. Advice never locks your choices."));
        }

        private GuidedDecision GuidedSurplusDecision()
        {
            double amount = Math.Min(guidedSurplusFood, Math.Max(0, Player.Food - GuidedPreservedFood));
            double wood = Math.Ceiling(amount / 15), salt = Math.Ceiling(amount / 20);
            double gift = Math.Ceiling(amount * .5);
            if (GuidedStorageEnabled && GuidedNeighborBandId >= 0) gift = GuidedGiftAccepted(Bands[GuidedNeighborBandId], gift);
            return new GuidedDecision("surplus:" + guidedSurplusSerial, "More than we can eat today",
                "This expedition brought a windfall. " + GuidedNumber(amount) + " fresh food can be set aside. Fresh food spoils; preserving it uses supplies. Sharing can turn today's abundance into a remembered obligation.",
                new GuidedDecisionOption("smoke", "Smoke and dry it", "Use wood and accept a little processing loss.",
                    "Spend " + GuidedNumber(wood) + " wood; preserve " + GuidedNumber(amount * .85) + " food. Lose " + GuidedNumber(amount * .15) + " in processing.", amount > 0 && Player.Wood >= wood),
                new GuidedDecisionOption("cure", "Cure it with salt", "Spend collected salt to protect more of the windfall.",
                    "Spend " + GuidedNumber(salt) + " salt; preserve " + GuidedNumber(amount * .95) + " food. Lose " + GuidedNumber(amount * .05) + " in processing.", amount > 0 && Player.Salt >= salt),
                new GuidedDecisionOption("share", "Share with our neighbors", "Send a substantial portion to people close enough to receive it.",
                    "Give " + GuidedNumber(gift) + " food; +15 relations and remembered help. The remainder stays fresh.", GuidedContactMade && GuidedNeighborNear() && amount > 0 && gift > 0),
                new GuidedDecisionOption("fresh", "Keep it fresh", "Save wood and salt; carry the food with its normal risk of spoilage.", "No immediate cost. Fresh food remains subject to ordinary spoilage."));
        }

        private GuidedDecision GuidedHouseholdDecision()
        {
            return new GuidedDecision("households:" + guidedHouseholdOfferTurn, "More than one hearth",
                "Some households want to forage along a separate route while remaining your people. A daughter band will feed itself and choose its own journeys. Your influence can guide it, but distance and missed reunions make your requests more costly. A tribe can grow through cooperation without settling or farming.",
                new GuidedDecisionOption("split", "Let a daughter band go", "Give a quarter of the population and supplies to an autonomous household.",
                    "Gain +1 influence/turn while it stays connected and trust is at least 50. Guidance costs 1, 2, then 3 as contact weakens."),
                new GuidedDecisionOption("together", "Keep one travelling band", "Stay together for now. This possibility can return later.", "No resource cost. Consider another household in eight turns."));
        }

        private Beast GuidedHuntingOpportunity()
        {
            int region = World.Cells[Player.CellId].RegionId;
            return Beasts.Where(b => b.Count > 0 && !b.Domestic && Explored.Contains(b.CellId) &&
                World.Cells[b.CellId].RegionId == region && (b.Kind == BeastKind.Aurochs || b.Kind == BeastKind.Mammoths ||
                    b.Kind == BeastKind.Goats || b.Kind == BeastKind.Deer)).OrderBy(b => b.Id).FirstOrDefault();
        }

        private GuidedDecision GuidedHuntDecision(Beast animal)
        {
            return new GuidedDecision("hunt:" + animal.Id, "The tracks are fresh",
                "Your people have observed " + animal.Count + " " + animal.Kind.ToString().ToLowerInvariant() +
                " in this region. Hunters think they can attempt a catch. Success could bring more meat than can be eaten at once; a failed pursuit may bring injuries or deaths. The animals will keep moving if left alone.",
                new GuidedDecisionOption("hunt", "Attempt the hunt", "Spend influence on a real observed herd. The outcome is uncertain.",
                    "Costs 1 influence. Success reduces the herd and brings meat. Failure may cost lives; supplies are not guaranteed.", Influence >= 1),
                new GuidedDecisionOption("leave", "Leave the herd in peace", "Keep the influence for gathering or travel.", "No cost. No attack is made; the herd continues its own movements."));
        }

        public string ResolveGuidedDecision(string decisionId, string optionId)
        {
            GuidedDecision decision = PendingGuidedDecision;
            if (decision == null || decision.Id != decisionId) return "That decision is no longer awaiting your answer.";
            GuidedDecisionOption option = decision.Options.FirstOrDefault(o => o.Id == optionId);
            if (option == null || !option.Enabled) return "That choice is not available with your present supplies.";
            ResetGuidedStorageReport();
            string result;
            if (decisionId == "leadership")
            {
                guidedLeadership = optionId;
                if (optionId == "council") { GuidedTrust += 10; ApplyGuidedIdeologyEffect("leadership", optionId); }
                else if (optionId == "ancestral") { GuidedTrust += 5; ApplyGuidedIdeologyEffect("leadership", optionId); }
                else { Player.Food -= Upkeep(Player); GuidedTrust += 15; ApplyGuidedIdeologyEffect("leadership", optionId); }
                result = "Leadership custom: " + option.Title + ". " + GuidedLeadershipSummary;
            }
            else if (decisionId == "contact")
            {
                guidedContactChosen = true;
                result = GuidedResolveNeighborChoice(optionId, true);
            }
            else if (decisionId == "second-adviser")
            {
                guidedSecondAdviser = optionId; GuidedSecondAdviserAffinity = 0;
                result = "The " + GuidedSecondAdviserTitle + " joins your counsel. The First Adviser remains; either voice may be questioned or ignored.";
            }
            else if (decisionId.StartsWith("surplus:", StringComparison.Ordinal)) result = GuidedResolveSurplus(optionId);
            else if (decisionId.StartsWith("fantasy:", StringComparison.Ordinal)) result = ResolveFantasyStory(decisionId, optionId);
            else if (decisionId == "agriculture-intro") result = ResolveGuidedAgricultureDecision(optionId);
            else if (decisionId.StartsWith("harvest-legacy:", StringComparison.Ordinal)) result = ResolveGuidedHarvestLegacyDecision(decisionId, optionId);
            else if (decisionId.StartsWith("households:", StringComparison.Ordinal))
            {
                guidedHouseholdOfferTurn = Turn + 8;
                result = optionId == "split" ? GuidedCreateHousehold() : "The households keep one travelling band. They may reconsider in eight turns.";
            }
            else
            {
                guidedNextHuntOfferTurn = Turn + 8;
                int animalId;
                if (optionId == "hunt" && Int32.TryParse(decisionId.Substring(5), out animalId)) return GuidedHunt(animalId);
                result = "The herd is left in peace. You keep your influence for another purpose.";
            }
            GuidedTrust = Math.Max(0, Math.Min(100, GuidedTrust));
            if (GuidedAgricultureEnabled) agricultureLastDecisionTurn = Turn;
            GuidedPreservedFood = Math.Min(GuidedPreservedFood, Math.Max(0, Player.Food));
            guidedLastInfluenceRate = GuidedInfluencePerTurn;
            if (FantasyRelationsEnabled) SyncFantasyLegacyRelationship();
            if (FantasyPeoplesEnabled) { SaveGuidedFantasyRelationship(); UpdateGuidedFantasyContact(); }
            Log(result); return result;
        }

        internal void QueueGuidedSurplus(double freshFood)
        {
            if (!GuidedSocietyEnabled || Turn < 3 || Turn - guidedLastSurplusTurn < 4 || guidedSurplusFood > 0) return;
            double surplus = Math.Min(freshFood * .5, Math.Max(0, Player.Food - Upkeep(Player) * 2));
            if (surplus < Math.Max(20, Upkeep(Player) * .65)) return;
            guidedSurplusFood = Math.Round(surplus); guidedSurplusSerial++; guidedLastSurplusTurn = Turn;
        }

        private string GuidedResolveSurplus(string option)
        {
            double amount = Math.Min(guidedSurplusFood, Math.Max(0, Player.Food - GuidedPreservedFood));
            guidedSurplusFood = 0;
            if (option == "smoke" || option == "cure")
            {
                double fraction = option == "smoke" ? .85 : .95;
                if (option == "smoke") Player.Wood -= Math.Ceiling(amount / 15); else Player.Salt -= Math.Ceiling(amount / 20);
                Player.Food -= amount * (1 - fraction); GuidedPreserveFood(amount * fraction);
                ApplyGuidedIdeologyEffect("surplus", option); GuidedReact("preserve");
                return "Your people " + (option == "smoke" ? "smoke and dry " : "cure ") + GuidedNumber(amount * fraction) + " food for later journeys.";
            }
            if (option == "share")
            {
                double gift = TransferGuidedFood(Player, Bands[GuidedNeighborBandId], Math.Ceiling(amount * .5));
                if (GuidedStorageEnabled && gift <= 0) return "The neighbors have no room for this gift. Your food remains with your household.";
                guidedRelationship = Math.Min(100, guidedRelationship + 15); guidedReciprocityCredit += 2;
                GuidedTrust = Math.Min(100, GuidedTrust + GuidedCooperationTrustGain); ApplyGuidedIdeologyEffect("surplus", option); GuidedReact("share");
                GuidedRememberRelation("Your people shared " + GuidedNumber(gift) + " food from a windfall.");
                return "The neighbors receive " + GuidedNumber(gift) + " food. They remember the help; the remainder stays fresh.";
            }
            ApplyGuidedIdeologyEffect("surplus", option);
            return "The windfall stays fresh. Wood and salt are saved; ordinary spoilage still applies.";
        }

        public string GuidedNeighborAction(string action)
        {
            string reason = GuidedNeighborActionReason(action); if (reason.Length > 0) return reason;
            ResetGuidedStorageReport();
            SetGuidedInfluence(Influence - 1); guidedLastMeetingTurn = Turn;
            string result = GuidedResolveNeighborChoice(action, false);
            GuidedPreservedFood = Math.Min(GuidedPreservedFood, Math.Max(0, Player.Food));
            if (FantasyRelationsEnabled) SyncFantasyLegacyRelationship();
            SaveGuidedFantasyRelationship();
            Log(result); return result;
        }

        private int guidedExclusionUntil = -1, guidedExcludedRegion = -1;
        private string GuidedResolveNeighborChoice(string option, bool first)
        {
            Band neighbor = Bands[GuidedNeighborBandId];
            if (option == "share" || option == "gift" || option == "hospitality")
            {
                double gift = TransferGuidedFood(Player, neighbor, Math.Ceiling(Player.Population * .4));
                if (GuidedStorageEnabled && gift <= 0) return "The neighbors have no room for this gift. Your food remains with your household.";
                guidedRelationship = Math.Min(100, guidedRelationship + (first ? 25 : 12)); guidedReciprocityCredit += first ? 2 : 1;
                GuidedTrust = Math.Min(100, GuidedTrust + GuidedCooperationTrustGain + 2); ApplyGuidedIdeologyEffect("contact", option); GuidedReact("share");
                int welcomeRegion = World.Cells[Player.CellId].RegionId;
                guidedHospitality.Add(welcomeRegion);
                // A renewed invitation supersedes an earlier local exclusion.
                // Keep its relationship memory, but do not expel invited guests.
                if (guidedExcludedRegion == welcomeRegion) { guidedExcludedRegion = -1; guidedExclusionUntil = -1; }
                GuidedRememberRelation("A gift of " + GuidedNumber(gift) + " food established a welcome on these gathering grounds.");
                return neighbor.Name + " receives " + GuidedNumber(gift) + " food and agrees to share these grounds. Help may be returned when they have a surplus.";
            }
            if (option == "routes")
            {
                int learned = CulturalPlaceNames ? AdoptPlaces(Player, neighbor.Id, KnownPlaces(neighbor.Id).ToArray(), PlaceAcquisition.Shared) : 0;
                if (CulturalPlaceNames) AdoptPlaces(neighbor, Player.Id, KnownPlaces(Player.Id).ToArray(), PlaceAcquisition.Shared);
                guidedRelationship = Math.Min(100, guidedRelationship + (first ? 10 : 4)); ApplyGuidedIdeologyEffect("contact", option); GuidedReact("routes");
                GuidedRememberRelation("The two peoples exchanged remembered routes and preserved each other's unfamiliar place names.");
                return neighbor.Name + " shares " + learned + " unfamiliar places. Their foreign names are retained; places already named by your people keep those names.";
            }
            guidedRelationship = Math.Max(-100, guidedRelationship - 25); GuidedTrust = Math.Max(0, GuidedTrust - 5);
            guidedExcludedRegion = World.Cells[Player.CellId].RegionId; guidedExclusionUntil = Turn + 3;
            guidedHospitality.Remove(guidedExcludedRegion); ApplyGuidedIdeologyEffect("contact", option); GuidedReact("exclude");
            GuidedRememberRelation("Your people excluded them from a productive region. The grievance remains after they leave.");
            return neighbor.Name + " agrees to leave these grounds for three turns. Relations worsen; this is an exclusion, not a declaration of war.";
        }

        internal double GuidedSocialGatherMultiplier(int region)
        {
            if (FantasyPeoplesEnabled) return GuidedFantasySocialGatherMultiplier(region);
            if (!GuidedSocietyEnabled || GuidedNeighborBandId < 0) return 1;
            Band neighbor = Bands[GuidedNeighborBandId];
            if (!GuidedContactMade && !Explored.Contains(neighbor.CellId)) return 1;
            if (neighbor.Population <= 0 || World.Cells[neighbor.CellId].RegionId != region) return 1;
            return guidedHospitality.Contains(region) && guidedRelationship >= 0 ? 1.05 : .9;
        }

        private void GuidedRememberRelation(string text)
        {
            guidedRelationMemories.Add("Turn " + Turn + ": " + text);
            if (guidedRelationMemories.Count > 24) guidedRelationMemories.RemoveAt(0);
        }

        internal void RecordGuidedSocietyAction(string action)
        {
            if (!GuidedSocietyEnabled) return;
            CheckFantasyCommitmentGather(action);
            if (action == "gather" && guidedLastFoodActionTurn != Turn)
            { guidedLastFoodActionTurn = Turn; GuidedShift(0, -1, -1); GuidedReact(action); }
            else if (action == "move" && guidedLastTravelActionTurn != Turn)
            { guidedLastTravelActionTurn = Turn; GuidedShift(0, 2, 0); GuidedReact(action); }
            else if (action == "hunt") GuidedReact(action);
        }

        private void GuidedReact(string action)
        {
            int change = guidedSecondAdviser == "stores" ? action == "gather" || action == "preserve" ? 1 :
                action == "share" && Player.Food < Upkeep(Player) * 2 || action == "move" && Player.Food < Upkeep(Player) ? -1 : 0 :
                guidedSecondAdviser == "paths" ? action == "move" || action == "routes" || action == "explore" ? 1 : action == "exclude" ? -1 : 0 :
                guidedSecondAdviser == "peace" ? action == "share" || action == "routes" || action == "return" ? 1 : action == "exclude" ? -2 : 0 : 0;
            GuidedSecondAdviserAffinity = Math.Max(-10, Math.Min(10, GuidedSecondAdviserAffinity + change));
        }

        private void GuidedShift(int consent, int exploration, int generosity)
        {
            guidedIdeology[0] = Math.Max(-100, Math.Min(100, guidedIdeology[0] + consent));
            guidedIdeology[1] = Math.Max(-100, Math.Min(100, guidedIdeology[1] + exploration));
            guidedIdeology[2] = Math.Max(-100, Math.Min(100, guidedIdeology[2] + generosity));
        }

        internal void AdvanceGuidedSociety()
        {
            if (!GuidedSocietyEnabled || IsOver || guidedLastSocialTurn == Turn) return;
            guidedLastSocialTurn = Turn;
            if (Turn <= 2) { guidedLastKnownPopulation = Player.Population; return; }
            if (Turn > 2)
            {
                if (Player.Population < guidedLastKnownPopulation && Player.Food < Upkeep(Player)) GuidedTrust = Math.Max(0, GuidedTrust - 6);
                else if (Player.Food >= Upkeep(Player) * 2) GuidedTrust = Math.Min(100, GuidedTrust + 1);
            }
            guidedLastKnownPopulation = Player.Population;
            if (FantasyPeoplesEnabled) AdvanceGuidedFantasyPeoples(); else AdvanceGuidedNeighbor();
            AdvanceFantasyCommitments();
            AdvanceGuidedHouseholds(); UpdateGuidedSocialContact();
            if (guidedLastInfluenceRate != GuidedInfluencePerTurn)
                Log("The basis of leadership now supports " + GuidedInfluencePerTurn + " influence per turn. " + GuidedLeadershipSummary);
            guidedLastInfluenceRate = GuidedInfluencePerTurn;
        }

        internal void UpdateGuidedSocialContact()
        {
            if (FantasyPeoplesEnabled) { UpdateGuidedFantasyContact(); return; }
            if (!GuidedSocietyEnabled || GuidedNeighborBandId < 0 || GuidedContactMade || !GuidedNeighborNear()) return;
            GuidedContactMade = true; Explored.Add(Bands[GuidedNeighborBandId].CellId);
            Log("You meet " + Bands[GuidedNeighborBandId].Name + ", another human people with their own speech and remembered paths. A first exchange awaits your decision.");
        }

        internal void PromoteGuidedSurvivor()
        {
            if (!GuidedSocietyEnabled || Player.Population > 0) return;
            GuidedHouseholdState successor = guidedHouseholds.Where(h => !h.Independent && Bands[h.BandId].Population > 0)
                .OrderBy(h => h.BandId).FirstOrDefault();
            if (successor == null) return;
            string previous = Player.Name;
            guidedMainBandId = successor.BandId; guidedHouseholds.Remove(successor);
            InheritGuidedMainSkills(Player);
            if (TribesEnabled) tribeLeaderId = Player.Id;
            GuidedPreservedFood = 0; guidedSurplusFood = 0;
            guidedLastKnownPopulation = Player.Population;
            Reveal(Player.CellId);
            Log("The main band of " + previous + " is lost, but " + Player.Name +
                " survives. It becomes the main band. The First Adviser reports a succession; the people's story continues.");
        }

        private bool GuidedNeighborNear()
        {
            if (GuidedNeighborBandId < 0 || GuidedNeighborBandId >= Bands.Count) return false;
            if (GuidedCloseContactEnabled) return GuidedBandsWithinMeetingDistance(Player.Id, GuidedNeighborBandId);
            Band other = Bands[GuidedNeighborBandId];
            return other.Population > 0 && (World.Cells[other.CellId].RegionId == World.Cells[Player.CellId].RegionId ||
                World.Cells[Player.CellId].Neighbors.Contains(other.CellId));
        }

        private void AdvanceGuidedNeighbor()
        {
            if (GuidedNeighborBandId < 0) return;
            Band band = Bands[GuidedNeighborBandId]; if (band.Population <= 0) return;
            int region = World.Cells[band.CellId].RegionId;
            if (guidedExclusionUntil >= Turn && region == guidedExcludedRegion)
            {
                int[] exits = GuidedRegionNeighborIds(region);
                if (exits.Length > 0) GuidedTravelBand(band, exits[0]);
            }
            else if (Turn >= guidedNeighborFirstMoveTurn && Turn <= guidedNeighborArrivalTurn + 2 && region != GuidedOpeningOpportunityRegionId &&
                !(guidedExclusionUntil >= Turn && GuidedOpeningOpportunityRegionId == guidedExcludedRegion))
                GuidedTravelBand(band, GuidedOpeningOpportunityRegionId);
            else if (GuidedCloseContactEnabled && region == GuidedOpeningOpportunityRegionId &&
                Turn >= guidedNeighborFirstMoveTurn && Turn <= guidedNeighborArrivalTurn + 2 &&
                !(guidedExclusionUntil >= Turn && region == guidedExcludedRegion))
                GuidedApproachOpportunity(band, GuidedOpeningOpportunityCellId);
            else if (Turn > guidedNeighborArrivalTurn + 2 && Turn % 3 == 0)
            {
                int[] options = GuidedRegionNeighborIds(region).Where(r => guidedExclusionUntil < Turn || r != guidedExcludedRegion).ToArray();
                GuidedOpportunityState opportunity = guidedOpportunities.Where(o => o.End >= Turn && o.Start <= Turn + 2 &&
                    (guidedExclusionUntil < Turn || o.Region != guidedExcludedRegion) && GuidedRegionDistance(region, o.Region) <= 2)
                    .OrderByDescending(o => o.Food).ThenBy(o => GuidedRegionDistance(region, o.Region)).ThenBy(o => o.Id).FirstOrDefault();
                if (opportunity != null && opportunity.Region != region) GuidedTravelBand(band, opportunity.Region);
                else if (GuidedCloseContactEnabled && opportunity != null) GuidedApproachOpportunity(band, opportunity.Cell);
                else if (opportunity == null && options.Length > 0 && (band.Food > Upkeep(band) * 2 || GuidedRegionalFood(band) < Upkeep(band) * 1.3))
                    GuidedTravelBand(band, options[(int)(PersonalityHash(Seed, band.Id, Turn) % (uint)options.Length)]);
            }
            GuidedAutonomousForage(band);
            if (GuidedContactMade && guidedRelationship >= 10 && guidedReciprocityCredit > 0 && GuidedNeighborNear() &&
                Turn - guidedLastAidTurn >= 4 && Player.Food < Upkeep(Player) * 1.5 && band.Food > Upkeep(band) * 2)
            {
                double amount = Math.Min(Upkeep(Player), band.Food - Upkeep(band) * 2);
                if (amount >= 10)
                {
                    amount = TransferGuidedFood(band, Player, amount); guidedReciprocityCredit--; guidedLastAidTurn = Turn;
                    GuidedRememberRelation("They returned " + GuidedNumber(amount) + " food when your stores were low.");
                    Log(band.Name + " remembers your help and brings " + GuidedNumber(amount) + " food from its own surplus.");
                }
            }
            ResolveSaltHousehold(band);
        }

        private double GuidedRegionalFood(Band band)
        {
            Cell[] cells = GuidedIndexedRegionCells(World.Cells[band.CellId].RegionId);
            return cells.Length == 0 ? 0 : band.Population * (1 + cells.Average(c => c.Forage) * 2.6) *
                (1 - cells.Average(c => Depletion[c.Id]) * .5) * (1 + GuidedBandSkillBonus(band)) *
                GuidedOpportunityFoodMultiplier(World.Cells[band.CellId].RegionId);
        }

        private void GuidedAutonomousForage(Band band)
        {
            Cell[] cells = GuidedIndexedRegionCells(World.Cells[band.CellId].RegionId); if (cells.Length == 0) return;
            if (band.Food < Upkeep(band) * 3)
            {
                double gatheredFood = GuidedRegionalFood(band);
                LearnGuidedBandSkills(band);
                foreach (Cell cell in cells) Depletion[cell.Id] = Math.Min(1, Depletion[cell.Id] + .06);
                double gatheredWood = Math.Max(1, cells.Average(c => WoodEconomy.GatherYield(this, band, c.Id)) * .6);
                double gatheredSalt = cells.Any(c => SaltEconomy.Source(this, c.Id) != SaltSource.None) ? 2 : 0;
                StoreGuidedResources(band, gatheredFood, gatheredSalt, gatheredWood);
            }
        }

        private string GuidedCreateHousehold()
        {
            if (!TribesEnabled) InitializeTribes(false);
            int people = Math.Max(10, Player.Population / 4), id = Bands.Count;
            double share = people / (double)Player.Population;
            double remainingPreserved = GuidedPreservedFood * (1 - share);
            Band daughter = new Band { Id = id, CellId = Player.CellId, Population = people, LanguageId = Player.LanguageId,
                Name = LanguageGenerator.PlaceName(Languages[Player.LanguageId], "people", id + Turn + 37),
                Ancestry = Player.Ancestry, Food = Player.Food * share, Wood = Player.Wood * share, Salt = Player.Salt * share,
                Cohesion = Player.Cohesion, Culture = (double[])Player.Culture.Clone() };
            Player.Population -= people; Player.Food -= daughter.Food; Player.Wood -= daughter.Wood; Player.Salt -= daughter.Salt;
            GuidedPreservedFood = remainingPreserved;
            Bands.Add(daughter); JoinDaughterToTribe(Player, daughter); InheritPlaceKnowledge(Player, daughter);
            InitializeGuidedBandSkills(daughter, Player);
            InheritGuidedStorageKnowledge(Player, daughter);
            NormalizeGuidedStorage(Player); NormalizeGuidedStorage(daughter);
            guidedHouseholds.Add(new GuidedHouseholdState { BandId = id, LastRegion = World.Cells[Player.CellId].RegionId,
                Temperament = (int)(PersonalityHash(Seed, id, 33) % 3) });
            GuidedTrust = Math.Min(100, GuidedTrust + 5); ApplyGuidedIdeologyEffect("households", "split");
            guidedLastKnownPopulation = Player.Population;
            return daughter.Name + " begins as a daughter band of your tribe with " + people + " people and its share of supplies. " +
                "It will forage and travel independently. Connected households support one additional influence per turn; reunions renew contact.";
        }

        private int GuidedHouseholdCost(GuidedHouseholdState state)
        {
            int distance = GuidedRegionDistance(World.Cells[Player.CellId].RegionId, World.Cells[Bands[state.BandId].CellId].RegionId);
            if (state.Away >= 6 && distance >= 2) return 3;
            return state.Away >= 3 || distance >= 2 ? 2 : 1;
        }

        public string GuidedDirectBand(int id, string order)
        {
            if (BattleLocked) return "Finish the battle before directing a household.";
            if (order == "roam") order = "explore";
            GuidedHouseholdState state = guidedHouseholds.Find(h => h.BandId == id);
            if (!GuidedSocietyEnabled || IsOver || state == null || state.Independent || Bands[id].Population <= 0) return "Choose a living daughter band within your tribe.";
            if (PendingGuidedDecision != null) return "Answer the current decision first.";
            if (order != "gather" && order != "return" && order != "explore") return "Guide this band to gather, return or explore.";
            int cost = GuidedHouseholdCost(state);
            if (Influence < cost) return "Reaching this household requires " + cost + " influence.";
            if (state.LastOrderTurn == Turn) return "This band has already received guidance this turn.";
            ResetGuidedStorageReport();
            SetGuidedInfluence(Influence - cost); state.LastOrderTurn = Turn; state.Direction = order; state.DirectedUntil = Turn + 2;
            GuidedReact(order); if (order == "return") GuidedShift(3, -2, 4); else if (order == "explore") GuidedShift(2, 4, 0);
            string result = Bands[id].Name + " will " + order + " for the next two turns. " + cost + " influence spent.";
            Log(result); return result;
        }

        private void AdvanceGuidedHouseholds()
        {
            foreach (GuidedHouseholdState state in guidedHouseholds)
            {
                Band band = Bands[state.BandId]; if (band.Population <= 0) continue;
                int region = World.Cells[band.CellId].RegionId, leaderRegion = World.Cells[Player.CellId].RegionId;
                bool directed = !state.Independent && state.DirectedUntil >= Turn;
                bool returnHome = directed && state.Direction == "return" || !state.Independent && !directed && state.Temperament == 0 && state.Away >= 3;
                if (returnHome)
                {
                    if (region != leaderRegion) GuidedTravelBand(band, leaderRegion);
                    else if (!MovementPointsEnabled) GuidedMoveSocialBand(band, Player.CellId);
                    else { int step = GuidedFirstStep(band.CellId, Player.CellId, new[] { region }); if (step >= 0) GuidedMoveSocialBand(band, step); }
                }
                else if (!(directed && state.Direction == "gather") && band.Food >= Upkeep(band) &&
                    (directed && state.Direction == "explore" || Turn % (state.Temperament == 0 ? 4 : 2) == 0))
                {
                    int[] options = GuidedRegionNeighborIds(region).Where(r => r != state.LastRegion || GuidedRegionNeighborIds(region).Length == 1).ToArray();
                    if (options.Length > 0)
                    {
                        int target = options.OrderByDescending(r => state.Temperament == 2 ? GuidedRegionDistance(leaderRegion, r) : 0)
                            .ThenBy(r => PersonalityHash(Seed, band.Id + r, Turn)).First();
                        state.LastRegion = region; GuidedTravelBand(band, target);
                    }
                }
                GuidedAutonomousForage(band); ResolveSaltHousehold(band);
                if (state.Independent) continue;
                if (band.CellId == Player.CellId)
                {
                    if (state.Away > 0) { Log(band.Name + " rejoins the main band. Contact is renewed and guidance again costs one influence."); GuidedTrust = Math.Min(100, GuidedTrust + GuidedCooperationTrustGain - 1); }
                    state.Away = 0;
                }
                else state.Away++;
                TribeMemberState membership = tribeMembers[band.Id]; membership.MissedReunions = state.Away;
                if (state.Away == 0) membership.LastReunionTurn = Turn;
                int awayLimit = state.Temperament == 0 ? 12 : state.Temperament == 1 ? 10 : 8;
                if (state.Away >= awayLimit && GuidedRegionDistance(leaderRegion, World.Cells[band.CellId].RegionId) >= 2)
                {
                    RememberGuidedStorageKnowledge(band);
                    state.Independent = true; membership.TribeId = band.Id; membership.Actions = 0;
                    int oldLanguage = band.LanguageId;
                    LanguageProfile language = LanguageGenerator.Branch(Languages[oldLanguage], Languages.Count, unchecked(Seed + band.Id * 73 + Turn));
                    Languages.Add(language); band.LanguageId = language.Id;
                    AddTribeEvent(TribeEventKind.Secession, band, Player, PlayerTribeId, oldLanguage, "A related people chooses its own path",
                        band.Name + " has lived apart for " + state.Away + " turns. It becomes independent peacefully, carrying shared origins and diverging speech.");
                }
                else if (state.Away == 3 || state.Away == 6)
                    Log(band.Name + " has spent " + state.Away + " turns apart. Guidance now costs " + GuidedHouseholdCost(state) + " influence; a reunion will renew contact.");
                if (!state.Independent) RevealTribeBand(band);
            }
        }

        // Distance tables are bounded caches on an immutable map. Land routes
        // follow actual connected hexes to their first regional entrance, even
        // where one named region contains disconnected pieces of coastline.
        private Dictionary<int, int> GuidedRegionDistances(int start)
        {
            Dictionary<int, int> cached;
            if (guidedRegionDistanceCache.TryGetValue(start, out cached)) return cached;
            Dictionary<int, int> distance = new Dictionary<int, int>(); Queue<int> queue = new Queue<int>();
            if (start < 0) return distance;
            distance.Add(start, 0); queue.Enqueue(start);
            while (queue.Count > 0)
            { int region = queue.Dequeue(); foreach (int next in GuidedRegionNeighborIds(region))
                if (!distance.ContainsKey(next)) { distance.Add(next, distance[region] + 1); queue.Enqueue(next); } }
            if (guidedRegionDistanceCache.Count >= 16) guidedRegionDistanceCache.Remove(guidedRegionDistanceOrder.Dequeue());
            guidedRegionDistanceCache.Add(start, distance); guidedRegionDistanceOrder.Enqueue(start);
            return distance;
        }

        private int GuidedRegionDistance(int first, int second)
        { int distance; return GuidedRegionDistances(first).TryGetValue(second, out distance) ? distance : 999; }

        private bool GuidedTravelBand(Band band, int destinationRegion)
        {
            int region = World.Cells[band.CellId].RegionId; if (region == destinationRegion) return false;
            Dictionary<int, int> distance = GuidedLandDistances(destinationRegion);
            int here = band.CellId; if (!distance.ContainsKey(here)) return false;
            while (distance[here] > 0)
            {
                int next = World.Cells[here].Neighbors.Where(n => distance.ContainsKey(n) && distance[n] == distance[here] - 1)
                    .OrderBy(n => n).DefaultIfEmpty(-1).First();
                if (next < 0) return false;
                // Movement points allow only the first real hex of that walk each turn.
                if (MovementPointsEnabled || World.Cells[next].RegionId != region) { GuidedMoveSocialBand(band, next); return true; }
                here = next;
            }
            return false;
        }

        private Dictionary<int, int> GuidedLandDistances(int destinationRegion)
        {
            Dictionary<int, int> distance;
            if (guidedLandDistanceCache.TryGetValue(destinationRegion, out distance)) return distance;
            distance = new Dictionary<int, int>(); Queue<int> queue = new Queue<int>();
            foreach (Cell cell in GuidedIndexedRegionCells(destinationRegion)) { distance.Add(cell.Id, 0); queue.Enqueue(cell.Id); }
            while (queue.Count > 0)
            {
                int here = queue.Dequeue();
                foreach (int next in World.Cells[here].Neighbors)
                    if (!distance.ContainsKey(next) && World.Cells[next].IsLand && World.Cells[next].Terrain != Terrain.Ice)
                    { distance.Add(next, distance[here] + 1); queue.Enqueue(next); }
            }
            if (guidedLandDistanceCache.Count >= 8) guidedLandDistanceCache.Remove(guidedLandDistanceOrder.Dequeue());
            guidedLandDistanceCache.Add(destinationRegion, distance); guidedLandDistanceOrder.Enqueue(destinationRegion);
            return distance;
        }

        private void GuidedMoveSocialBand(Band band, int cell, bool forced = false)
        {
            // A forced withdrawal after a fight ignores the hex-per-turn limit,
            // as retreats do in the older band rules.
            if (band.CellId == cell || !forced && !CanBandMoveAgain(band.Id)) return;
            // Do not auto-exchange the entire atlas before the first-contact
            // choice. A chosen route exchange explicitly adopts foreign names.
            if (Rules == SimulationRules.MobileUnits) RelocateBand(band, cell, false, EncounterKind.Move, false);
            else { band.CellId = cell; if (CulturalPlaceNames) DiscoverPlaces(band.Id, cell); }
        }
    }
}
