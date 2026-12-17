using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Clio.Simulation;

namespace Clio.Desktop
{
    /// <summary>How the computer plays a guided story while autoplay is on.</summary>
    public enum GuidedPlaystyle { Balanced, Aggressive, Defensive, Exploratory, Diplomatic }

    // Read-only policy: every effect still goes through the same recorded
    // commands as a human player. Never inspect hidden terrain or unseen bands.
    public static class GuidedAutoplayPolicy
    {
        public static readonly GuidedPlaystyle[] Styles =
        { GuidedPlaystyle.Balanced, GuidedPlaystyle.Aggressive, GuidedPlaystyle.Defensive, GuidedPlaystyle.Exploratory, GuidedPlaystyle.Diplomatic };

        public static string Name(GuidedPlaystyle style)
        {
            switch (style)
            {
                case GuidedPlaystyle.Aggressive: return "Aggressive";
                case GuidedPlaystyle.Defensive: return "Defensive";
                case GuidedPlaystyle.Exploratory: return "Exploratory";
                case GuidedPlaystyle.Diplomatic: return "Diplomatic";
                default: return "Balanced";
            }
        }

        public static string Description(GuidedPlaystyle style)
        {
            switch (style)
            {
                case GuidedPlaystyle.Aggressive: return "Keeps lean stores, hunts and fights readily, presses enemies at war and never retreats from a battle.";
                case GuidedPlaystyle.Defensive: return "Builds deep reserves, keeps households together, travels rarely and withdraws from battles it is likely to lose.";
                case GuidedPlaystyle.Exploratory: return "Keeps enough food for the road, explores unfamiliar regions often and follows reports of other peoples.";
                case GuidedPlaystyle.Diplomatic: return "Shares when reserves allow, proposes truces and alliances, welcomes neighbors and prefers mediation.";
                default: return "Steady stores, occasional exploration and ordinary trade: a moderate course between the other styles.";
            }
        }

        // Turns of food the style tries to hold before optional travel.
        internal static double FoodTarget(GuidedPlaystyle style)
        {
            switch (style)
            {
                case GuidedPlaystyle.Aggressive: return 2.6;
                case GuidedPlaystyle.Defensive: return 4.5;
                case GuidedPlaystyle.Exploratory: return 2.8;
                case GuidedPlaystyle.Diplomatic: return 3.5;
                default: return 3.5;
            }
        }

        internal static int TravelInterval(GuidedPlaystyle style)
        {
            switch (style)
            {
                case GuidedPlaystyle.Aggressive: return 3;
                case GuidedPlaystyle.Defensive: return 8;
                case GuidedPlaystyle.Exploratory: return 2;
                case GuidedPlaystyle.Diplomatic: return 5;
                default: return 4;
            }
        }

        private static bool Explores(GuidedPlaystyle style) { return style != GuidedPlaystyle.Defensive; }

