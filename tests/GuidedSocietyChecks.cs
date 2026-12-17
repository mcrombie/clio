using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using Clio.Simulation;

namespace Clio.Tests
{
    public static class GuidedSocietyChecks
    {
        private static int assertions;
        public static string PacingReport { get; private set; }

        public static int Run()
        {
            assertions = 0;
            CheckOpeningAndChoices();
            CheckDiplomacy();
            CheckHouseholds();
            CheckCampaigns();
            return assertions;
        }

        private static Game NewGame(int seed)
        {
            Game game = new Game(new GameSettings(seed, LanguageStyle.Flowing, Ancestry.Human, false, "Zholhen") {
                FoundingCulture = CultureTemplateId.Zhol, Pace = HistoryPace.Abstract, Rules = SimulationRules.MobileUnits,
                CulturalPlaceNames = true, SaltEnabled = true, TribesEnabled = true, TerrainTravelEnabled = true,
                BandPersonalitiesEnabled = true, GatheringsEnabled = true, GuidedOpening = true });
            game.EnableGuidedWildlife(); game.EnableGuidedForagerEconomy();
            return game;
        }

        private static void CheckOpeningAndChoices()
        {
            Game game = NewGame(713);
            Check(game.Bands.Count == 2 && game.GuidedNeighborBandId == 1, "The upgraded opening starts with two actual human bands.");
            Check(!game.Explored.Contains(game.Bands[1].CellId), "The neighboring people starts outside known land.");
            Check(game.GuidedInfluencePerTurn == 1 && game.Influence == 0 && game.PendingGuidedDecision == null, "The first evening begins without orders or an event choice.");
            double food = game.Player.Food;
            game.GuidedGather();
            Check(game.Player.Food == food && game.Influence == 0, "The first evening cannot be exploited for gathering.");
            game.EndTurn();
            Check(game.Turn == 2 && game.Influence == 1 && game.Player.Food == food, "The introductory night grants influence without consuming reserves.");
            AdvanceFed(game, 5);
            Check(game.PendingGuidedDecision != null && game.PendingGuidedDecision.Id == "leadership", "Turn five introduces the leadership event.");
            string before = Snapshot(game);
            game.EndTurn(); game.GuidedGather(); game.ResolveGuidedDecision("missing", "council"); game.ResolveGuidedDecision("leadership", "missing");
            Check(before == Snapshot(game), "Pending decisions and invalid choices cannot spend, advance or mutate the story.");
            game.Player.Food = 0;
            Check(!game.PendingGuidedDecision.Options.First(o => o.Id == "provider").Enabled, "An unaffordable leadership feast is disabled.");
            before = Snapshot(game); game.ResolveGuidedDecision("leadership", "provider");
            Check(before == Snapshot(game), "An unaffordable feast cannot partially establish authority.");
            game.Player.Food = 800;
            int trust = game.GuidedTrust, influence = game.Influence;
            game.ResolveGuidedDecision("leadership", "council");
            Check(game.GuidedTrust == trust + 10 && game.GuidedInfluencePerTurn == 2 && game.Influence == influence,
                "Council consent increases conditional income without retroactively minting influence.");
            before = Snapshot(game); game.ResolveGuidedDecision("leadership", "council");
            Check(before == Snapshot(game), "A resolved leadership event cannot be replayed for repeated rewards.");
            Set(game, "<GuidedTrust>k__BackingField", 54);
            Check(game.GuidedInfluencePerTurn == 1, "Council income ends when trust falls below its stated threshold.");
            Set(game, "<GuidedTrust>k__BackingField", 65);
            AdvanceFed(game, 10);
            ResolveExcept(game, "second-adviser");
            Check(game.PendingGuidedDecision != null && game.PendingGuidedDecision.Id == "second-adviser", "The second adviser is offered on turn ten.");
            Check(game.PendingGuidedDecision.Options.Select(o => o.Id).SequenceEqual(new[] { "stores", "paths", "peace" }), "Three distinct advisory perspectives are available.");
            game.ResolveGuidedDecision("second-adviser", "stores");
            Check(game.GuidedSecondAdviserTitle == "Stores Keeper", "The chosen adviser becomes the active second voice.");
            int affinity = game.GuidedSecondAdviserAffinity;
            game.GuidedGather(); ResolveAll(game, false);
            Check(game.GuidedSecondAdviserAffinity == affinity + 1, "Gathering earns the Stores Keeper's approval.");
            game.Player.Food = 10;
            Check(game.GuidedSecondAdviserCounsel.Contains("Gather before"), "Stores advice responds to actual low food rather than generic repetition.");

            Game ancestral = AtLeadership(714);
            ancestral.ResolveGuidedDecision("leadership", "ancestral");
            Check(ancestral.GuidedInfluencePerTurn == 2, "Ancestral leadership earns income in the founding region.");
            ancestral.GuidedMove(ancestral.GuidedDestinations()[0].CellId);
            Check(ancestral.GuidedInfluencePerTurn == 1, "Ancestral authority bonus is lost when travelling away from the hearth.");
            Game provider = AtLeadership(715);
            food = provider.Player.Food; double upkeep = provider.Upkeep(provider.Player);
            provider.ResolveGuidedDecision("leadership", "provider");
            Check(Near(provider.Player.Food, food - upkeep), "Provider leadership pays exactly the advertised feast cost.");
            provider.Player.Food = upkeep;
            Check(provider.GuidedInfluencePerTurn == 1, "Provider authority is conditional on reserves.");
        }

