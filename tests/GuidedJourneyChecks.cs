using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Clio.Simulation;

namespace Clio.Tests
{
    public static class GuidedJourneyChecks
    {
        private static int checks;
        public static int Run()
        {
            checks = 0; CheckRules(); CheckPromiseJourney();
            foreach (int seed in new[] { 713, 714, 715, 73421 }) CheckLiveOpening(seed);
            return checks;
        }
        private static void CheckRules()
        {
            Game old = Create(713, false);
            Check(old.GuidedJourneys().Length == 0, "V20 stories without the upgrade do not acquire new journey destinations.");
            old.Turn = 2; old.EnableGuidedJourneys(); Check(!old.GuidedJourneysEnabled, "Journeys can only be opted into at the start of a new story.");
            Game game = Create(713, true);
            Check(!game.GuidedJourneys().Any(d => d.Id.StartsWith("rumor-")), "Regional people rumors do not interrupt the first-turn introduction.");
            game.Turn = 4; Invoke(game, "SetGuidedInfluence", 20);
            JourneyDestination rumor = game.GuidedJourneys().Single(d => d.Id == "rumor-dwarf");
            Check(!game.GuidedJourneys().Any(d => d.Id == "rumor-elf") && rumor.PartnerBandId == -1, "Dwarf rumor comes on turn four and identifies coarse grounds, not a particular hidden band.");
            string snapshot = Snapshot(game);
            game.GuidedJourneys(); game.GuidedJourneys();
            Check(snapshot == Snapshot(game), "Inspecting journey options never spends resources, reveals land or creates contact.");
            int dwarf = game.GuidedDwarfBandId; Band other = game.Bands[dwarf]; int originalCell = other.CellId;
            other.CellId = game.World.Cells.First(c => c.IsLand && c.Id != originalCell && !game.Explored.Contains(c.Id)).Id;
            JourneyDestination unchanged = game.GuidedJourneys().Single(d => d.Id == "rumor-dwarf");
            Check(rumor.CellId == unchanged.CellId && rumor.RegionId == unchanged.RegionId && rumor.Description == unchanged.Description,
                "Changing an unseen band's location never moves its regional rumor pin or changes its description.");
            other.CellId = originalCell;
            int originRegion = game.World.Cells[game.Player.CellId].RegionId;
            Check(rumor.RegionId == originRegion || game.GuidedDestinations().Any(d => d.RegionId == rumor.RegionId), "A rumor's arrival is always local or one neighboring region away.");
            int influence = game.Influence; double food = game.Player.Food, wood = game.Player.Wood, salt = game.Player.Salt;
            game.GuidedJourney(rumor.Id);
            Check(game.Player.CellId == rumor.CellId && game.Influence == influence - 1, "Following a rumor reaches only the displayed regional leg and costs exactly one influence.");
            Check(Close(food, game.Player.Food) && Close(wood, game.Player.Wood) && Close(salt, game.Player.Salt), "A journey does not create food, wood or salt.");
            Check(game.GuidedMemory(rumor.RegionId) != null && game.Explored.Contains(game.Player.CellId), "Journey arrivals reveal land and use the existing regional-memory hooks.");

            Game visit = Create(713, true); visit.Turn = 3; Invoke(visit, "SetGuidedInfluence", 20);
            int here = visit.Player.CellId, region = visit.World.Cells[here].RegionId;
            int place = visit.World.Cells.First(c => c.IsLand && c.Terrain != Terrain.Ice && c.RegionId == region &&
                c.Id != here && !visit.World.Cells[here].Neighbors.Contains(c.Id)).Id;
            dwarf = visit.GuidedDwarfBandId; visit.Bands[dwarf].CellId = place;
            Check(!visit.GuidedHasMetPeople(dwarf), "Being in one large region alone does not create contact.");
            visit.Explored.Remove(place);
            Check(!visit.GuidedJourneys().Any(d => d.Id == "visit:" + dwarf), "A hidden band's current position cannot be requested as a visit.");
            influence = visit.Influence; visit.GuidedJourney("visit:" + dwarf);
            Check(visit.Player.CellId == here && visit.Influence == influence && !visit.GuidedHasMetPeople(dwarf), "An invented hidden-band visit ID neither moves nor spends nor meets.");
            visit.Explored.Add(place);
            JourneyDestination approach = visit.GuidedJourneys().Single(d => d.Id == "visit:" + dwarf);
            Check(approach.CanTravel && (approach.CellId == place || visit.World.Cells[place].Neighbors.Contains(approach.CellId)),
                "Visible people inside the current region have a real local approach ending within meeting distance.");
            food = visit.Player.Food; int turn = visit.Turn; visit.GuidedJourney(approach.Id);
            Check(visit.Player.CellId == approach.CellId && visit.GuidedHasMetPeople(dwarf) && visit.GuidedBandsWithinMeetingDistance(visit.Player.Id, dwarf),
                "A local visit actually moves to adjacent land and only then creates first contact.");
            Check(visit.Turn == turn && visit.Influence == influence - 1 && Close(food, visit.Player.Food), "Local visits spend one influence without ending the turn or silently gathering food.");
            here = visit.Player.CellId; influence = visit.Influence; visit.GuidedJourney(approach.Id);
            Check(visit.Player.CellId == here && visit.Influence == influence, "A pending first-contact decision blocks further journeys.");

            Game far = Create(713, true); far.Turn = 3; Invoke(far, "SetGuidedInfluence", 10);
            HashSet<int> nearRegions = new HashSet<int>(far.GuidedDestinations().Select(d => d.RegionId)); nearRegions.Add(far.World.Cells[far.Player.CellId].RegionId);
            int distant = far.World.Cells.First(c => c.IsLand && c.Terrain != Terrain.Ice && !nearRegions.Contains(c.RegionId)).Id;
            far.Bands[far.GuidedElfBandId].CellId = distant; far.Explored.Add(distant);
            JourneyDestination unavailable = far.GuidedJourneys().Single(d => d.Id == "visit:" + far.GuidedElfBandId);
            Check(!unavailable.CanTravel && unavailable.CellId == -1, "A distant visible band has an explanation instead of an instant-travel pin.");
            influence = far.Influence; here = far.Player.CellId; far.GuidedJourney(unavailable.Id);
            Check(far.Influence == influence && far.Player.CellId == here, "Distant visits cannot bypass regional travel.");
        }