        public static string NextCommand(Game game, GuidedPlaystyle style, int actionsThisTurn,
            bool movedThisTurn, int lastMoveTurn, int previousRegion)
        {
            if (game == null || !game.GuidedOpening || game.IsOver) return "";
            if (game.BattleLocked) return BattleCommand(game, style);
            GuidedDecision decision = game.PendingGuidedDecision;
            if (decision != null) return DecisionCommand(game, style, decision);
            if (game.Turn == 1) return "end";
            if (game.Turn == 2) return game.Influence > 0 && actionsThisTurn == 0 ? "guided-gather" : "end";
            // A walk already under way, or a band that has stepped this turn,
            // never receives a second travel order in the same turn.
            bool moved = movedThisTurn || game.GuidedTravelPlan != null || game.MovementPointsEnabled && !game.CanBandMoveAgain(game.Player.Id);
            if (game.GuidedJourneysEnabled)
                return NextJourneyCommand(game, style, actionsThisTurn, moved, lastMoveTurn, previousRegion);
            if (game.Influence < 1 || actionsThisTurn >= 6) return "end";

            double upkeep = Math.Max(1, game.Upkeep(game.Player));
            double foodTurns = game.Player.Food / upkeep;
            GuidedResourceYield raw = game.GuidedGatherForecast();
            GuidedStorageGain gain = game.GuidedStorageEnabled ? game.GuidedGatherStorageForecast() : null;
            double food = gain == null ? raw.Food : gain.Food, wood = gain == null ? raw.Wood : gain.Wood;
            double target = FoodTarget(style);
            bool woodLow = game.Player.Wood < WoodEconomy.FuelNeed(game.Player) * 2;
            if (foodTurns < 1.5 && food > 0 || woodLow && wood > 0)
                return "guided-gather";

            int here = game.World.Cells[game.Player.CellId].RegionId;
            GuidedRegionDestination[] routes = moved ? new GuidedRegionDestination[0] : game.GuidedDestinations();
            GuidedRegionDestination best = routes.OrderByDescending(r => RouteScore(game, style, r, previousRegion))
                .ThenBy(r => r.RegionId).FirstOrDefault();
            GuidedOpportunity bounty = best == null ? null : game.GuidedOpportunities.FirstOrDefault(o => o.RegionId == best.RegionId &&
                o.EndTurn >= game.Turn && o.StartTurn <= game.Turn + 2);
            bool abundanceHere = game.GuidedOpportunityFoodMultiplier(here) > 1;

            if (game.FantasyRelationsEnabled && actionsThisTurn == 0 && foodTurns >= 3 && game.Turn % 2 == 0)
            {
                string proposal = FantasyProposal(game, style);
                if (proposal.Length > 0) return proposal;
            }
            if (!game.FantasyRelationsEnabled && game.GuidedCanMeetNeighbor && foodTurns >= 3 &&
                (style == GuidedPlaystyle.Diplomatic && game.Turn % 2 == 0 || style == GuidedPlaystyle.Balanced && game.Turn % 4 == 0))
            {
                string exchange = style == GuidedPlaystyle.Diplomatic && game.GuidedNeighborActionReason("hospitality").Length == 0 ? "hospitality" :
                    game.GuidedNeighborActionReason("routes").Length == 0 ? "routes" : "";
                if (exchange.Length > 0) return "guided-neighbor:" + exchange;
            }
            if (!abundanceHere && bounty != null && foodTurns >= 2 && best != null)
                return "guided-move:" + best.CellId.ToString(CultureInfo.InvariantCulture);
            if (foodTurns < target && food > 0) return "guided-gather";
            int travelInterval = TravelInterval(style);
            if (best != null && foodTurns >= 2 && !abundanceHere && game.Turn - lastMoveTurn >= travelInterval)
                return "guided-move:" + best.CellId.ToString(CultureInfo.InvariantCulture);
            // Unproductive ground is a reason to leave, even in lean times.
            if (best != null && foodTurns < 2 && food <= 0)
                return "guided-move:" + best.CellId.ToString(CultureInfo.InvariantCulture);
            return "end";
        }