        private static Game AtLeadership(int seed)
        {
            Game game = NewGame(seed); AdvanceFed(game, 5); game.Player.Food = 800;
            return game;
        }

        private static void CheckDiplomacy()
        {
            Game game = AtLeadership(811); game.ResolveGuidedDecision("leadership", "council");
            Band neighbor = game.Bands[game.GuidedNeighborBandId]; neighbor.CellId = game.Player.CellId;
            Call(game, "UpdateGuidedSocialContact");
            Check(game.GuidedContactMade && game.PendingGuidedDecision.Id == "contact", "Meeting a living neighboring band triggers first contact.");
            double combined = game.Player.Food + neighbor.Food, food = game.Player.Food;
            double gift = Math.Ceiling(game.Player.Population * .4);
            game.ResolveGuidedDecision("contact", "share");
            Check(Near(game.Player.Food, food - gift) && Near(combined, game.Player.Food + neighbor.Food), "First-contact generosity transfers real food without creating it.");
            Check(game.GuidedRelationshipSummary.Contains("friendly") && game.GuidedRelationMemories.Length == 1, "Sharing creates goodwill and a relationship memory.");
            double welcomingForecast = game.GuidedGatherForecast().Food;
            int influence = game.Influence;
            game.GuidedNeighborAction("exclude");
            Check(game.Influence == influence - 1 && game.GuidedRelationMemories.Length == 2 && game.GuidedGatherForecast().Food < welcomingForecast,
                "Exclusion costs influence, removes cooperative gathering and leaves a grievance.");
            string before = Snapshot(game); game.GuidedNeighborAction("gift");
            Check(before == Snapshot(game), "A second diplomatic exchange in the same turn is rejected without costs.");
            int excludedRegion = game.World.Cells[game.Player.CellId].RegionId;
            game.EndTurn();
            Check(game.World.Cells[neighbor.CellId].RegionId != excludedRegion, "Excluded neighbors leave the actual region on their following turn.");
            neighbor.CellId = game.Player.CellId;
            game.Player.Food = 0; ResolveAll(game, false);
            before = Snapshot(game); game.GuidedNeighborAction("gift");
            Check(before == Snapshot(game), "An unaffordable diplomatic gift is rejected without cost or goodwill.");
            game.Player.Food = 800; neighbor.Food = 500;
            game.GuidedNeighborAction("hospitality");
            Check(game.GuidedRelationMemories.Last().Contains("gift"), "Hospitality is recorded as an actual exchange.");
            Check((int)Get(game, "guidedExclusionUntil") < game.Turn || (int)Get(game, "guidedExcludedRegion") != excludedRegion,
                "Renewed hospitality in the excluded region cancels the prior temporary exclusion.");
            neighbor.CellId = game.Player.CellId; neighbor.Food = 500;
            game.Player.Food = 15;
            double beforeNeighbor = neighbor.Food;
            Call(game, "AdvanceGuidedNeighbor");
            Check(game.Player.Food > 15 && neighbor.Food < beforeNeighbor, "Friendly neighbors repay remembered help from their own available stock.");

            Game routes = AtLeadership(812); routes.ResolveGuidedDecision("leadership", "council");
            Band other = routes.Bands[routes.GuidedNeighborBandId];
            PlaceKnowledge foreign = routes.KnownPlaces(other.Id).First(p => routes.KnownPlace(routes.Player.Id, p.CellId) == null);
            string original = routes.Place(routes.Player.CellId);
            other.CellId = routes.Player.CellId; Call(routes, "UpdateGuidedSocialContact");
            routes.ResolveGuidedDecision("contact", "routes");
            Check(routes.KnownPlace(routes.Player.Id, foreign.CellId) != null && routes.Place(foreign.CellId) == foreign.Name,
                "A route exchange adopts an unknown foreign place name.");
            Check(routes.Place(routes.Player.CellId) == original, "A route exchange keeps an already established native place name.");
        }

