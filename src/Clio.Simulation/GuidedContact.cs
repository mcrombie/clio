using System.Linq;
using System.Collections.Generic;

namespace Clio.Simulation
{
    public sealed partial class Game
    {
        public bool GuidedCloseContactEnabled { get; private set; }

        public string EnableGuidedCloseContact()
        {
            if (!GuidedSocietyEnabled) return "Regional encounters keep their existing rules.";
            if (GuidedCloseContactEnabled) return "Close encounters are already active.";
            GuidedCloseContactEnabled = true;
            // Existing diplomatic history remains; future meetings and exchanges
            // require actual neighboring counters rather than a whole region.
            return "People meet and exchange when their bands reach the same hex or neighboring hexes.";
        }

        public bool GuidedBandsWithinMeetingDistance(int firstBandId, int secondBandId)
        {
            Band first = Bands.FirstOrDefault(b => b.Id == firstBandId && b.Population > 0);
            Band second = Bands.FirstOrDefault(b => b.Id == secondBandId && b.Population > 0);
            return first != null && second != null && (first.CellId == second.CellId || World.Cells[first.CellId].Neighbors.Contains(second.CellId));
        }

        private void GuidedApproachOpportunity(Band band, int destination)
        {
            if (!GuidedCloseContactEnabled || destination < 0 || band.CellId == destination) return;
            int region = World.Cells[band.CellId].RegionId;
            if (World.Cells[destination].RegionId != region) return;
            // Within an already reached region, walk one real neighboring hex
            // toward the reported grounds. Never jump next to the player.
            Dictionary<int, int> parent = new Dictionary<int, int>(); Queue<int> pending = new Queue<int>();
            parent[band.CellId] = -1; pending.Enqueue(band.CellId);
            while (pending.Count > 0 && !parent.ContainsKey(destination))
            {
                int here = pending.Dequeue();
                foreach (int next in World.Cells[here].Neighbors.OrderBy(n => n))
                    if (!parent.ContainsKey(next) && World.Cells[next].RegionId == region &&
                        World.Cells[next].IsLand && World.Cells[next].Terrain != Terrain.Ice)
                    { parent[next] = here; pending.Enqueue(next); }
            }
            if (!parent.ContainsKey(destination)) return;
            int step = destination;
            while (parent[step] != band.CellId && parent[step] >= 0) step = parent[step];
            if (parent[step] == band.CellId) GuidedMoveSocialBand(band, step);
        }
    }
}