        private static string NextJourneyCommand(Game game, GuidedPlaystyle style, int actionsThisTurn,
            bool movedThisTurn, int lastMoveTurn, int previousRegion)
        {
            if (game.BattleLocked) return BattleCommand(game, style);
            if (actionsThisTurn >= 6) return "end";
            string cropCollection = AgricultureCollectionCommand(game, style);
            if (cropCollection.Length > 0) return cropCollection;
            double upkeep = Math.Max(1, game.Upkeep(game.Player)), foodTurns = game.Player.Food / upkeep;
            FantasyCommitmentInfo[] promises = game.FantasyCommitments.Where(p =>
                (p.Status == "Active" || p.Status == "Ready") && p.DeadlineTurn >= game.Turn).OrderBy(p => p.DeadlineTurn).ThenBy(p => p.Id).ToArray();
            double deliveryReserve = 0;
            foreach (FantasyCommitmentInfo promise in promises)
            {
                GuidedDecisionOption delivery = promise.Actions.FirstOrDefault(a => a.Id == "fulfil" && a.Enabled);
                double foodCost = promise.DeliveryFood;
                if (delivery != null && game.Player.Food - foodCost >= 2 * upkeep)
                    return "fantasy-commitment:" + promise.Id + ":fulfil";
                if (delivery != null) deliveryReserve = Math.Max(deliveryReserve, foodCost + 2 * upkeep);
            }
            if (game.Influence < 1) return "end";
            GuidedResourceYield raw = game.GuidedGatherForecast();
            GuidedStorageGain gain = game.GuidedStorageEnabled ? game.GuidedGatherStorageForecast() : null;
            double food = gain == null ? raw.Food : gain.Food, wood = gain == null ? raw.Wood : gain.Wood;
            double target = FoodTarget(style);
            int here = game.World.Cells[game.Player.CellId].RegionId;
            bool quietWoodland = promises.Any(p => p.RegionId == here && p.Id.StartsWith("stewardship:", StringComparison.Ordinal));
            GuidedRegionDestination[] routes = movedThisTurn ? new GuidedRegionDestination[0] : game.GuidedDestinations();
            GuidedRegionDestination best = routes.OrderByDescending(r => RouteScore(game, style, r, previousRegion) -
                (promises.Any(p => p.RegionId == r.RegionId && p.Id.StartsWith("stewardship:", StringComparison.Ordinal)) ? 100 : 0))
                .ThenBy(r => r.RegionId).FirstOrDefault();
            // A voluntary woodland rest must survive ordinary supply planning.
            // Only imminent hunger with no move left permits gathering there.
            bool canGather = !quietWoodland || foodTurns < 1 && best == null && food > 0;
            bool woodLow = game.Player.Wood < WoodEconomy.FuelNeed(game.Player) * 2;
            if (foodTurns < 1.5 && food > 0 || woodLow && wood > 0)
            {
                if (canGather) return "guided-gather";
                if (best != null) return "guided-move:" + best.CellId.ToString(CultureInfo.InvariantCulture);
            }
            if (game.Player.Food < deliveryReserve && food > 0 && canGather) return "guided-gather";
            JourneyDestination[] journeys = movedThisTurn ? new JourneyDestination[0] : game.GuidedJourneys();
            if (foodTurns >= 2)
                foreach (FantasyCommitmentInfo promise in promises)
                {
                    // The four quiet turns can pass anywhere; do not arrive so
                    // early that routine replenishment would break the promise.
                    if (promise.Id.StartsWith("stewardship:", StringComparison.Ordinal) && game.Turn < promise.DeadlineTurn - 4) continue;
                    JourneyDestination route = journeys.FirstOrDefault(r => r.Id == "commitment:" + promise.Id && r.CanTravel);
                    if (route != null) return "guided-journey:" + route.Id;
                }
            if (game.GuidedAgricultureEnabled && !movedThisTurn)
            {
                AgricultureSiteInfo returnSite = game.GuidedAgricultureSites.Where(s => !s.IsHere && s.FoodStored >= upkeep &&
                    game.GuidedStorageForecast(game.Player.Id, s.FoodStored, 0, 0).Food >= upkeep &&
                    s.ReturnUntilTurn >= game.Turn && (s.ReturnUntilTurn <= game.Turn + 2 || foodTurns < target))
                    .OrderBy(s => s.ReturnUntilTurn).ThenBy(s => s.Id).FirstOrDefault();
                JourneyDestination cropRoute = returnSite == null ? null : journeys.FirstOrDefault(j => j.Id == "agriculture:" + returnSite.Id && j.CanTravel);
                if (cropRoute != null && foodTurns >= 1.5) return "guided-journey:" + cropRoute.Id;
            }
            if (foodTurns < target && food > 0)
            {
                if (canGather) return "guided-gather";
                if (best != null) return "guided-move:" + best.CellId.ToString(CultureInfo.InvariantCulture);
            }
            if (actionsThisTurn == 0 && game.Turn % 2 == 0 &&
                game.Player.Food - Math.Max(8, Math.Ceiling(game.Player.Population * .3)) >= upkeep * 2)
            {
                string proposal = FantasyProposal(game, style);
                if (proposal.Length > 0) return proposal;
            }
            // Honour the labour the player committed to local plots. Urgent
            // supply needs and existing promises were considered above.
            if (game.GuidedAgricultureEnabled && game.GuidedAgricultureSites.Any(s => s.IsHere && s.Practice != "tending" &&
                (s.Growing || s.Running && s.FoodStored <= s.FoodCapacity * .35)))
                return "end";
            int interval = TravelInterval(style);
            if (Explores(style) && foodTurns >= 2 && game.Turn - lastMoveTurn >= interval)
            {
                JourneyDestination route = journeys.Where(r => r.CanTravel && (r.Id == "rumor-dwarf" || r.Id == "rumor-elf" ||
                    r.Id.StartsWith("visit:", StringComparison.Ordinal) && r.PartnerBandId >= 0 && !game.GuidedHasMetPeople(r.PartnerBandId) &&
                    (style == GuidedPlaystyle.Aggressive || FriendlyJourney(game, r.PartnerBandId))))
                    .OrderBy(r => r.Id.StartsWith("visit:", StringComparison.Ordinal) ? 0 : 1)
                    .ThenBy(r => r.Id).FirstOrDefault();
                if (route != null) return "guided-journey:" + route.Id;
            }
            bool abundanceHere = game.GuidedOpportunityFoodMultiplier(here) > 1;
            GuidedOpportunity bounty = best == null ? null : game.GuidedOpportunities.FirstOrDefault(o => o.RegionId == best.RegionId &&
                o.EndTurn >= game.Turn && o.StartTurn <= game.Turn + 2);
            if (best != null && (!abundanceHere && foodTurns >= 2 && (bounty != null || game.Turn - lastMoveTurn >= interval) || foodTurns < 2 && food <= 0))
                return "guided-move:" + best.CellId.ToString(CultureInfo.InvariantCulture);
            return "end";
        }