        private static void CheckHouseholds()
        {
            Game game = NewGame(921); AdvanceFed(game, 14); ResolveExcept(game, "households:");
            GuidedDecision decision = game.PendingGuidedDecision;
            Check(decision != null && decision.Id.StartsWith("households:", StringComparison.Ordinal), "A sufficiently supplied band can propose a daughter household after turn fourteen.");
            int population = game.Bands.Sum(b => b.Population);
            double food = game.Bands.Sum(b => b.Food), salt = game.Bands.Sum(b => b.Salt), wood = game.Bands.Sum(b => b.Wood);
            game.ResolveGuidedDecision(decision.Id, "split");
            Band daughter = game.Bands[game.GuidedHouseholds[0].BandId];
            Check(game.Bands.Sum(b => b.Population) == population && Near(game.Bands.Sum(b => b.Food), food) && Near(game.Bands.Sum(b => b.Salt), salt) && Near(game.Bands.Sum(b => b.Wood), wood),
                "A daughter household conserves people, food, salt and wood.");
            Check(daughter.LanguageId == game.Player.LanguageId && game.TribeOf(daughter.Id) == game.PlayerTribeId && game.GuidedHouseholds[0].Cost == 1,
                "A new daughter shares language and polity, with inexpensive guidance.");
            Check(game.GuidedInfluencePerTurn == 3 && game.ActionsFor(daughter.Id) == 0, "Connected households support influence but do not gain directly controlled actions.");
            int influence = game.Influence;
            game.GuidedDirectBand(daughter.Id, "gather");
            Check(game.Influence == influence - 1, "Initial daughter guidance costs one influence.");
            string before = Snapshot(game); game.GuidedDirectBand(daughter.Id, "return");
            Check(before == Snapshot(game), "Repeated guidance to one band in the same turn is rejected.");
            daughter.Food = 0; daughter.Wood = 0;
            game.EndTurn(); ResolveAll(game, false);
            Check(daughter.Population > 0 && daughter.Food > 0 && daughter.Wood > 0, "The daughter gathers and feeds itself while the player ends a turn.");

            object state = ((IList)Get(game, "guidedHouseholds"))[0];
            Set(state, "Away", 3);
            Check(game.GuidedHouseholds[0].Cost == 2, "Missed contact increases guidance cost to two.");
            Dictionary<int, int> distances = (Dictionary<int, int>)Call(game, "GuidedRegionDistances", game.World.Cells[game.Player.CellId].RegionId);
            Cell remote = game.World.Cells.First(c => c.IsLand && c.Terrain != Terrain.Ice && distances.ContainsKey(c.RegionId) && distances[c.RegionId] == 2);
            daughter.CellId = remote.Id; Set(state, "Away", 6);
            Check(game.GuidedHouseholds[0].Cost == 3, "Distance and longer neglect increase guidance cost to three.");
            Call(game, "SetGuidedInfluence", 2); before = Snapshot(game);
            game.GuidedDirectBand(daughter.Id, "return");
            Check(before == Snapshot(game), "An unaffordable distant instruction has no partial effects.");
            Call(game, "SetGuidedInfluence", 20); Set(state, "LastOrderTurn", -1);
            daughter.CellId = game.Player.CellId;
            game.GuidedDirectBand(daughter.Id, "return");
            Call(game, "AdvanceGuidedHouseholds");
            Check(game.GuidedHouseholds[0].Cost == 1 && game.GuidedHouseholds[0].Status.StartsWith("Reunited", StringComparison.Ordinal), "A physical reunion resets contact and guidance costs.");

            daughter.CellId = remote.Id; Set(state, "Away", 7); Set(state, "Temperament", 2);
            Set(state, "Direction", "gather"); Set(state, "DirectedUntil", game.Turn + 2);
            int language = daughter.LanguageId;
            Call(game, "AdvanceGuidedHouseholds");
            Check(game.GuidedHouseholds[0].Status.StartsWith("Independent", StringComparison.Ordinal) && game.TribeOf(daughter.Id) != game.PlayerTribeId && daughter.LanguageId != language,
                "A distant separatist household becomes a culturally related independent people after eight missed turns.");
            before = Snapshot(game); game.GuidedDirectBand(daughter.Id, "return");
            Check(before == Snapshot(game), "Independent people cannot receive the player's paid band orders.");

            Game succession = NewGame(922); AdvanceFed(succession, 14); ResolveExcept(succession, "households:");
            succession.ResolveGuidedDecision(succession.PendingGuidedDecision.Id, "split");
            Band heir = succession.Bands[succession.GuidedHouseholds[0].BandId];
            succession.Player.Population = 0; Call(succession, "PromoteGuidedSurvivor");
            Check(succession.Player.Id == heir.Id && !succession.IsOver && succession.GuidedHouseholds.Length == 0, "A surviving daughter becomes the main band instead of ending the story.");
            int turn = succession.Turn; ResolveAll(succession, false); succession.EndTurn();
            Check(succession.Turn == turn + 1 && succession.Player.Population > 0, "The succession remains playable through the next turn.");
        }