        private static void CheckLiveOpening(int seed)
        {
            Game game = Create(seed, true); List<string> commands = new List<string>();
            int dwarfMet = -1, elfMet = -1, goblinMet = -1;
            while (game.Turn < 25 && !game.IsOver)
            {
                Resolve(game, commands);
                if (game.BattleLocked) { Act(game, commands, "battle-auto"); Act(game, commands, "battle-close"); Resolve(game, commands); }
                if (game.Turn > 1)
                {
                    if (game.Influence > 0 && game.Player.Food < game.Upkeep(game.Player) * 3)
                    { Act(game, commands, "gather"); Resolve(game, commands); }
                    for (int i = 0; i < 3 && game.Influence > 0 && game.PendingGuidedDecision == null && !game.BattleLocked; i++)
                    {
                        JourneyDestination[] choices = game.GuidedJourneys();
                        JourneyDestination next = choices.FirstOrDefault(d => d.CanTravel && d.PartnerBandId >= 0 && !game.GuidedHasMetPeople(d.PartnerBandId));
                        if (next == null) next = choices.FirstOrDefault(d => d.CanTravel && d.Id.StartsWith("rumor-"));
                        if (next == null) break;
                        Act(game, commands, "journey:" + next.Id); Resolve(game, commands);
                    }
                }
                if (dwarfMet < 0 && game.GuidedHasMetPeople(game.GuidedDwarfBandId)) dwarfMet = game.Turn;
                if (elfMet < 0 && game.GuidedHasMetPeople(game.GuidedElfBandId)) elfMet = game.Turn;
                if (goblinMet < 0 && game.GuidedHasMetPeople(game.GuidedGoblinBandId)) goblinMet = game.Turn;
                if (game.BattleLocked) continue;
                int before = game.Turn; Act(game, commands, "end");
                Check(game.Turn == before + 1, "Live journey play continues after resolving each real decision.");
            }
            Console.WriteLine("Journey seed " + seed + ": dwarf contact " + dwarfMet + ", elf contact " + elfMet + ", goblin contact " + goblinMet + "; " + commands.Count + " recorded orders.");
            Check(dwarfMet > 0 && dwarfMet <= 25 && elfMet > 0 && elfMet <= 25 && goblinMet > 0 && goblinMet <= 25,
                "A player following public reports and visible visits can meet all three peoples within 25 turns, seed " + seed + ".");
            Game replay = Create(seed, true); foreach (string command in commands) Execute(replay, command);
            Check(Snapshot(game) == Snapshot(replay), "The live exploration/contact path replays exactly from its recorded commands, seed " + seed + ".");
        }
        private static void CheckPromiseJourney()
        {
            Game game = Create(713, true); game.EnableFantasyCommitments(); List<string> commands = new List<string>();
            FantasyCommitmentInfo offer = null;
            for (int guard = 0; guard < 16 && offer == null; guard++)
            {
                Resolve(game, commands);
                if (game.BattleLocked) { game.BattleAuto(); game.BattleClose(); Resolve(game, commands); }
                if (game.Turn > 1 && game.Influence > 0 && game.Player.Food < game.Upkeep(game.Player) * 3)
                { game.GuidedGather(); Resolve(game, commands); }
                JourneyDestination approach = game.GuidedJourneys().FirstOrDefault(d => d.CanTravel &&
                    (d.Id == "visit:" + game.GuidedDwarfBandId && !game.GuidedHasMetPeople(game.GuidedDwarfBandId) || d.Id == "rumor-dwarf"));
                if (approach != null) { game.GuidedJourney(approach.Id); Resolve(game, commands); }
                offer = game.FantasyCommitments.FirstOrDefault(c => c.PartnerBandId == game.GuidedDwarfBandId && c.Status == "Offered" &&
                    c.Actions.Any(a => a.Id == "accept" && a.Enabled));
                if (offer == null) game.EndTurn();
            }
            Check(offer != null && offer.DestinationCellId < 0 && !game.GuidedJourneys().Any(d => d.Id.StartsWith("commitment:")),
                "An unaccepted promise cannot expose its destination through journey options.");
            game.FantasyCommitmentAction(offer.Id, "accept");
            FantasyCommitmentInfo accepted = game.FantasyCommitments.Single(c => c.Id == offer.Id);
            Check(accepted.DestinationCellId >= 0 && game.Explored.Contains(accepted.DestinationCellId), "An accepted promise shares a fixed agreed place.");
            // Accumulate an ordinary turn's influence if the meeting spent it.
            while (game.Influence < 2 || game.PendingGuidedDecision != null)
            { Resolve(game, commands); if (game.Influence < 2) game.EndTurn(); if (game.BattleLocked) { game.BattleAuto(); game.BattleClose(); } }
            if (game.World.Cells[game.Player.CellId].RegionId == accepted.RegionId)
            { game.GuidedMove(game.GuidedDestinations().First().CellId); Resolve(game, commands); }
            JourneyDestination journey = game.GuidedJourneys().Single(d => d.Id == "commitment:" + offer.Id);
            Check(journey.CanTravel && journey.PartnerBandId == offer.PartnerBandId, "Accepted promises offer a regional journey toward the fixed meeting grounds.");
            int influence = game.Influence; double food = game.Player.Food, wood = game.Player.Wood, salt = game.Player.Salt;
            game.GuidedJourney(journey.Id);
            Check(game.Player.CellId == journey.CellId && game.Influence == influence - 1, "A commitment journey costs one influence and reaches its displayed next regional leg.");
            Check(Close(food, game.Player.Food) && Close(wood, game.Player.Wood) && Close(salt, game.Player.Salt) &&
                game.FantasyCommitments.Single(c => c.Id == offer.Id).Status != "Completed", "Travelling toward a promise never silently fulfils it or delivers supplies.");
        }
        private static void Resolve(Game game, List<string> commands)
        {
            for (int guard = 0; guard < 12 && game.PendingGuidedDecision != null; guard++)
            {
                GuidedDecision decision = game.PendingGuidedDecision;
                string[] preferences = { "council", "routes", "fresh", "peace", "stores", "together", "leave", "trade", "neutral" };
                GuidedDecisionOption option = preferences.Select(id => decision.Options.FirstOrDefault(o => o.Id == id && o.Enabled)).FirstOrDefault(o => o != null) ?? decision.Options.First(o => o.Enabled);
                Act(game, commands, "choice:" + decision.Id + "|" + option.Id);
            }
        }
        private static void Act(Game game, List<string> commands, string command) { Execute(game, command); commands.Add(command); }
        private static void Execute(Game game, string command)
        {
            if (command == "gather") game.GuidedGather();
            else if (command == "end") game.EndTurn();
            else if (command.StartsWith("battle-")) game.ExecuteBattleCommand(command);
            else if (command.StartsWith("journey:")) game.GuidedJourney(command.Substring(8));
            else { string[] choice = command.Substring(7).Split('|'); game.ResolveGuidedDecision(choice[0], choice[1]); }
        }
        private static Game Create(int seed, bool journeys)
        {
            Game game = new Game(new GameSettings(seed, LanguageStyle.Flowing, Ancestry.Human, false, "Zholhen") {
                FoundingCulture = CultureTemplateId.Zhol, Pace = HistoryPace.Abstract, Rules = SimulationRules.MobileUnits,
                CulturalPlaceNames = true, SaltEnabled = true, TribesEnabled = true, TerrainTravelEnabled = true,
                BandPersonalitiesEnabled = true, GatheringsEnabled = true, GuidedOpening = true });
            game.EnableGuidedWildlife(); game.EnableGuidedForagerEconomy(); game.EnableGuidedStorage(); game.EnableGuidedCloseContact();
            game.EnableForestDensity(); game.EnableGuidedFantasyPeoples(); game.EnableFantasyRelations();
            if (journeys) game.EnableGuidedJourneys(); return game;
        }
        private static string Snapshot(Game game)
        {
            return game.Turn + ":" + game.Influence + ":" + String.Join("|", game.Bands.Select(b => b.Id + ":" + b.CellId + ":" + b.Population + ":" + b.Food + ":" + b.Wood + ":" + b.Salt)) +
                String.Join("|", game.FantasyRelationships.Select(r => r.FirstBandId + ":" + r.SecondBandId + ":" + r.Score + ":" + r.Status + ":" + String.Join(";", r.Memories))) +
                String.Join(",", game.Explored.OrderBy(id => id)) + String.Join("|", game.FantasyWorldNews);
        }
        private static object Invoke(Game game, string name, params object[] args)
        { return typeof(Game).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(game, args); }
        private static bool Close(double a, double b) { return Math.Abs(a - b) < .00001; }
        private static void Check(bool value, string message) { if (!value) throw new Exception(message); checks++; }
    }
}