        private static bool FriendlyJourney(Game game, int bandId)
        {
            FantasyRelationInfo relation = game.FantasyRelationship(game.Player.Id, bandId);
            return relation != null && !relation.AtWar && relation.Score > -35;
        }

        private static string AgricultureCollectionCommand(Game game, GuidedPlaystyle style)
        {
            if (!game.GuidedAgricultureEnabled || !game.GuidedAgricultureIntroduced) return "";
            double upkeep = Math.Max(1, game.Upkeep(game.Player));
            // Use the same reserve target as gathering. Otherwise autoplay pays
            // influence for wild food while an available harvest waits.
            double target = FoodTarget(style);
            bool needsFood = game.Player.Food < upkeep * target;
            bool needsWood = game.Player.Wood < WoodEconomy.FuelNeed(game.Player) * 2;
            foreach (AgricultureSiteInfo site in game.GuidedAgricultureSites.Where(s => s.IsHere &&
                ((needsFood || s.ReturnUntilTurn <= game.Turn + 2) && s.FoodStored > 0 || needsWood && s.WoodStored > 0)))
            {
                string id = "collect:" + site.Id.ToString(CultureInfo.InvariantCulture);
                if (game.GuidedAgricultureOptions.Any(o => o.Id == id && o.Enabled)) return "guided-agriculture:" + id;
            }
            return "";
        }

        private static double RouteScore(Game game, GuidedPlaystyle style, GuidedRegionDestination route, int previousRegion)
        {
            double score = route.RegionId == previousRegion ? -20 : 0;
            GuidedLandMemory memory = game.GuidedMemory(route.RegionId);
            if (style == GuidedPlaystyle.Exploratory) score += memory == null ? 12 : -Math.Min(8, memory.Visits);
            else if (style == GuidedPlaystyle.Balanced || style == GuidedPlaystyle.Aggressive) score += memory == null ? 6 : memory.FamiliarityBonus * 10 - Math.Min(4, memory.Visits) * .5;
            else if (memory != null) score += memory.FamiliarityBonus * 20;
            GuidedOpportunity opportunity = game.GuidedOpportunities.FirstOrDefault(o => o.RegionId == route.RegionId &&
                o.EndTurn >= game.Turn && o.StartTurn <= game.Turn + 2);
            if (opportunity != null) score += 40;
            // Only the positions of visible people may attract a social style:
            // peaceful contacts for diplomats, enemies at war for the aggressive.
            if (style == GuidedPlaystyle.Diplomatic || style == GuidedPlaystyle.Aggressive)
            {
                if (game.FantasyPeoplesEnabled)
                    foreach (int id in game.GuidedFantasyBandIds)
                    {
                        Band other = game.Bands[id];
                        if (other.Population <= 0 || !game.Explored.Contains(other.CellId) || game.World.Cells[other.CellId].RegionId != route.RegionId) continue;
                        FantasyRelationInfo relation = game.FantasyRelationsEnabled ? game.FantasyRelationship(game.Player.Id, id) : null;
                        bool war = relation != null && relation.AtWar;
                        if (style == GuidedPlaystyle.Aggressive) score += war ? 25 : 4;
                        else if (!war) score += 25;
                    }
                else if (game.GuidedNeighborBandId >= 0)
                {
                    Band other = game.Bands[game.GuidedNeighborBandId];
                    if (other.Population > 0 && game.Explored.Contains(other.CellId) &&
                        game.World.Cells[other.CellId].RegionId == route.RegionId) score += style == GuidedPlaystyle.Diplomatic ? 25 : 8;
                }
            }
            return score;
        }