        private static void CheckCampaigns()
        {
            Stopwatch clock = Stopwatch.StartNew(); StringBuilder report = new StringBuilder();
            int[] seeds = { 42, 110, 713, 921, 1441, 2026, 8675, 19001 };
            int timelyContacts = 0, arrivals = 0, survivors = 0, separations = 0;
            foreach (int seed in seeds)
            {
                Game game = NewGame(seed); int leadership = 0, adviser = 0, contact = 0, arrival = 0;
                Band neighbor = game.Bands[game.GuidedNeighborBandId];
                int destination = game.GuidedOpeningOpportunityRegionId;
                for (int turn = 1; turn < 46 && !game.IsOver; turn++)
                {
                    Check(game.Turn == turn, "Seed " + seed + " advances exactly one turn per iteration.");
                    ResolveCampaignChoices(game, ref leadership, ref adviser);
                    if (game.GuidedContactMade && contact == 0) contact = game.Turn;
                    if (game.World.Cells[neighbor.CellId].RegionId == destination && arrival == 0) arrival = game.Turn;
                    if (game.Turn >= 2)
                    {
                        if (game.Turn == 5 && game.World.Cells[game.Player.CellId].RegionId != destination)
                        {
                            GuidedRegionDestination target = game.GuidedDestinations().FirstOrDefault(d => d.RegionId == destination);
                            if (target != null) game.GuidedMove(target.CellId);
                        }
                        ResolveCampaignChoices(game, ref leadership, ref adviser);
                        int operations = 0;
                        while (game.Influence > 0 && game.Player.Food < game.Upkeep(game.Player) * 3 && operations++ < 4)
                        { game.GuidedGather(); ResolveCampaignChoices(game, ref leadership, ref adviser); }
                        if (game.Turn > 10 && game.Turn % 5 == 0 && game.Influence > 0)
                        {
                            GuidedRegionDestination[] routes = game.GuidedDestinations();
                            if (routes.Length > 0) game.GuidedMove(routes[(seed + turn) % routes.Length].CellId);
                        }
                    }
                    ResolveCampaignChoices(game, ref leadership, ref adviser);
                    if (game.GuidedContactMade && contact == 0) contact = game.Turn;
                    Check(game.Bands.All(b => b.Population >= 0 && b.Food >= 0 && b.Salt >= 0 && b.Wood >= 0 && !Double.IsNaN(b.Food)), "Seed " + seed + " keeps populations and supplies finite and nonnegative.");
                    Check(game.Influence >= 0 && game.GuidedTrust >= 0 && game.GuidedTrust <= 100, "Seed " + seed + " keeps influence and trust valid.");
                    int oldRegion = game.World.Cells[neighbor.CellId].RegionId;
                    game.EndTurn();
                    int nextRegion = game.World.Cells[neighbor.CellId].RegionId;
                    if (oldRegion != nextRegion)
                    {
                        int[] adjacent = game.GuidedRegionNeighborIds(oldRegion);
                        Check(adjacent.Contains(nextRegion), "The neighboring band travels through a real adjacent region, without teleporting.");
                    }
                }
                Check(leadership == 5 && adviser == 10, "Seed " + seed + " receives leadership on five and adviser choice on ten.");
                Check(arrival >= 6 && arrival <= 9, "Seed " + seed + " reaches the opening bounty on turns six to nine (actual " + arrival + ").");
                if (contact >= 6 && contact <= 9) timelyContacts++;
                if (arrival >= 6 && arrival <= 9) arrivals++;
                if (!game.IsOver) survivors++;
                separations += game.GuidedHouseholds.Count(h => h.Status.StartsWith("Independent", StringComparison.Ordinal));
                report.Append("seed ").Append(seed).Append(": contact ").Append(contact).Append(", neighbor arrival ").Append(arrival)
                    .Append(", population ").Append(game.TribePopulation).Append(", bands ").Append(game.Bands.Count).AppendLine();
            }
            Check(timelyContacts >= 6, "Following the opening opportunity usually creates first contact during turns six to nine.");
            PacingReport = "Eight 45-turn guided campaigns: " + survivors + "/8 surviving tribes, " + arrivals + "/8 opening arrivals and " +
                timelyContacts + "/8 contacts on turns 6-9, " + separations + " independent daughter peoples, " + clock.Elapsed.TotalSeconds.ToString("0.00", CultureInfo.InvariantCulture) + "s.\n" + report;
        }

