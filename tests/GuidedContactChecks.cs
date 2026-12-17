using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Clio.Simulation;

namespace Clio.Tests
{
    public static class GuidedContactChecks
    {
        private static int checks;
        public static int Run()
        {
            checks = 0;
            Game game = NewGame(713); game.EnableGuidedCloseContact();
            Band other = game.Bands[game.GuidedNeighborBandId];
            int here = game.Player.CellId;
            int far = game.World.Cells.First(c => c.IsLand && c.RegionId == game.World.Cells[here].RegionId &&
                c.Id != here && !game.World.Cells[here].Neighbors.Contains(c.Id)).Id;
            other.CellId = far;
            Check(!game.GuidedBandsWithinMeetingDistance(game.Player.Id, other.Id), "Sharing a large region does not put distant counters in meeting range.");
            Invoke(game, "UpdateGuidedSocialContact");
            Check(!game.GuidedContactMade, "Regional proximity alone no longer opens first contact.");
            other.CellId = game.World.Cells[here].Neighbors.First(n => game.World.Cells[n].IsLand);
            Check(game.GuidedBandsWithinMeetingDistance(game.Player.Id, other.Id), "One neighboring hex is close enough to meet.");
            Invoke(game, "UpdateGuidedSocialContact");
            Check(game.GuidedContactMade && game.Explored.Contains(other.CellId), "A real neighboring encounter is recorded and its counter can be seen.");
            other.CellId = here;
            Check(game.GuidedBandsWithinMeetingDistance(game.Player.Id, other.Id), "Bands sharing the same hex can meet.");
            other.CellId = far;
            Check(!game.GuidedCanMeetNeighbor, "Established diplomatic contact does not allow distant exchanges.");
            Game legacy = NewGame(713);
            legacy.Bands[legacy.GuidedNeighborBandId].CellId = far;
            Invoke(legacy, "UpdateGuidedSocialContact");
            Check(legacy.GuidedContactMade, "Unupgraded replay retains the original regional meeting rule.");
            for (int seed = 710; seed < 718; seed++)
            {
                Game walking = NewGame(seed); walking.EnableGuidedCloseContact();
                Band neighbor = walking.Bands[walking.GuidedNeighborBandId]; int destination = walking.GuidedOpeningOpportunityCellId;
                int region = walking.World.Cells[destination].RegionId;
                Dictionary<int, int> distance = new Dictionary<int, int>(); Queue<int> pending = new Queue<int>();
                distance[destination] = 0; pending.Enqueue(destination);
                while (pending.Count > 0)
                {
                    int cell = pending.Dequeue();
                    foreach (int n in walking.World.Cells[cell].Neighbors)
                        if (!distance.ContainsKey(n) && walking.World.Cells[n].RegionId == region && walking.World.Cells[n].IsLand && walking.World.Cells[n].Terrain != Terrain.Ice)
                        { distance[n] = distance[cell] + 1; pending.Enqueue(n); }
                }
                neighbor.CellId = distance.OrderByDescending(p => p.Value).First().Key;
                int steps = Math.Min(5, distance[neighbor.CellId]);
                for (int i = 0; i < steps; i++)
                {
                    int before = neighbor.CellId; int known = walking.Explored.Count;
                    Invoke(walking, "GuidedApproachOpportunity", neighbor, destination);
                    Check(walking.World.Cells[before].Neighbors.Contains(neighbor.CellId), "An approaching neighbor moves exactly one actual neighboring hex.");
                    Check(distance[neighbor.CellId] == distance[before] - 1, "Approach moves toward the actual reported ground.");
                    Check(walking.Explored.Count == known, "Unseen NPC movement does not reveal land to the player.");
                }
            }
            return checks;
        }
        private static Game NewGame(int seed)
        {
            Game game = new Game(new GameSettings(seed, LanguageStyle.Flowing, Ancestry.Human, false, "Zholhen") {
                FoundingCulture = CultureTemplateId.Zhol, Pace = HistoryPace.Abstract, Rules = SimulationRules.MobileUnits,
                CulturalPlaceNames = true, SaltEnabled = true, TribesEnabled = true, TerrainTravelEnabled = true,
                BandPersonalitiesEnabled = true, GatheringsEnabled = true, GuidedOpening = true });
            game.EnableGuidedWildlife(); game.EnableGuidedForagerEconomy(); return game;
        }
        private static void Invoke(Game game, string name, params object[] args)
        { typeof(Game).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(game, args); }
        private static void Check(bool value, string message) { if (!value) throw new Exception(message); checks++; }
    }
}