        /// <summary>The recorded command that answers a pending decision, or "" when nothing can be chosen.</summary>
        public static string DecisionCommand(Game game, GuidedPlaystyle style, GuidedDecision decision)
        {
            if (decision == null) return "";
            GuidedDecisionOption choice = ChooseDecision(game, style, decision);
            if (choice != null) return "guided-choice:" + decision.Id + ":" + choice.Id;
            return game.GuidedHarvestLegacyOpen ? "guided-harvest-postpone" : "";
        }

        public static GuidedDecisionOption ChooseDecision(Game game, GuidedPlaystyle style, GuidedDecision decision)
        {
            string[] preferred;
            string id = decision.Id;
            double upkeep = Math.Max(1, game.Upkeep(game.Player));
            bool lean = game.Player.Food < upkeep * 3;
            if (game.FantasyRelationsEnabled && id.StartsWith("fantasy:", StringComparison.Ordinal)) preferred = FantasyDecisionPreferences(style, lean);
            else if (id.StartsWith("harvest-legacy:", StringComparison.Ordinal)) preferred =
                style == GuidedPlaystyle.Exploratory ? new[] { "teach", "share", "store" } :
                style == GuidedPlaystyle.Diplomatic ? new[] { "share", "teach", "store" } : new[] { "store", "teach", "share" };
            else if (id == "agriculture-intro") preferred = lean ? new[] { "defer" } :
                style == GuidedPlaystyle.Exploratory || style == GuidedPlaystyle.Aggressive ? new[] { "tending", "defer" } : new[] { "mixed", "tending", "defer" };
            else if (id == "leadership") preferred = style == GuidedPlaystyle.Defensive || style == GuidedPlaystyle.Aggressive ?
                new[] { "provider", "council", "ancestral" } : new[] { "council", "provider", "ancestral" };
            else if (id == "contact") preferred = style == GuidedPlaystyle.Diplomatic ? new[] { "share", "routes" } : new[] { "routes", "share" };
            else if (id == "second-adviser") preferred = new[] { style == GuidedPlaystyle.Exploratory || style == GuidedPlaystyle.Aggressive ? "paths" :
                style == GuidedPlaystyle.Diplomatic ? "peace" : "stores" };
            else if (id.StartsWith("surplus:", StringComparison.Ordinal)) preferred = style == GuidedPlaystyle.Diplomatic &&
                game.Player.Food >= upkeep * 4 ? new[] { "share", "cure", "smoke", "fresh" } : new[] { "cure", "smoke", "fresh" };
            else if (id.StartsWith("households:", StringComparison.Ordinal)) preferred =
                style == GuidedPlaystyle.Defensive || style == GuidedPlaystyle.Balanced ? new[] { "together", "split" } : new[] { "split", "together" };
            else if (id.StartsWith("hunt:", StringComparison.Ordinal)) preferred =
                style == GuidedPlaystyle.Aggressive || style == GuidedPlaystyle.Exploratory && game.Player.Food < upkeep * 2 ||
                style == GuidedPlaystyle.Balanced && game.Player.Food < upkeep * 1.5 ? new[] { "hunt", "leave" } : new[] { "leave", "hunt" };
            else preferred = new string[0];
            foreach (string optionId in preferred)
            {
                GuidedDecisionOption option = decision.Options.FirstOrDefault(o => o.Id == optionId && o.Enabled);
                if (option != null) return option;
            }
            return decision.Options.FirstOrDefault(o => o.Enabled);
        }