        private static void ResolveCampaignChoices(Game game, ref int leadership, ref int adviser)
        {
            for (int i = 0; i < 10 && game.PendingGuidedDecision != null; i++)
            {
                GuidedDecision decision = game.PendingGuidedDecision; string choice;
                if (decision.Id == "leadership") { choice = "council"; leadership = game.Turn; }
                else if (decision.Id == "second-adviser") { choice = "peace"; adviser = game.Turn; }
                else if (decision.Id == "contact") choice = decision.Options.First(o => o.Id == "share").Enabled ? "share" : "routes";
                else if (decision.Id.StartsWith("surplus:", StringComparison.Ordinal)) choice = decision.Options.First(o => o.Id == "cure").Enabled ? "cure" : "fresh";
                else if (decision.Id.StartsWith("households:", StringComparison.Ordinal)) choice = game.GuidedHouseholds.Length < 2 ? "split" : "together";
                else choice = "leave";
                game.ResolveGuidedDecision(decision.Id, choice);
            }
            Check(game.PendingGuidedDecision == null, "Campaign choices resolve without a repeating decision loop.");
        }

        private static void AdvanceFed(Game game, int turn)
        {
            while (game.Turn < turn)
            {
                ResolveAll(game, false);
                game.Player.Food = Math.Max(game.Player.Food, 800); game.Player.Wood = 100;
                int before = game.Turn; game.EndTurn();
                Check(game.Turn == before + 1, "A provisioned fixture can advance to its test event.");
            }
        }
        private static void ResolveAll(Game game, bool split) { ResolveExcept(game, "never-match", split); }
        private static void ResolveExcept(Game game, string except, bool split = false)
        {
            for (int i = 0; i < 10 && game.PendingGuidedDecision != null; i++)
            {
                GuidedDecision d = game.PendingGuidedDecision;
                if (d.Id.StartsWith(except, StringComparison.Ordinal)) return;
                string option = d.Id == "leadership" ? "council" : d.Id == "second-adviser" ? "peace" : d.Id == "contact" ? "routes" :
                    d.Id.StartsWith("surplus:", StringComparison.Ordinal) ? "fresh" : d.Id.StartsWith("households:", StringComparison.Ordinal) ? split ? "split" : "together" : "leave";
                game.ResolveGuidedDecision(d.Id, option);
            }
        }

        private static object Get(object target, string field) { return target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).GetValue(target); }
        private static void Set(object target, string field, object value) { target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).SetValue(target, value); }
        private static object Call(Game game, string method, params object[] values) { return typeof(Game).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(game, values); }
        private static bool Near(double left, double right) { return Math.Abs(left - right) < .000001; }
        private static string Snapshot(Game game)
        {
            return game.Turn + "|" + game.Influence + "|" + game.GuidedTrust + "|" + game.GuidedLeadershipSummary + "|" +
                game.GuidedIdeologySummary + "|" + game.GuidedRelationshipSummary + "|" + game.GuidedSecondAdviserTitle + "|" +
                String.Join(";", game.Bands.Select(b => b.Id + ":" + b.CellId + ":" + b.Population + ":" + b.Food.ToString("R", CultureInfo.InvariantCulture) + ":" +
                    b.Wood.ToString("R", CultureInfo.InvariantCulture) + ":" + b.Salt.ToString("R", CultureInfo.InvariantCulture))) + "|" +
                String.Join(";", game.GuidedHouseholds.Select(h => h.BandId + ":" + h.Cost + ":" + h.Status));
        }
        private static void Check(bool condition, string message) { assertions++; if (!condition) throw new InvalidOperationException(message); }
    }
}