        private static string[] FantasyDecisionPreferences(GuidedPlaystyle style, bool lean)
        {
            if (style == GuidedPlaystyle.Aggressive)
                return lean ? new[] { "guard", "threaten", "refuse", "seize", "wait", "neutral", "routes", "trade", "craft" } :
                    new[] { "war", "seize", "threaten", "guard", "refuse", "craft", "trade", "routes", "parley", "neutral", "wait", "treaty", "teach", "aid", "peace", "mercy", "tribute" };
            if (lean)
                return style == GuidedPlaystyle.Diplomatic ? new[] { "mediate", "peace", "parley", "mercy", "neutral", "wait", "refuse", "guard", "routes", "trade" } :
                    new[] { "guard", "wait", "neutral", "refuse", "routes", "peace", "parley", "trade", "craft" };
            switch (style)
            {
                case GuidedPlaystyle.Defensive:
                    return new[] { "craft", "trade", "guard", "teach", "treaty", "peace", "wait", "neutral", "refuse", "routes", "aid", "share", "mercy", "tribute" };
                case GuidedPlaystyle.Exploratory:
                    return new[] { "routes", "teach", "trade", "parley", "treaty", "peace", "mediate", "neutral", "guard", "wait", "aid", "refuse", "mercy" };
                case GuidedPlaystyle.Diplomatic:
                    return new[] { "mediate", "peace", "treaty", "mercy", "parley", "aid", "share", "hospitality", "teach", "trade", "routes", "tribute", "neutral", "wait", "refuse" };
                default:
                    return new[] { "trade", "treaty", "routes", "teach", "parley", "peace", "craft", "guard", "mediate", "neutral", "aid", "wait", "refuse", "mercy", "share", "tribute" };
            }
        }

        private static string FantasyProposal(Game game, GuidedPlaystyle style)
        {
            if (!game.FantasyRelationsEnabled) return "";
            // Only established contacts can receive proposals. This never
            // searches unseen bands or uses their hidden positions as a route.
            int[] known = game.GuidedFantasyBandIds.Where(game.GuidedHasMetPeople).OrderByDescending(id =>
                { FantasyRelationInfo relation = game.FantasyRelationship(game.Player.Id, id); return relation != null && relation.AtWar; }).ThenBy(id => id).ToArray();
            double ours = EncounterRules.Band(game, game.Player).Strength;
            foreach (int id in known)
            {
                FantasyRelationInfo relation = game.FantasyRelationship(game.Player.Id, id);
                if (relation == null) continue;
                double theirs = EncounterRules.Band(game, game.Bands[id]).Strength;
                string[] preferences;
                if (style == GuidedPlaystyle.Aggressive)
                    preferences = relation.AtWar ? (ours >= theirs * 1.1 ? new[] { "attack" } : new[] { "truce" }) :
                        relation.Score <= -30 && ours >= theirs * 1.5 ? new[] { "declare-war" } : new string[0];
                else if (style == GuidedPlaystyle.Diplomatic)
                    preferences = relation.AtWar ? new[] { "truce" } : new[] { "alliance", "hospitality", "gift-food" };
                else if (style == GuidedPlaystyle.Defensive)
                    preferences = relation.AtWar ? new[] { "truce" } : game.Turn % 6 == 0 ? new[] { "alliance", "hospitality" } : new string[0];
                else if (style == GuidedPlaystyle.Exploratory)
                    preferences = relation.AtWar ? (ours >= theirs * 1.4 ? new string[0] : new[] { "truce" }) : game.Turn % 4 == 0 ? new[] { "hospitality", "gift-food" } : new string[0];
                else
                    preferences = relation.AtWar ? (ours >= theirs * 1.6 ? new[] { "attack" } : new[] { "truce" }) : game.Turn % 4 == 0 ? new[] { "alliance", "hospitality" } : new string[0];
                GuidedDecisionOption[] options = game.FantasyDiplomacyOptions(id);
                foreach (string action in preferences)
                {
                    GuidedDecisionOption option = options.FirstOrDefault(o => o.Id == action && o.Enabled);
                    if (option != null) return "fantasy-diplomacy:" + id.ToString(CultureInfo.InvariantCulture) + ":" + option.Id;
                }
            }
            return "";
        }

        /// <summary>Resolves the open tactical battle with the style's appetite for risk.</summary>
        public static string BattleCommand(Game game, GuidedPlaystyle style)
        {
            BattleState battle = game == null ? null : game.Battle;
            if (battle == null) return "";
            if (battle.Phase == BattlePhase.Finished) return "battle-close";
            double ours = battle.Formations.Where(f => f.Side == 0 && f.Alive).Sum(f => f.Strength);
            double theirs = battle.Formations.Where(f => f.Side != 0 && f.Alive).Sum(f => f.Strength);
            double retreatAbove = style == GuidedPlaystyle.Aggressive ? Double.PositiveInfinity :
                style == GuidedPlaystyle.Defensive || style == GuidedPlaystyle.Diplomatic ? 1.15 : 1.6;
            if (theirs > ours * retreatAbove && game.CanRetreatBattle()) return "battle-retreat";
            return "battle-auto";
        }
    }
}
